using EarTrumpet.DataModel.Audio;
using EarTrumpet.DataModel.WindowsAudio.Internal;
using EarTrumpet.DataModel.WindowsAudio;
using EarTrumpet.UI.ViewModels;
using EarTrumpet.UI.Views;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace EarTrumpet.UI.Controls
{
    // The first child is the existing EarTrumpet app/device row.
    public sealed class ChannelStrip : Grid
    {
        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(object), typeof(ChannelStrip),
            new PropertyMetadata(null, (d, e) => ((ChannelStrip)d).BindChannels(true)));
        public object Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

        private readonly List<INotifyPropertyChanged[]> groups = new List<INotifyPropertyChanged[]>();
        private readonly List<VolumeSlider> sliders = new List<VolumeSlider>();
        private readonly List<TextBlock> labels = new List<TextBlock>();
        private readonly List<INotifyCollectionChanged> collections = new List<INotifyCollectionChanged>();
        private Button arrow;
        private Ellipse dot;
        private TextBlock glyph;
        private StackPanel details;
        private bool linked, updating, ready, pending;
        private bool Device => Source is DeviceViewModel;
        private bool Expanded => details != null;

        public ChannelStrip()
        {
            Loaded += (s, e) =>
            {
                if (!ready) Setup();
                BindChannels(false);
            };
            Unloaded += (s, e) =>
            {
                if (Expanded) CloseRows();
                Disconnect();
            };
        }

        private TextBlock Label(string text)
        {
            return new TextBlock { Text = text, Style = (Style)FindResource("AppVolumeTextStyle"),
                Margin = new Thickness(0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center };
        }

        private Button ActionButton(object content, string name)
        {
            var button = new Button { Content = content, ToolTip = name, Padding = new Thickness(0),
                BorderThickness = new Thickness(1), Background = Brushes.Transparent, MinHeight = 30,
                Style = null, Template = (ControlTemplate)FindResource("ChannelButtonTemplate"),
                Height = 34, Margin = new Thickness(4,0,4,0), VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromArgb(45,145,153,167)) };

            AutomationProperties.SetName(button, name);
            return button;
        }

        private void Setup()
        {
            ready = true;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(37) });
            ColumnDefinitions.Add(new ColumnDefinition());
            SetColumn(Children[0], 1);
            glyph = Label("❯");
            glyph.RenderTransformOrigin = new Point(.5, .5);
            dot = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(41,158,255)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0,2,1,0), Visibility = Visibility.Hidden };
            var mark = new Grid { Width = 23, Height = 28 };
            mark.Children.Add(glyph);
            mark.Children.Add(dot);
            arrow = ActionButton(mark, "Channel levels");
            arrow.Margin = new Thickness(8,0,0,0);
            arrow.BorderThickness = new Thickness(0);
            arrow.Click += (s, e) => Toggle();
            Children.Add(arrow);
        }

        private AudioDevice endpoint;
        private string[] channelNames = Array.Empty<string>();

        private void Disconnect()
        {
            StopMetering();
            if (endpoint != null) endpoint.PropertyChanged -= LayoutChanged;
            endpoint = null;
            foreach (var collection in collections) collection.CollectionChanged -= SessionsChanged;
            collections.Clear();
            foreach (var group in groups)
                foreach (var channel in group) channel.PropertyChanged -= LevelChanged;
            groups.Clear();
        }

        // Process groups can be nested inside application groups.
        private IEnumerable<IAudioDeviceSession> Streams(IAudioDeviceSession session)
        {
            if (session.Children == null)
            {
                yield return session;
                yield break;
            }
            collections.Add(session.Children);
            session.Children.CollectionChanged += SessionsChanged;
            foreach (var child in session.Children)
                foreach (var stream in Streams(child)) yield return stream;
        }

        private void SessionsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() => BindChannels(false)));
        }

        private void LayoutChanged(object sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(AudioDevice.SpeakerMask)) BindChannels(false);
        }

        private void BindChannels(bool changed)
        {
            if (!ready || !IsLoaded) return;
            Disconnect();
            bool reopen = Expanded && !changed;
            if (Expanded) CloseRows();
            if (changed) linked = false;
            if (Source is DeviceViewModel device && device.ChannelDevice != null)
            {
                endpoint = device.ChannelDevice as AudioDevice;
                foreach (var ch in device.ChannelDevice.Channels)
                    groups.Add(new INotifyPropertyChanged[] { ch });
            }
            else if (Source is AppItemViewModel app)
            {
                var session = app.ChannelSession;
                endpoint = session.Parent as AudioDevice;
                var streams = Streams(session);
                groups.AddRange(streams.SelectMany(x => x.Channels.Select((ch,i) => new { ch,i }))
                    .GroupBy(x => x.i).OrderBy(g => g.Key)
                    .Select(g => g.Select(x => (INotifyPropertyChanged)x.ch).ToArray()));
            }
            foreach (var group in groups)
                foreach (var channel in group) channel.PropertyChanged += LevelChanged;
            if (endpoint != null) endpoint.PropertyChanged += LayoutChanged;
            channelNames = ChannelNames(groups.Count, endpoint?.SpeakerMask ?? 0);
            arrow.Visibility = groups.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            if (reopen && groups.Count > 1) Toggle();
            Refresh();
        }

        private void LevelChanged(object sender, PropertyChangedEventArgs args)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(QueueRefresh)); return; }
            QueueRefresh();
        }

        private void QueueRefresh()
        {
            if (pending) return;
            pending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => { pending = false; Refresh(); }));
        }

        private static float Read(INotifyPropertyChanged ch) =>
            ch is IAudioDeviceChannel d ? d.Level : ((IAudioDeviceSessionChannel)ch).Level;

        private static readonly string[] SpeakerNames =
        {
            "FL", "FR", "C", "LFE", "Back L", "Back R", "FLC", "FRC", "Back C",
            "Side L", "Side R", "Top C", "Top FL", "Top FC", "Top FR", "Top BL", "Top BC", "Top BR"
        };

        internal static string[] ChannelNames(int count, uint mask)
        {
            if (count == 2 && (mask == 3 || !AudioDevice.MatchesLayout(mask, count)))
                return new[] { "← L", "R →" };
            if (AudioDevice.MatchesLayout(mask, count))
                return SpeakerNames.Where((name, bit) => (mask & (1u << bit)) != 0).ToArray();
            if (count == 6) return new[] { "FL", "FR", "C", "LFE", "Sur L", "Sur R" };
            if (count == 8) return new[] { "FL", "FR", "C", "LFE", "Back L", "Back R", "Side L", "Side R" };
            return Enumerable.Range(1, count).Select(i => "Ch " + i).ToArray();
        }

        private string NameAt(int i) => channelNames[i];

        private void Refresh()
        {
            if (!ready || groups.Count == 0) return;
            updating = true;
            try
            {
                var values = groups.Select(g => g.Min(Read)).ToArray();
                var ceiling = Device ? groups.Max(g => g.Max(Read)) : 1f;
                bool custom = values.Any(x => x < ceiling - .00001f);
                dot.Visibility = custom ? Visibility.Visible : Visibility.Hidden;
                string description = (Device ? "Speaker levels" : "Channel gain") +
                    (custom ? " · Custom" : "") + "\n" +
                    string.Join("  ", values.Select((v,i) => NameAt(i) + " " + (100*v).ToString("0.#") + "%"));
                arrow.ToolTip = description;
                AutomationProperties.SetName(arrow, description);
                for (int i = 0; i < sliders.Count; i++)
                {
                    sliders[i].Value = values[i] * 100;
                    var mixed = groups[i].Any(ch => Math.Abs(Read(ch) - values[i]) > .00001);
                    labels[i].Text = (values[i]*100).ToString("0.#") + "%" + (mixed ? "*" : "");
                    labels[i].ToolTip = mixed ? "Lowest of multiple sessions. Adjusting changes all matching sessions." : null;
                }
            }
            finally { updating = false; }
            UpdateMeters();
        }

        private void Write(int index, float value)
        {
            if (updating || !Expanded) return;
            updating = true;
            try
            {
                for (int i = 0; i < groups.Count; i++)
                    if (index == -1 || linked || index == i)
                        foreach (var ch in groups[i])
                        {
                            if (ch is IAudioDeviceChannel d) d.Level = value;
                            else ((IAudioDeviceSessionChannel)ch).Level = value;
                        }
            }
            catch (System.Runtime.InteropServices.COMException) { /* Endpoint disconnected. */ }
            finally { updating = false; QueueRefresh(); }
        }

        private AudioSessionViewModel meterSource;

        private void StopMetering()
        {
            if (meterSource != null) meterSource.PropertyChanged -= MeterTick;
            meterSource = null;
        }

        private void MeterTick(object sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName != nameof(AudioSessionViewModel.PeakValue1) || !IsVisible) return;
            UpdateMeters();
        }

        private void UpdateMeters()
        {
            for (int i = 0; i < sliders.Count && i < groups.Count; i++)
            {
                // Grouped applications can contain streams with different gain settings.
                float peak = 0;
                foreach (var ch in groups[i])
                    if (ch is IChannelPeak meter) peak = Math.Max(peak, meter.Peak);
                peak = Math.Min(1f, peak);
                var bar = sliders[i];
                if (bar.PeakValue1 != peak) bar.PeakValue1 = bar.PeakValue2 = peak;
            }
        }

        // Share the action state across device headers in the same window.
        public static readonly DependencyProperty ExpandedCountProperty = DependencyProperty.RegisterAttached(
            "ExpandedCount", typeof(int), typeof(ChannelStrip), new PropertyMetadata(0));

        public static int GetExpandedCount(DependencyObject root) => (int)root.GetValue(ExpandedCountProperty);

        private Window expandedWindow;

        internal static void SetAllExpanded(DependencyObject node, bool expand)
        {
            if (node is ChannelStrip strip)
            {
                if (strip.Expanded != expand && strip.groups.Count > 1)
                    strip.Toggle(false);
                return;
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                SetAllExpanded(VisualTreeHelper.GetChild(node, i), expand);
        }

        private void CloseRows()
        {
            StopMetering();
            if (expandedWindow != null)
            {
                expandedWindow.SetValue(ExpandedCountProperty, GetExpandedCount(expandedWindow) - 1);
                expandedWindow = null;
            }
            Children.Remove(details);
            details = null;
            sliders.Clear();
            labels.Clear();
            glyph.RenderTransform = Transform.Identity;
        }

        private void Toggle(bool updateLayout = true)
        {
            if (Expanded) CloseRows();
            else
            {
                glyph.RenderTransform = new RotateTransform(90);
                details = new StackPanel { Margin = new Thickness(8,2,8,11) };
                SetRow(details, 1);
                SetColumnSpan(details, 2);
                Children.Add(details);
                expandedWindow = Window.GetWindow(this);
                if (expandedWindow != null)
                    expandedWindow.SetValue(ExpandedCountProperty, GetExpandedCount(expandedWindow) + 1);
                var rows = new StackPanel();
                details.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 222,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
                for (int i = 0; i < groups.Count; i++)
                {
                    int index = i;
                    var line = new Grid { Height = 34 };
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
                    line.ColumnDefinitions.Add(new ColumnDefinition());
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
                    line.Children.Add(Label(NameAt(i)));
                    var slider = new VolumeSlider { IsChannelMeter = true, Minimum = 0, Maximum = 100, SmallChange = 1,
                        Style = (Style)FindResource(typeof(Slider)) };
                    AutomationProperties.SetName(slider, NameAt(i) + " channel");
                    SetColumn(slider, 1);
                    line.Children.Add(slider);
                    sliders.Add(slider);
                    var label = Label("");
                    labels.Add(label);
                    SetColumn(label, 2);
                    line.Children.Add(label);
                    rows.Children.Add(line);
                    slider.ValueChanged += (s,e) => Write(index, (float)(e.NewValue/100));
                }
                var actions = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(19,7,1,0) };
                string title = groups.Count == 2 ? "Sync L/R" : "Sync all";
                var sync = ActionButton(null, "Link subsequent slider changes");
                void UpdateSyncFace()
                {
                    sync.Background = linked
                        ? (SystemParameters.HighContrast ? SystemColors.HighlightBrush : new SolidColorBrush(Color.FromRgb(0,103,184)))
                        : Brushes.Transparent;
                    sync.Content = linked ? new TextBlock
                    {
                        Text = "✓ " + title, FontSize = 12, FontWeight = FontWeights.SemiBold,
                        Foreground = SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : Brushes.White,
                        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
                    } : Label(title);
                    AutomationProperties.SetName(sync, title + (linked ? " on" : " off"));
                }
                UpdateSyncFace();
                sync.Click += (s,e) => { linked = !linked; UpdateSyncFace(); };
                actions.Children.Add(sync);
                var reset = ActionButton(Label(Device ? "Equalize" : "Reset to 100%"),
                    Device ? "Match the loudest channel without increasing master volume" : "Restore all channels for this app");
                reset.Click += (s,e) => Write(-1, Device ? groups.Max(g => g.Max(Read)) : 1f);
                actions.Children.Add(reset);
                details.Children.Add(actions);
                meterSource = Source as AudioSessionViewModel;
                if (meterSource != null) meterSource.PropertyChanged += MeterTick;
                Refresh();
            }
            if (updateLayout && Window.GetWindow(this) is FlyoutWindow window) window.UpdateChannelLayout();
        }
    }
}
