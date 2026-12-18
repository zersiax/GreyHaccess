using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace GreyHaccessInstaller
{
    /// <summary>
    /// A file to install, staged on disk with its SHA-256.
    /// </summary>
    internal sealed class PackageFile
    {
        /// <summary>Path inside the game folder, with forward slashes.</summary>
        internal string Relative;
        /// <summary>Staged copy to install from.</summary>
        internal string Source;
        /// <summary>Lowercase hexadecimal SHA-256 of the staged copy.</summary>
        internal string Hash;
    }

    /// <summary>
    /// What an installation changed.
    /// </summary>
    internal sealed class InstallResult
    {
        internal int Changed, Unchanged, Removed;
        /// <summary>Folder holding the replaced files and an installation record, or null when nothing changed.</summary>
        internal string BackupFolder;
    }

    /// <summary>
    /// Stages the embedded mod files and MelonLoader, then installs them with backups and rollback.
    /// </summary>
    internal static class InstallEngine
    {
        /// <summary>Official MelonLoader release that the mod was tested with.</summary>
        internal const string MelonLoaderUrl = "https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip";
        internal const string MelonLoaderSha256 = "5b2b2f3d1cd42b59ec886c5bdc2663edae87a0097a4f4a8f58c0965a99dda416";
        internal const long MaximumDownload = 128L * 1024 * 1024;

        /// <summary>
        /// Files from earlier GreyHaccess test builds that the current version no longer uses.
        /// A prism.dll in Mods would be loaded instead of the one next to Grey Hack.exe.
        /// </summary>
        internal static readonly string[] Obsolete = { "Mods/prism.dll" };

        private const string PayloadPrefix = "payload/";
        private const string ChecksumFile = "SHA256SUMS.txt";
        private static readonly string[] RequiredPayload = { "Mods/GreyHaccess.dll", "prism.dll", "GreyHaccess/README.md" };

        internal static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Rejects paths that could leave the game folder or name a device.</summary>
        internal static string SafeRelative(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Contains("\\") || value.Contains(":") || value.StartsWith("/") || value.EndsWith("/"))
                throw new InvalidDataException("Unsafe installation path: " + value);
            var parts = value.Split('/');
            if (parts.Any(p => p == "" || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ") || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || Regex.IsMatch(p, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase)))
                throw new InvalidDataException("Unsafe installation path: " + value);
            return value;
        }

        /// <summary>True for the only places the installer may write: the mod, Prism, its folder and MelonLoader.</summary>
        internal static bool Allowed(string path)
        {
            if (path.StartsWith("GreyHaccess/", StringComparison.OrdinalIgnoreCase)) return true;
            if (path.StartsWith("MelonLoader/", StringComparison.OrdinalIgnoreCase)) return true;
            return new[] { "Mods/GreyHaccess.dll", "prism.dll", "version.dll", "Mods/prism.dll" }.Contains(path, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Writes the mod files embedded in the installer to the staging folder and checks them against the embedded checksum list.
        /// </summary>
        internal static List<PackageFile> StagePayload(Assembly assembly, string staging, CancellationToken token)
        {
            if (Directory.Exists(staging)) throw new IOException("The staging folder already exists.");
            Directory.CreateDirectory(staging);
            var files = new Dictionary<string, PackageFile>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(PayloadPrefix, StringComparison.Ordinal)))
            {
                token.ThrowIfCancellationRequested();
                string relative = SafeRelative(name.Substring(PayloadPrefix.Length).Replace('\\', '/'));
                if (files.ContainsKey(relative)) throw new InvalidDataException("Duplicate file in the installer: " + relative);
                if (relative != ChecksumFile && !Allowed(relative)) throw new InvalidDataException("Unexpected file in the installer: " + relative);
                string destination = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (var input = assembly.GetManifestResourceStream(name))
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
                files.Add(relative, new PackageFile { Relative = relative, Source = destination, Hash = Hash(destination) });
            }
            if (files.Count == 0) throw new InvalidDataException("This installer contains no GreyHaccess files. Download it again from the release page.");
            if (!files.TryGetValue(ChecksumFile, out var manifest)) throw new InvalidDataException("The installer has no checksum list. Download it again from the release page.");
            var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(manifest.Source).Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var match = Regex.Match(line, @"^([a-fA-F0-9]{64})  (.+)$");
                if (!match.Success) throw new InvalidDataException("The installer's checksum list is damaged.");
                string path = SafeRelative(match.Groups[2].Value);
                if (!declared.Add(path) || path.Equals(ChecksumFile, StringComparison.OrdinalIgnoreCase)
                    || !files.TryGetValue(path, out var file) || !file.Hash.Equals(match.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A file in the installer failed its checksum: " + path + ". Download the installer again.");
            }
            if (declared.Count != files.Count - 1) throw new InvalidDataException("Some files in the installer are missing from its checksum list.");
            foreach (string required in RequiredPayload)
                if (!files.ContainsKey(required)) throw new InvalidDataException("The installer is missing " + required + ".");
            files.Remove(ChecksumFile);
            return files.Values.OrderBy(f => f.Relative, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Throws unless the downloaded archive is the official MelonLoader 0.7.3 release.</summary>
        internal static void VerifyMelonLoader(string zip)
        {
            if (!string.Equals(Hash(zip), MelonLoaderSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The MelonLoader download failed its checksum. Nothing was installed. Try again.");
        }

        /// <summary>
        /// Checks the MelonLoader archive and unpacks it to the staging folder. It may only contain version.dll and the MelonLoader folder.
        /// </summary>
        internal static List<PackageFile> StageMelonLoader(string zip, string staging, CancellationToken token)
        {
            VerifyMelonLoader(zip);
            if (Directory.Exists(staging)) throw new IOException("The staging folder already exists.");
            Directory.CreateDirectory(staging);
            var files = new Dictionary<string, PackageFile>(StringComparer.OrdinalIgnoreCase);
            using (var archive = ZipFile.OpenRead(zip))
            {
                if (archive.Entries.Count == 0 || archive.Entries.Count > 1024) throw new InvalidDataException("Unexpected MelonLoader archive contents.");
                long size = 0;
                foreach (var entry in archive.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    // Folder entries carry no data. Their files create them.
                    if (entry.FullName.EndsWith("/") && entry.Length == 0) continue;
                    string relative = SafeRelative(entry.FullName);
                    bool expected = relative.Equals("version.dll", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("MelonLoader/", StringComparison.OrdinalIgnoreCase);
                    if (!expected || files.ContainsKey(relative) || (entry.ExternalAttributes >> 16 & 0xf000) == 0xa000)
                        throw new InvalidDataException("Unexpected, duplicate or linked file in the MelonLoader archive: " + relative);
                    size += entry.Length;
                    if (entry.Length > 64L * 1024 * 1024 || size > 256L * 1024 * 1024) throw new InvalidDataException("The MelonLoader archive is too large.");
                    string destination = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (var input = entry.Open())
                    using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var buffer = new byte[65536]; long total = 0; int count;
                        while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            token.ThrowIfCancellationRequested(); total += count;
                            if (total > entry.Length) throw new InvalidDataException("A MelonLoader file is larger than declared.");
                            output.Write(buffer, 0, count);
                        }
                        if (total != entry.Length) throw new InvalidDataException("A MelonLoader file is incomplete.");
                    }
                    files.Add(relative, new PackageFile { Relative = relative, Source = destination, Hash = Hash(destination) });
                }
            }
            foreach (string required in new[] { "version.dll", "MelonLoader/net35/MelonLoader.dll" })
                if (!files.ContainsKey(required)) throw new InvalidDataException("The MelonLoader archive is missing " + required + ".");
            return files.Values.OrderBy(f => f.Relative, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string Target(string root, string relative)
        {
            SafeRelative(relative);
            if (!Allowed(relative)) throw new InvalidDataException("Unsupported installation file: " + relative);
            string target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("A file would leave the game folder.");
            string current = target;
            while (current != null && current.Length >= root.Length)
            {
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("An installation path is a symbolic link or junction. Choose a game folder with ordinary folders: " + current);
                if (current.Equals(root, StringComparison.OrdinalIgnoreCase)) break;
                current = Path.GetDirectoryName(current);
            }
            return target;
        }

        private sealed class Change
        {
            internal string Destination, Backup;
            internal bool Removed;
            internal DateTime LastWrite;
            internal FileAttributes Attributes;
        }

        /// <summary>
        /// Installs the staged files into the game folder. Only missing or different files are written unless reinstall is set.
        /// Replaced and removed files are backed up first. If anything fails or is canceled, the files already touched are restored.
        /// </summary>
        internal static InstallResult Apply(List<PackageFile> package, string folder, string backupRoot, bool reinstall,
            CancellationToken token, IProgress<string> progress, IEnumerable<string> obsolete = null,
            Action<string> beforeWrite = null, Func<bool> gameRunning = null)
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            var running = gameRunning ?? GameLocator.Running;
            if (!GameLocator.IsGame(root)) throw new IOException("Choose the Grey Hack folder that contains Grey Hack.exe and Grey Hack_Data.");
            if (running()) throw new IOException("Close Grey Hack before installing GreyHaccess.");
            var planned = new List<Tuple<PackageFile, string>>();
            var removals = new List<Tuple<string, string>>();
            int unchanged = 0;
            foreach (var file in package)
            {
                token.ThrowIfCancellationRequested();
                string target = Target(root, file.Relative);
                if (!File.Exists(file.Source) || Hash(file.Source) != file.Hash) throw new InvalidDataException("A staged file changed: " + file.Relative);
                if (!reinstall && File.Exists(target) && Hash(target) == file.Hash) { unchanged++; continue; }
                // Fails early, before anything is written, when a file is locked.
                if (File.Exists(target)) using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
                planned.Add(Tuple.Create(file, target));
            }
            foreach (string relative in obsolete ?? Enumerable.Empty<string>())
            {
                string target = Target(root, relative);
                if (!File.Exists(target)) continue;
                using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
                removals.Add(Tuple.Create(relative, target));
            }
            if (planned.Count == 0 && removals.Count == 0) return new InstallResult { Unchanged = unchanged };
            if (Directory.Exists(backupRoot)) throw new IOException("A backup folder with this name already exists.");
            Directory.CreateDirectory(backupRoot);
            var changes = new List<Change>();
            var directories = new List<string>();
            try
            {
                foreach (var item in planned)
                {
                    token.ThrowIfCancellationRequested();
                    if (running()) throw new IOException("Grey Hack started during installation. Close it and try again.");
                    string target = Target(root, item.Item1.Relative);
                    var change = new Change { Destination = target };
                    if (File.Exists(target))
                    {
                        change.LastWrite = File.GetLastWriteTimeUtc(target); change.Attributes = File.GetAttributes(target);
                        change.Backup = Path.Combine(backupRoot, item.Item1.Relative.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(change.Backup)); File.Copy(target, change.Backup, false);
                    }
                    var missing = new Stack<string>();
                    for (string current = Path.GetDirectoryName(target); !Directory.Exists(current); current = Path.GetDirectoryName(current)) missing.Push(current);
                    while (missing.Count > 0) { string dir = missing.Pop(); Directory.CreateDirectory(dir); directories.Add(dir); }
                    changes.Add(change);
                    beforeWrite?.Invoke(target);
                    File.Copy(item.Item1.Source, target, true);
                    if (Hash(target) != item.Item1.Hash) throw new IOException("Checking the installed file failed: " + item.Item1.Relative);
                    progress?.Report("Installed " + item.Item1.Relative);
                }
                foreach (var item in removals)
                {
                    token.ThrowIfCancellationRequested();
                    var change = new Change { Destination = item.Item2, Removed = true, LastWrite = File.GetLastWriteTimeUtc(item.Item2), Attributes = File.GetAttributes(item.Item2) };
                    change.Backup = Path.Combine(backupRoot, item.Item1.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(change.Backup)); File.Copy(item.Item2, change.Backup, false);
                    changes.Add(change);
                    beforeWrite?.Invoke(item.Item2);
                    File.Delete(item.Item2);
                    progress?.Report("Removed " + item.Item1 + " from an earlier version");
                }
                File.WriteAllLines(Path.Combine(backupRoot, "installation.txt"),
                    new[] { "Game folder: " + root, "Completed: " + DateTime.UtcNow.ToString("o") }
                    .Concat(planned.Select(p => p.Item1.Hash + "  " + p.Item1.Relative))
                    .Concat(removals.Select(r => "removed  " + r.Item1)));
                return new InstallResult { Changed = planned.Count, Unchanged = unchanged, Removed = removals.Count, BackupFolder = backupRoot };
            }
            catch (Exception original)
            {
                var errors = new List<string>();
                foreach (var change in changes.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (change.Backup == null) { if (File.Exists(change.Destination)) File.Delete(change.Destination); }
                        else
                        {
                            File.Copy(change.Backup, change.Destination, true);
                            File.SetLastWriteTimeUtc(change.Destination, change.LastWrite); File.SetAttributes(change.Destination, change.Attributes);
                        }
                    }
                    catch (Exception error) { errors.Add(error.Message); }
                }
                foreach (string dir in directories.AsEnumerable().Reverse())
                    try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { }
                if (errors.Count != 0) throw new IOException("Installation failed and some files could not be restored. Keep the backup at " + backupRoot + ". " + string.Join("; ", errors), original);
                if (original is OperationCanceledException) throw;
                if (original is UnauthorizedAccessException) throw new UnauthorizedAccessException("Windows denied access. The previous files were restored. Restart the installer as administrator and try again.", original);
                throw new IOException("Installation failed. The previous files were restored. " + original.Message, original);
            }
        }
    }
}
