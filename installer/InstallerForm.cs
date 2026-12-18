using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace GreyHaccessInstaller
{
    /// <summary>
    /// Read-only status field whose changes screen readers announce politely.
    /// </summary>
    internal sealed class StatusBox : TextBox, IAutomationLiveRegion
    {
        public AutomationLiveSetting LiveSetting { get; set; } = AutomationLiveSetting.Polite;

        internal void AnnounceChange()
        {
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            if (!AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, Text))
                AccessibilityObject.RaiseLiveRegionChanged();
        }
    }

    /// <summary>
    /// The installer window: choose the game folder, then install or reinstall.
    /// </summary>
    internal sealed class InstallerForm : Form
    {
        internal const string Title = "GreyHaccess Installer";
        private const string ManualUrl = "https://github.com/zersiax/GreyHaccess#readme";

        private readonly ComboBox _folder = new ComboBox { Dock = DockStyle.Fill, AccessibleName = "Grey Hack game folder", TabIndex = 1 };
        private readonly Button _browse = new Button { Text = "&Browse...", AutoSize = true, TabIndex = 2 };
        private readonly Button _detect = new Button { Text = "&Detect Steam folders", AutoSize = true, TabIndex = 3 };
        private readonly Label _summary = new Label { AutoSize = true, MaximumSize = new Size(760, 0) };
        private readonly Button _install = new Button { Text = "&Install or update", AutoSize = true, TabIndex = 0 };
        private readonly Button _reinstall = new Button { Text = "&Reinstall all files", AutoSize = true, TabIndex = 1 };
        private readonly StatusBox _status = new StatusBox { ReadOnly = true, Multiline = true, Height = 52, Dock = DockStyle.Fill, AccessibleName = "Installation status", TabIndex = 3 };
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Fill, AccessibleName = "Progress", Height = 22 };
        private readonly ListBox _log = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Progress log", HorizontalScrollbar = true, TabIndex = 4 };
        private readonly Button _manual = new Button { Text = "Open the &manual", AutoSize = true, TabIndex = 0 };
        private readonly Button _openLog = new Button { Text = "Open &log file", AutoSize = true, TabIndex = 1 };
        private readonly Button _admin = new Button { Text = "Restart as &administrator", AutoSize = true, Visible = false, TabIndex = 2 };
        private readonly Button _close = new Button { Text = "Close", AutoSize = true, TabIndex = 3 };
        private readonly string _dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GreyHaccess", "Installer");
        private readonly string _version = Application.ProductVersion;
        private string _logPath;
        private bool _busy;
        private CancellationTokenSource _cancellation;

        internal InstallerForm(string initialFolder)
        {
            Text = Title;
            AccessibleName = Text;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 570);
            MinimumSize = new Size(700, 560);
            StartPosition = FormStartPosition.CenterScreen;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 9 };
            for (int row = 0; row < 5; row++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { Text = "Install or update GreyHaccess " + _version, Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = "Installs the screen reader mod into your Grey Hack folder. If MelonLoader 0.7.3 or newer is missing,\r\n"
                    + "it is downloaded from its official GitHub release and checked first. Close Grey Hack before you start.\r\n"
                    + "Your saves and other mods are kept.",
                AutoSize = true,
                Margin = new Padding(3, 8, 3, 12)
            }, 0, 1);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 1 };
            actions.Controls.AddRange(new Control[] { _install, _reinstall });
            var pathRow = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Fill, TabIndex = 0 };
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.Controls.Add(new Label { Text = "&Game folder:", AutoSize = true, Anchor = AnchorStyles.Left, TabIndex = 0 }, 0, 0);
            pathRow.Controls.Add(_folder, 1, 0); pathRow.Controls.Add(_browse, 2, 0); pathRow.Controls.Add(_detect, 3, 0);
            layout.Controls.Add(pathRow, 0, 2);
            layout.Controls.Add(_summary, 0, 3);
            layout.Controls.Add(actions, 0, 4);
            layout.Controls.Add(_status, 0, 5); layout.Controls.Add(_progress, 0, 6); layout.Controls.Add(_log, 0, 7);
            var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 5 };
            footer.Controls.AddRange(new Control[] { _manual, _openLog, _admin, _close });
            layout.Controls.Add(footer, 0, 8);
            Controls.Add(layout);
            AcceptButton = _install;
            CancelButton = _close;
            _folder.AccessibleDescription = "Choose a detected Steam installation or type the folder that contains Grey Hack.exe. Alt+G moves here.";
            _install.AccessibleDescription = "Installs GreyHaccess, Prism and, if needed, MelonLoader. Only missing or changed files are written. Replaced files are backed up.";
            _reinstall.AccessibleDescription = "Writes every GreyHaccess file again, even those that already match. Use it to repair an installation.";
            _status.AccessibleDescription = "The current step and the result. Ctrl+A and Ctrl+C copy the text.";
            _log.AccessibleDescription = "Up and Down review the installation steps.";
            _install.Click += async (s, e) => await Run(t => Install(false, t));
            _reinstall.Click += async (s, e) => await Run(t => Install(true, t));
            _browse.Click += (s, e) => Browse();
            _detect.Click += (s, e) => Detect(true);
            _folder.TextChanged += (s, e) => RefreshSummary();
            _close.Click += (s, e) => { if (_busy) _cancellation.Cancel(); else Close(); };
            _manual.Click += (s, e) => Open(ManualUrl);
            _openLog.Click += (s, e) => { if (_logPath != null) Open(_logPath); };
            _admin.Click += (s, e) => RestartElevated();
            FormClosing += (s, e) =>
            {
                if (!_busy) return;
                e.Cancel = true; _cancellation.Cancel();
                SetStatus("Canceling. Waiting for the current step and any file restoration to finish.");
            };
            Shown += (s, e) =>
            {
                Detect(false);
                if (!string.IsNullOrWhiteSpace(initialFolder)) _folder.Text = initialFolder;
                Log(GameLocator.IsGame(Folder)
                    ? "Grey Hack found in " + Folder + ". " + _summary.Text + " Press Enter to install."
                    : "Grey Hack wasn't found in your Steam libraries. Type the folder that contains Grey Hack.exe, or choose Browse.");
                if (_install.Enabled) _install.Focus(); else _folder.Focus();
            };
            RefreshSummary();
        }

        private string Folder => _folder.Text.Trim().Trim('"');

        private void SetStatus(string message)
        {
            _status.Text = message;
            _status.AnnounceChange();
        }

        /// <summary>Adds a line to the log list and file, and announces it in the status field.</summary>
        private void Log(string message)
        {
            Record(message);
            SetStatus(message);
        }

        /// <summary>Adds a line to the log list and file without announcing it, for per-file steps.</summary>
        private void Record(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + " " + message;
            _log.Items.Add(line);
            if (!_log.Focused) _log.TopIndex = Math.Max(0, _log.Items.Count - 1);
            if (_logPath != null) try { File.AppendAllText(_logPath, line + Environment.NewLine); } catch (IOException) { }
        }

        private void RefreshSummary()
        {
            bool valid = false;
            string text = "Choose the Grey Hack folder.";
            try
            {
                valid = GameLocator.IsGame(Folder);
                if (valid)
                {
                    var loader = GameLocator.MelonLoaderVersion(Folder);
                    text = "GreyHaccess in this folder: " + GameLocator.InstalledVersion(Folder) + ". This installer: " + _version + ". "
                        + (loader == null ? "MelonLoader: not installed, it will be downloaded."
                            : loader < GameLocator.RequiredMelonLoader ? "MelonLoader: " + loader + ", too old, version 0.7.3 will be downloaded."
                            : "MelonLoader: " + loader + ".");
                }
                else if (Folder.Length > 0) text = "This folder doesn't contain Grey Hack.exe.";
            }
            catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { text = "Access to this folder was denied."; }
            _summary.Text = text;
            _summary.AccessibleName = "Summary: " + text;
            _install.Enabled = _reinstall.Enabled = !_busy && valid;
            _browse.Enabled = _detect.Enabled = _folder.Enabled = !_busy;
            _openLog.Enabled = !_busy && _logPath != null;
        }

        private void Detect(bool announce)
        {
            try
            {
                var paths = GameLocator.Find(); _folder.Items.Clear(); _folder.Items.AddRange(paths);
                if (paths.Length > 0 && (!GameLocator.IsGame(Folder) || announce)) _folder.Text = paths[0];
                if (announce) Log(paths.Length == 0 ? "No Steam copy of Grey Hack found. Type the game folder or choose Browse."
                    : "Found " + paths.Length + (paths.Length == 1 ? " Grey Hack installation." : " Grey Hack installations. Choose one in the game folder list."));
            }
            catch (Exception error) { Log("Automatic detection failed. Choose Browse to pick the game folder. " + error.Message); }
            RefreshSummary();
        }

        private void Browse()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose the Grey Hack folder, the one that contains Grey Hack.exe", ShowNewFolderButton = false, SelectedPath = Directory.Exists(Folder) ? Folder : "" })
                if (dialog.ShowDialog(this) == DialogResult.OK) _folder.Text = dialog.SelectedPath;
            Log(GameLocator.IsGame(Folder) ? _summary.Text : "Choose the game folder itself, the one that contains Grey Hack.exe.");
            _folder.Focus();
        }

        private async Task Run(Func<CancellationToken, Task> action)
        {
            if (_busy) return;
            _busy = true; _cancellation = new CancellationTokenSource(); _close.Text = "Cancel"; _admin.Visible = false;
            RefreshSummary();
            try
            {
                if (_logPath == null)
                {
                    string directory = Path.Combine(_dataRoot, "Logs"); Directory.CreateDirectory(directory);
                    _logPath = Path.Combine(directory, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".log");
                }
                await action(_cancellation.Token);
            }
            catch (OperationCanceledException) { Log("Canceled. Any files this attempt replaced were restored."); _status.Focus(); }
            catch (Exception error)
            {
                Log(error.Message);
                _admin.Visible = error is UnauthorizedAccessException || error is SecurityException;
                MessageBox.Show(this, error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                _status.Focus();
            }
            finally { _busy = false; _cancellation.Dispose(); _cancellation = null; _close.Text = "Close"; RefreshSummary(); }
        }

        private async Task Install(bool reinstall, CancellationToken token)
        {
            string target = Folder;
            if (!GameLocator.IsGame(target)) throw new IOException("Choose the Grey Hack folder first. It contains Grey Hack.exe.");
            if (GameLocator.Running()) throw new IOException("Close Grey Hack before installing GreyHaccess.");
            string workRoot = Path.Combine(Path.GetTempPath(), "GreyHaccess-Installer");
            string work = Path.Combine(workRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            _progress.Value = 0;
            try
            {
                Log("Checking the GreyHaccess files in this installer.");
                var package = await Task.Run(() => InstallEngine.StagePayload(typeof(InstallEngine).Assembly, Path.Combine(work, "payload"), token), token);
                var loader = GameLocator.MelonLoaderVersion(target);
                if (loader == null || loader < GameLocator.RequiredMelonLoader)
                {
                    Log((loader == null ? "MelonLoader isn't installed." : "MelonLoader " + loader + " is too old.") + " Downloading MelonLoader 0.7.3 from GitHub.");
                    string zip = Path.Combine(work, "MelonLoader.x64.zip");
                    int reported = -1;
                    var download = new Progress<int>(p =>
                    {
                        _progress.Value = Math.Min(100, Math.Max(0, p));
                        if (p / 25 != reported) { reported = p / 25; Record("Downloading MelonLoader: " + p + "%."); }
                    });
                    using (var downloader = new Downloader()) await downloader.DownloadMelonLoader(zip, download, token);
                    Log("MelonLoader downloaded and its checksum verified.");
                    package.AddRange(await Task.Run(() => InstallEngine.StageMelonLoader(zip, Path.Combine(work, "melonloader"), token), token));
                }
                else Record("MelonLoader " + loader + " is already installed.");
                string backup = Path.Combine(_dataRoot, "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                Log("Installing GreyHaccess " + _version + " into " + target + ".");
                var steps = new Progress<string>(Record);
                var result = await Task.Run(() => InstallEngine.Apply(package, target, backup, reinstall, token, steps, InstallEngine.Obsolete), token);
                string message = result.Changed == 0 && result.Removed == 0
                    ? "GreyHaccess " + _version + " is already installed and every file matches. Nothing needed to change."
                    : "GreyHaccess " + _version + " is installed. " + result.Changed + " files written, " + result.Unchanged + " already matched."
                        + " Start your screen reader, then start Grey Hack through Steam. The first start with MelonLoader takes a little longer.";
                if (result.BackupFolder != null) Record("Previous files and the installation record: " + result.BackupFolder);
                _progress.Value = 100;
                Log(message);
                MessageBox.Show(this, message, "GreyHaccess installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _status.Focus();
            }
            finally
            {
                // The work folder was created by this attempt and holds no links.
                string full = Path.GetFullPath(work);
                if (full.StartsWith(Path.GetFullPath(workRoot) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    try { Directory.Delete(full, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private void RestartElevated()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--folder64 " + Convert.ToBase64String(Encoding.UTF8.GetBytes(Folder))) { UseShellExecute = true, Verb = "runas" });
                Close();
            }
            catch (System.ComponentModel.Win32Exception error) { Log("The administrator restart was canceled or isn't available. " + error.Message); }
        }

        private void Open(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Can't open", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
