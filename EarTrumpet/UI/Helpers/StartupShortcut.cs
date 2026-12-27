using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace EarTrumpet.UI.Helpers
{
    internal sealed class StartupShortcut
    {
        private const string Description = "Start EarTrumpet Channels with Windows";
        private readonly string _link;
        private readonly string _executable;

        internal StartupShortcut(string folder, string executable)
        {
            if (string.IsNullOrEmpty(folder)) throw new DirectoryNotFoundException();
            _link = Path.Combine(folder, "EarTrumpet Channels.lnk");
            _executable = executable;
        }

        internal static StartupShortcut Current => new StartupShortcut(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.Create),
            Assembly.GetExecutingAssembly().Location);

        internal bool Enabled => File.Exists(_link) && IsCurrent(ReadTarget());

        private bool IsCurrent(string path) => string.Equals(path, _executable, StringComparison.OrdinalIgnoreCase);

        private string ReadTarget()
        {
            string target = null;
            WithShortcut(link => { target = link.TargetPath; });
            return target;
        }

        private void WithShortcut(Action<dynamic> action)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try
            {
                dynamic link = shell.CreateShortcut(_link);
                try { action(link); }
                finally { Marshal.ReleaseComObject(link); }
            }
            finally { Marshal.ReleaseComObject(shell); }
        }

        internal void SetEnabled(bool enabled)
        {
            if (!enabled)
            {
                if (Enabled) File.Delete(_link);
                return;
            }

            WithShortcut(link =>
            {
                string target = link.TargetPath;
                if (File.Exists(_link) && !IsCurrent(target) &&
                    !string.Equals(Path.GetFileName(target), "EarTrumpet.exe", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The startup shortcut belongs to another application.");

                link.TargetPath = _executable;
                link.Arguments = "";
                link.WorkingDirectory = Path.GetDirectoryName(_executable);
                link.IconLocation = _executable + ",0";
                link.Description = Description;
                link.Save();
            });
        }

        internal void RepairMovedShortcut()
        {
            if (!File.Exists(_link)) return;
            bool repair = false;
            WithShortcut(link =>
            {
                string target = link.TargetPath;
                repair = link.Description == Description && !IsCurrent(target) &&
                    string.Equals(Path.GetFileName(target), "EarTrumpet.exe", StringComparison.OrdinalIgnoreCase) &&
                    !target.StartsWith(@"\\", StringComparison.Ordinal) && !File.Exists(target);
            });
            if (repair) SetEnabled(true);
        }

        internal static void RepairOnLaunch()
        {
            try { Current.RepairMovedShortcut(); }
            catch (Exception ex) { Trace.WriteLine(ex); }
        }
    }
}
