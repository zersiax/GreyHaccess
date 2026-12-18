using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GreyHaccessInstaller
{
    /// <summary>
    /// Finds Grey Hack in the Steam libraries and reports what is installed in a game folder.
    /// </summary>
    internal static class GameLocator
    {
        private const string SteamAppId = "605230";
        private const string DefaultFolderName = "Grey Hack";

        /// <summary>The oldest MelonLoader the mod was built and tested with.</summary>
        internal static readonly Version RequiredMelonLoader = new Version(0, 7, 3);

        /// <summary>True when the folder holds Grey Hack.exe and the game's data folder.</summary>
        internal static bool IsGame(string folder) => !string.IsNullOrWhiteSpace(folder)
            && File.Exists(Path.Combine(folder, "Grey Hack.exe"))
            && File.Exists(Path.Combine(folder, "Grey Hack_Data", "Managed", "Assembly-CSharp.dll"));

        /// <summary>True while Grey Hack is running.</summary>
        internal static bool Running() => Process.GetProcessesByName("Grey Hack").Any(p => { p.Dispose(); return true; });

        /// <summary>The installed GreyHaccess version, or a short explanation when there is none.</summary>
        internal static string InstalledVersion(string folder)
        {
            string dll = Path.Combine(folder, "Mods", "GreyHaccess.dll");
            if (!File.Exists(dll)) return "not installed";
            try
            {
                var info = FileVersionInfo.GetVersionInfo(dll);
                return info.FileMajorPart + "." + info.FileMinorPart + "." + info.FileBuildPart;
            }
            catch (IOException) { return "version unavailable"; }
        }

        /// <summary>The installed MelonLoader version, or null when MelonLoader is missing or incomplete.</summary>
        internal static Version MelonLoaderVersion(string folder)
        {
            string dll = Path.Combine(folder, "MelonLoader", "net35", "MelonLoader.dll");
            if (!File.Exists(Path.Combine(folder, "version.dll")) || !File.Exists(dll)) return null;
            try
            {
                var info = FileVersionInfo.GetVersionInfo(dll);
                return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, Math.Max(0, info.FilePrivatePart));
            }
            catch (IOException) { return null; }
        }

        /// <summary>True when MelonLoader must be installed or updated before the mod can load.</summary>
        internal static bool NeedsMelonLoader(string folder)
        {
            var version = MelonLoaderVersion(folder);
            return version == null || version < RequiredMelonLoader;
        }

        /// <summary>The Steam library folders listed by a Steam installation, starting with Steam's own folder.</summary>
        internal static IEnumerable<string> Libraries(string steam)
        {
            yield return steam;
            string file = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(file)) yield break;
            string text;
            try { text = File.ReadAllText(file); } catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; }
            foreach (Match match in Regex.Matches(text, "\"(?:path|[0-9]+)\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
            {
                string path = match.Groups[1].Value.Replace("\\\\", "\\");
                if (Path.IsPathRooted(path)) yield return path;
            }
        }

        /// <summary>The game folder that a Steam library would use for Grey Hack, from its app manifest when present.</summary>
        internal static string ManifestFolder(string library)
        {
            string manifest = Path.Combine(library, "steamapps", "appmanifest_" + SteamAppId + ".acf");
            string name = DefaultFolderName;
            if (File.Exists(manifest))
            {
                var match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (match.Success) name = match.Groups[1].Value;
            }
            string common = Path.GetFullPath(Path.Combine(library, "steamapps", "common"));
            string target = Path.GetFullPath(Path.Combine(common, name));
            return target.StartsWith(common + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? target : null;
        }

        /// <summary>Every Grey Hack installation found in the Steam libraries.</summary>
        internal static string[] Find()
        {
            var roots = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") };
            foreach (var location in new[] { new[] { "HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath" }, new[] { "HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Valve\\Steam", "InstallPath" } })
            {
                string value = Registry.GetValue(location[0], location[1], null) as string;
                if (!string.IsNullOrWhiteSpace(value)) roots.Add(value.Replace('/', '\\'));
            }
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string library in roots.Where(Directory.Exists).SelectMany(Libraries).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { string folder = ManifestFolder(library); if (IsGame(folder)) found.Add(folder); }
                catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
            }
            return found.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}
