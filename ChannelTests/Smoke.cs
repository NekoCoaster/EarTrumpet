using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using EarTrumpet.DataModel.Audio;
using EarTrumpet.DataModel.WindowsAudio;
using EarTrumpet.UI.Controls;
using EarTrumpet.UI.ViewModels;
using EarTrumpet.UI.Views;
using System.IO;
using System.Runtime.InteropServices;
using EarTrumpet.DataModel.WindowsAudio.Internal;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EarTrumpet {
class FakeChannel : BindableBase, IAudioDeviceSessionChannel, DataModel.WindowsAudio.Internal.IChannelPeak {
    public float Raw;
    public float Peak => Raw*Level;
    float level=1;
    public float Level {get=>level; set { level=value; RaisePropertyChanged(nameof(Level)); }}
}
class FakeSession : BindableBase, IAudioDeviceSession {
    public FakeSession(int n){Channels=Enumerable.Range(0,n).Select(i=>new FakeChannel()).ToArray();}
    public IEnumerable<IAudioDeviceSessionChannel> Channels {get;}
    public IAudioDevice Parent=>null;
    public string Id { get; set; } = "channels";
    public string DisplayName=>"VRChat";
    public string ExeName { get; set; } = "VRChat";
    public string AppId=>"VRChat";
    public string IconPath { get; set; }
    public bool IsDesktopApp=>true;
    public bool IsSystemSoundsSession=>false;
    public int ProcessId=>0;
    public SessionState State=>SessionState.Active;
    public ObservableCollection<IAudioDeviceSession> Children {get;set;}
    public float Volume {get;set;}=1;
    public bool IsMuted {get;set;}
    public float PeakValue1=>0;
    public float PeakValue2=>0;
}
partial class App {
    static void Verify(bool b,string what){if(!b)throw new Exception(what);}
    static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static IEnumerable<DependencyObject> Descend(DependencyObject root){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var child=VisualTreeHelper.GetChild(root,i);
            yield return child;
            foreach(var c in Descend(child))yield return c;
        }
    }
    static void CheckSessionIcons(Window window)
    {
        string path = typeof(App).Assembly.Location;
        string name = Path.GetFileNameWithoutExtension(path);
        string id = "endpoint|" + path + "%b{group}|1%b123";
        var leaf = new FakeSession(2) { Id = id, ExeName = name };
        var group = new FakeSession(2) {
            ExeName = name, IconPath = "missing-icon-for-test.exe",
            Children = new ObservableCollection<IAudioDeviceSession> { new FakeSession(2), leaf }
        };
        Verify(UI.Helpers.SessionIconPath.Find(group, name) == path, "grouped executable fallback");
        Verify(UI.Helpers.SessionIconPath.Resolve(id, "different") == null, "mismatched executable");
        Verify(UI.Helpers.SessionIconPath.Resolve("endpoint|relative.exe%b{}", "relative") == null, "relative path");
        Verify(UI.Helpers.SessionIconPath.Resolve(@"endpoint|\\server\share\test.exe%b{}", "test") == null, "network path");
        Verify(UI.Helpers.SessionIconPath.Resolve("invalid", name) == null, "unknown session format");
        string audioHost = Path.Combine(Environment.SystemDirectory, "audiodg.exe");
        string nativeHost = UI.Helpers.SessionIconPath.NativePath(audioHost);
        if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            Verify(nativeHost == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Sysnative", "audiodg.exe"), "native Windows path before file check");
        if (File.Exists(nativeHost))
            Verify(UI.Helpers.SessionIconPath.Resolve("endpoint|" + audioHost + "%b{}", "audiodg") == nativeHost,
                "native audio host icon");
        string sibling = Environment.SystemDirectory + "Backup\\example.exe";
        Verify(UI.Helpers.SessionIconPath.NativePath(sibling) == sibling, "system directory boundary");
        Verify(UI.Helpers.SessionIconPath.Resolve(id.Replace(path, path + ".missing.exe"), name + ".exe.missing") == null, "missing file");

        var row = new AppItemView { DataContext = new AppItemViewModel(null, group) };
        window.Content = row;
        window.UpdateLayout();
        window.Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Verify(Descend(row).OfType<ImageEx>().First().Source != null, "fallback image loaded");
    }

    static void CheckSpeakerLayouts()
    {
        var format = Marshal.AllocHGlobal(40);
        try
        {
            Marshal.WriteInt16(format, 0, -2);
            Marshal.WriteInt16(format, 2, 8);
            Marshal.WriteInt16(format, 16, 22);
            Marshal.WriteInt32(format, 20, 0x560f);
            uint mask = AudioDevice.ReadFormatMask(format, 40);
            Verify(mask == 0x560f && ChannelStrip.ChannelNames(8, mask).Last() == "Top FR", "5.1.2");
            Verify(AudioDevice.ReadFormatMask(format, 39) == 0, "short format");
            Marshal.WriteInt16(format, 2, 6);
            Verify(AudioDevice.ReadFormatMask(format, 40) == 0, "invalid channel count");
        }
        finally { Marshal.FreeHGlobal(format); }
        Verify(ChannelStrip.ChannelNames(6, 0x3f)[4] == "Back L", "rear 5.1");
        Verify(ChannelStrip.ChannelNames(6, 0x60f)[4] == "Side L", "side 5.1");
        Verify(ChannelStrip.ChannelNames(12, 0x2d63f).Last() == "Top BR", "7.1.4");
        Verify(ChannelStrip.ChannelNames(2, 0x60f)[0] == "← L", "stereo on surround device");
        Verify(ChannelStrip.ChannelNames(16, 0)[15] == "Ch 16", "unknown layout");
    }

    static void CheckDeviceReset()
    {
        var nested = new FakeSession(8) { Volume = .45f, IsMuted = true };
        var group = new FakeSession(2) { Children = new ObservableCollection<IAudioDeviceSession> { nested } };
        var stereo = new FakeSession(2);
        var otherDevice = new FakeSession(2);
        nested.Channels.Last().Level = stereo.Channels.First().Level = otherDevice.Channels.First().Level = .12f;
        DeviceViewModel.ResetAppChannels(new[] { group, stereo });
        Verify(nested.Channels.Concat(stereo.Channels).All(ch => ch.Level == 1), "all app channels");
        Verify(nested.Volume == .45f && nested.IsMuted && otherDevice.Channels.First().Level == .12f, "reset scope");
    }

    static void CheckStartup(Window window)
    {
        var folder = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-" + Guid.NewGuid()));
        var link = Path.Combine(folder.FullName, "EarTrumpet Channels.lnk");
        try
        {
            var startup = new UI.Helpers.StartupShortcut(folder.FullName, typeof(App).Assembly.Location);
            var page = new StartupSettingsPageViewModel(() => startup);
            var settings = new SettingsWindow {
                DataContext = new SettingsViewModel("Settings", Array.Empty<SettingsCategoryViewModel>())
            };
            var template = (DataTemplate)settings.Resources[new DataTemplateKey(typeof(StartupSettingsPageViewModel))];
            var content = (FrameworkElement)template.LoadContent();
            content.DataContext = page;
            UI.Themes.Options.SetSource(content, UI.Themes.Options.SourceKind.App);
            content.VerticalAlignment = VerticalAlignment.Top;
            window.Content = content;
            window.UpdateLayout();
            var box = Descend(content).OfType<CheckBox>().Single();
            Verify(box.IsChecked == false && !File.Exists(link), "portable startup defaults off");
            box.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            Verify(page.Error == null && startup.Enabled && File.Exists(link), "enable sign-in");
            window.UpdateLayout();
            window.Dispatcher.Invoke(new Action(()=>{}), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Verify(box.ActualWidth > 0 && box.ActualHeight > 0, "startup control layout");
            var moved = new UI.Helpers.StartupShortcut(folder.FullName, Path.Combine(folder.FullName, "EarTrumpet.exe"));
            moved.RepairMovedShortcut();
            Verify(startup.Enabled, "keep an existing target");
            moved.SetEnabled(true);
            startup.RepairMovedShortcut();
            Verify(startup.Enabled, "repair moved shortcut");
            box.SetCurrentValue(CheckBox.IsCheckedProperty, false);
            Verify(!startup.Enabled && !File.Exists(link), "disable sign-in");
            startup.RepairMovedShortcut();
            Verify(!File.Exists(link), "keep startup disabled");
            window.Content = null;
        }
        finally
        {
            File.Delete(link);
            folder.Delete();
        }
    }

    void CheckChannels(){
        string log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks.txt");
        try{
            ((UI.Themes.Manager)Resources["ThemeManager"]).Load();
            var window=new Window {Width=360,Height=500,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Opacity=0,Background=Brushes.Black};
            window.Show();
            CheckStartup(window);
            File.AppendAllText(log, "Startup controls passed\n");
            CheckSessionIcons(window);
            File.AppendAllText(log, "Session icon fallback passed\n");
            CheckSpeakerLayouts();
            CheckDeviceReset();
            File.AppendAllText(log, "Layouts and device reset passed\n");
            foreach(int n in new[]{1,2,6,8,12,16}){
                var data=new FakeSession(n);
                var quiet=new FakeSession(n);
                quiet.Channels.First().Level=.126f;
                ((FakeChannel)quiet.Channels.First()).Raw=.8f;
                ((FakeChannel)quiet.Channels.Last()).Raw=.35f;
                data.Children=new ObservableCollection<IAudioDeviceSession>{new FakeSession(n),new FakeSession(n){Children=new ObservableCollection<IAudioDeviceSession>{quiet}}};
                var row=new AppItemView {DataContext=new AppItemViewModel(null,data),VerticalAlignment=VerticalAlignment.Top};
                window.Content=row;
                window.UpdateLayout();
                Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                var panel=(ChannelStrip)row.Content;
                var arrow=(Button)panel.Children[1];
                Verify((arrow.Visibility==Visibility.Visible)==(n>1),"visibility");
                if(n>1){
                    Click(arrow);
                    window.UpdateLayout();
                Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    var stack=(StackPanel)panel.Children[2];
                    var rows=(StackPanel)((ScrollViewer)stack.Children[0]).Content;
                    Verify(rows.Children.Count==n,"channel count");
                    var slider=(VolumeSlider)((Grid)rows.Children[0]).Children[1];
                    var last=(VolumeSlider)((Grid)rows.Children[n-1]).Children[1];
                    Verify(Math.Abs(slider.PeakValue1-.1008)<.001 && last.PeakValue1==.35f,"separate peaks");
                    var fill=(Border)slider.Template.FindName("PeakMeter1",slider);
                    var thumb=(FrameworkElement)slider.Template.FindName("SliderThumb",slider);
                    Verify(Math.Abs(fill.Width-(slider.ActualWidth-thumb.ActualWidth)*.1008)<.2,"gain applied once");
                    Verify(Math.Abs(slider.Value-12.6)<.01,"quiet secondary session");
                    if(n==6){
                        var image=new RenderTargetBitmap(360,340,96,96,PixelFormats.Pbgra32);
                        image.Render(row);
                        var png=new PngBitmapEncoder();
                        png.Frames.Add(BitmapFrame.Create(image));
                        using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"layout.png")))png.Save(f);
                    }
                    slider.Value=42;
                    ((AudioSessionViewModel)panel.Source).UpdatePeakValueForeground();
                    Verify(Math.Abs(slider.PeakValue1-.336)<.001 && last.PeakValue1==.35f,"meter follows gain");
                    Verify(quiet.Channels.Last().Level==1,"independent slider");
                    var actions=(Panel)stack.Children[1];
                    var sync=(Button)actions.Children[0];
                    var face=(Border)sync.Template.FindName("Surface",sync);
                    var feedback=(Border)sync.Template.FindName("Feedback",sync);
                    Verify(face.CornerRadius==feedback.CornerRadius && face.CornerRadius.TopLeft==5,"rounded hover");
                    Verify(arrow.TranslatePoint(new Point(0,0),panel).X>=8,"left gutter");
                    Verify(face.Background==Brushes.Transparent,"sync starts clear");
                    Click(sync);
                    window.UpdateLayout();
                    Verify(face.Background!=Brushes.Transparent && face.ActualWidth>sync.ActualWidth*.85,"full sync fill");
                    Click(sync);
                    Verify(face.Background==Brushes.Transparent,"sync clears");
                    if(n==2 || n==6){
                        foreach(var stream in new[]{data.Children.First(),quiet}){
                            int i=0;
                            foreach(FakeChannel ch in stream.Channels){
                                ch.Level=n==2?.126f:new[]{1f,.86f,.94f,.62f,.75f,.8f}[i];
                                ch.Raw=new[]{.84f,.48f,.38f,.72f,.52f,.31f}[i++];
                            }
                        }
                        Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                        window.UpdateLayout();
                        // Dark palette for a standalone test window without tray theme resources.
                        foreach(var text in Descend(row).OfType<TextBlock>()) text.Foreground=Brushes.White;
                        foreach(var control in Descend(row).OfType<Control>())
                            if(control.Name=="SliderThumb" || control.Name=="SliderLeft") control.Foreground=new SolidColorBrush(Color.FromRgb(0,128,222));
                            else if(control.Name=="SliderRight") control.Foreground=Brushes.DimGray;
                        foreach(var part in Descend(row).OfType<Border>())
                            if(part.Name.StartsWith("PeakMeter"))part.Background=Brushes.White;
                        window.UpdateLayout();
                        var surface=new DrawingVisual();
                        var rect=new Rect(0,0,row.ActualWidth,row.ActualHeight);
                        using(var dc=surface.RenderOpen()){
                            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(25,25,25)),null,rect);
                            dc.DrawRectangle(new VisualBrush(row),null,rect);
                        }
                        var shot=new RenderTargetBitmap(720,(int)rect.Height*2,192,192,PixelFormats.Pbgra32);
                        shot.Render(surface);
                        var encoder=new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(shot));
                        using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"channels-"+n+".png")))encoder.Save(f);
                    }
                    Click(sync);
                    slider.Value=58;
                    Verify(new[]{data.Children.First(),quiet}.All(x=>x.Channels.All(y=>Math.Abs(y.Level-.58)<.001)),"sync");
                    Click((Button)actions.Children[1]);
                    Verify(new[]{data.Children.First(),quiet}.All(x=>x.Channels.All(y=>y.Level==1)),"reset");
                    var timer = new FlyoutWindow.ChannelCollapseTimer(window, TimeSpan.FromMilliseconds(30));
                    timer.PanelHidden();
                    timer.PanelOpening();
                    System.Threading.Thread.Sleep(45);
                    Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    Verify(panel.Children.Count == 3, "early reopen cancels collapse");
                    timer.PanelHidden();
                    System.Threading.Thread.Sleep(45);
                    Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    Verify(panel.Children.Count==2,"timed collapse");
                }
                File.AppendAllText(log,n+" channels passed\n");
            }
            var manager = WindowsAudioFactory.Create(AudioDeviceKind.Playback);
            CollectionViewModel = new DeviceCollectionViewModel(manager, Settings);
            for(int j=0;j<60;j++){
                Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                System.Threading.Thread.Sleep(20);
            }
            Verify(CollectionViewModel.AllDevices.Count>0,"no device enumeration");
            foreach(var dev in CollectionViewModel.AllDevices.ToArray()){
                manager.UpdatePeakValues();
                var view=new DeviceView {Device=dev,Width=360};
                window.Content=view;
                window.UpdateLayout();
                Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                var strips=Descend(view).OfType<ChannelStrip>().ToArray();
                var endpoint=strips.First(p=>p.Source is DeviceViewModel);
                var button=(Button)endpoint.Children[1];
                int count=dev.ChannelDevice.Channels.Count();
                var resetButton = view.ResetChannelsButton;
                var toggleButton = view.ToggleAllButton;
                Verify(view.ToggleAllLabel.Text == "Expand All", "initial expand action");
                Verify(resetButton.IsVisible && toggleButton.IsVisible, "device actions visible");
                Verify(Math.Abs(resetButton.ActualWidth - toggleButton.ActualWidth) <= 1, "equal button widths");
                Verify(Math.Abs(resetButton.ActualWidth + toggleButton.ActualWidth + 32 - endpoint.ActualWidth) <= 1, "full width actions");
                Verify(((TextBlock)resetButton.Content).ActualWidth <= resetButton.ActualWidth, "reset label fits");
                File.AppendAllText(log, "Speaker mask " + ((AudioDevice)dev.ChannelDevice).SpeakerMask.ToString("X") + "\n");
                Verify((button.Visibility==Visibility.Visible)==(count>1),"master disclosure");
                if(count>1){
                    Click(button);window.UpdateLayout();
                    Verify(endpoint.ActualHeight>100,"master expansion");
                    Verify(view.ToggleAllLabel.Text == "Collapse All", "single speaker expansion");
                    Click(button);
                    window.UpdateLayout();
                    Verify(view.ToggleAllLabel.Text == "Expand All", "last section closed");
                }
                System.Threading.Thread.Sleep(80);
                manager.UpdatePeakValues();
                var appStrip=strips.OrderByDescending(x=>(x.Source as AppItemViewModel)?.DisplayName=="VRChat").ThenByDescending(x=>(x.Source as AppItemViewModel)?.PeakValue1??0).FirstOrDefault(x=>x.Source is AppItemViewModel && x.Children[1].IsVisible);
                if(appStrip!=null){
                    Click((Button)appStrip.Children[1]);window.UpdateLayout();
                    Verify(appStrip.ActualHeight>100,"app expansion");
                    Verify(view.ToggleAllLabel.Text == "Collapse All", "single app expansion");
                    System.Threading.Thread.Sleep(80);
                    manager.UpdatePeakValues();
                    dev.UpdatePeakValueForeground();
                    var bars=Descend(appStrip).OfType<VolumeSlider>().Where(b=>b.IsChannelMeter);
                    File.AppendAllText(log,"Master "+((AppItemViewModel)appStrip.Source).PeakValue1+" "+((AppItemViewModel)appStrip.Source).PeakValue2+" Live peaks "+string.Join(", ",bars.Select(b=>b.PeakValue1.ToString("F4")))+"\n");
                }
                if (appStrip != null) Click(toggleButton);
                window.UpdateLayout();
                Verify(strips.All(strip => strip.Children.Count == 2), "collapse partially open rows");
                Click(toggleButton);
                window.UpdateLayout();
                var eligible = strips.Where(strip => strip.Children[1].IsVisible).ToArray();
                Verify(eligible.All(strip => strip.Children.Count == 3), "expand all available rows");
                if (eligible.Length > 1)
                {
                    Click((Button)eligible[0].Children[1]);
                    window.UpdateLayout();
                    Verify(view.ToggleAllLabel.Text == "Collapse All", "other rows remain open");
                }
                var timeout = new FlyoutWindow.ChannelCollapseTimer(view, TimeSpan.FromMilliseconds(30));
                timeout.PanelHidden();
                System.Threading.Thread.Sleep(50);
                Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                Verify(view.ToggleAllLabel.Text == "Expand All" && ChannelStrip.GetExpandedCount(window) == 0, "timeout restores expand action");
                Click(toggleButton);
                Click(toggleButton);
                window.UpdateLayout();
                Verify(strips.All(strip => strip.Children.Count == 2), "collapse all app and device rows");
                File.AppendAllText(log,dev.DisplayName+" channels="+count+" strips="+strips.Length+" app expanded="+(appStrip!=null)+"\n");
            }
            Shutdown();
        }catch(Exception ex){File.AppendAllText(log,ex.ToString());Environment.Exit(1);}
    }
}
}
