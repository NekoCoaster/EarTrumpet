using EarTrumpet.UI.Helpers;
using System;
using System.Diagnostics;

namespace EarTrumpet.UI.ViewModels
{
    public sealed class StartupSettingsPageViewModel : SettingsPageViewModel
    {
        private readonly Func<StartupShortcut> _shortcut;
        private bool _enabled;

        internal StartupSettingsPageViewModel(Func<StartupShortcut> shortcut) : base(null)
        {
            Title = "Startup";
            Glyph = "\xE7E8";
            _shortcut = shortcut;
            try { _enabled = _shortcut().Enabled; }
            catch (Exception ex) { ReportError(ex); }
        }

        public string Error { get; private set; }

        public bool StartWithWindows
        {
            get => _enabled;
            set
            {
                if (value == _enabled) return;
                try
                {
                    var shortcut = _shortcut();
                    shortcut.SetEnabled(value);
                    _enabled = shortcut.Enabled;
                    if (_enabled != value) throw new InvalidOperationException();
                    Error = null;
                }
                catch (Exception ex) { ReportError(ex); }
                RaisePropertyChanged(nameof(Error));
                RaisePropertyChanged(nameof(StartWithWindows));
            }
        }

        private void ReportError(Exception ex)
        {
            Trace.WriteLine(ex);
            Error = "Couldn’t access the startup shortcut. Check your Windows Startup folder and try again.";
        }
    }
}
