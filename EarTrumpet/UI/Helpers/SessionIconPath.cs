using EarTrumpet.DataModel.Audio;
using EarTrumpet.Interop;
using System;
using System.IO;
using System.Text;

namespace EarTrumpet.UI.Helpers
{
    internal static class SessionIconPath
    {
        private static readonly string SystemFolder = Environment.SystemDirectory + "\\";
        private static readonly string NativeFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative") + "\\";

        // Use the same filesystem view when checking and loading native Windows icons.
        internal static string NativePath(string path)
        {
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess &&
                path.StartsWith(SystemFolder, StringComparison.OrdinalIgnoreCase))
                return NativeFolder + path.Substring(SystemFolder.Length);
            return path;
        }

        internal static string Find(IAudioDeviceSession session, string exeName)
        {
            if (!session.IsDesktopApp || session.IsSystemSoundsSession || string.IsNullOrWhiteSpace(exeName))
                return null;

            if (session.Children != null)
            {
                foreach (var child in session.Children)
                {
                    var path = Find(child, exeName);
                    if (path != null) return path;
                }
                return null;
            }

            if (!string.Equals(session.ExeName, exeName, StringComparison.OrdinalIgnoreCase)) return null;
            return Resolve(session.Id, exeName);
        }

        // Some desktop session IDs contain endpoint|image.exe%b{...}|instance.
        // Treat this as an optional hint and accept only a matching local executable.
        internal static string Resolve(string id, string exeName)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(exeName)) return null;
            int start = id.IndexOf('|') + 1;
            if (start <= 1) return null;
            int end = id.IndexOf(".exe%b", start, StringComparison.OrdinalIgnoreCase);
            if (end < 0) return null;
            string image = id.Substring(start, end + 4 - start);
            if (image.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
                !image.EndsWith("\\" + exeName + ".exe", StringComparison.OrdinalIgnoreCase)) return null;

            try
            {
                if (image.StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase))
                {
                    var target = new StringBuilder(1024);
                    foreach (var root in Environment.GetLogicalDrives())
                    {
                        string drive = root.Substring(0, 2);
                        target.Clear();
                        if (Kernel32.QueryDosDevice(drive, target, target.Capacity) == 0) continue;
                        string volume = target.ToString();
                        if (!image.StartsWith(volume + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                        image = drive + image.Substring(volume.Length);
                        break;
                    }
                }

                if (image.Length < 4 || image[1] != ':' || image[2] != '\\' ||
                    image.IndexOf(':', 2) >= 0 || image.IndexOf('/') >= 0 ||
                    !string.Equals(Path.GetFullPath(image), image, StringComparison.OrdinalIgnoreCase))
                    return null;

                var type = new DriveInfo(image.Substring(0, 2)).DriveType;
                if (type != DriveType.Fixed && type != DriveType.Removable) return null;
                image = NativePath(image);
                return File.Exists(image) ? image : null;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                ex is UnauthorizedAccessException || ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                return null;
            }
        }
    }
}
