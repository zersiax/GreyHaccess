using System;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GreyHaccessInstaller
{
    /// <summary>
    /// Entry point of the GreyHaccess installer.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Use the current Windows Forms accessibility behaviour, including UI Automation notifications.
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures", false);
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.2", false);
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.3", false);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var mutex = new Mutex(false, @"Local\GreyHaccessInstaller"))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired)
                {
                    MessageBox.Show("The GreyHaccess installer is already running.", InstallerForm.Title);
                    return;
                }
                try
                {
                    // An administrator restart passes the chosen folder along.
                    string folder = null;
                    if (args.Length == 2 && args[0] == "--folder64")
                        try { folder = Encoding.UTF8.GetString(Convert.FromBase64String(args[1])); } catch (FormatException) { }
                    Application.Run(new InstallerForm(folder));
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
