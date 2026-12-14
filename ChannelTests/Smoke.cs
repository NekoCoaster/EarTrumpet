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
    public string Id=>"channels";
    public string DisplayName=>"VRChat";
    public string ExeName=>"VRChat";
    public string AppId=>"VRChat";
    public string IconPath=>null;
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
    void CheckChannels(){
        string log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks.txt");
        try{
            ((UI.Themes.Manager)Resources["ThemeManager"]).Load();
            var window=new Window {Width=360,Height=500,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Opacity=0,Background=Brushes.Black};
            window.Show();
            foreach(int n in new[]{1,2,6,8,16}){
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
                    Click(sync);
                    if(n==2 || n==6){
                        foreach(var stream in new[]{data.Children.First(),quiet}){
                            int i=0;
                            foreach(FakeChannel ch in stream.Channels){
                                ch.Level=n==2?.126f:new[]{1f,.86f,.94f,.62f,.75f,.8f}[i];
                                ch.Raw=new[]{.84f,.48f,.38f,.72f,.52f,.31f}[i++];
                            }
                        }
                        Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                        if(n==2) Click(sync);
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
                        if(n==2) Click(sync);
                    }
                    slider.Value=58;
                    Verify(new[]{data.Children.First(),quiet}.All(x=>x.Channels.All(y=>Math.Abs(y.Level-.58)<.001)),"sync");
                    Click((Button)actions.Children[1]);
                    Verify(new[]{data.Children.First(),quiet}.All(x=>x.Channels.All(y=>y.Level==1)),"reset");
                    Click(arrow);
                    Verify(panel.Children.Count==2,"collapse");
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
                Verify((button.Visibility==Visibility.Visible)==(count>1),"master disclosure");
                if(count>1){
                    Click(button);window.UpdateLayout();
                    Verify(endpoint.ActualHeight>100,"master expansion");
                    Click(button);
                }
                System.Threading.Thread.Sleep(80);
                manager.UpdatePeakValues();
                var appStrip=strips.OrderByDescending(x=>(x.Source as AppItemViewModel)?.DisplayName=="VRChat").ThenByDescending(x=>(x.Source as AppItemViewModel)?.PeakValue1??0).FirstOrDefault(x=>x.Source is AppItemViewModel && x.Children[1].IsVisible);
                if(appStrip!=null){
                    Click((Button)appStrip.Children[1]);window.UpdateLayout();
                    Verify(appStrip.ActualHeight>100,"app expansion");
                    System.Threading.Thread.Sleep(80);
                    manager.UpdatePeakValues();
                    dev.UpdatePeakValueForeground();
                    var bars=Descend(appStrip).OfType<VolumeSlider>().Where(b=>b.IsChannelMeter);
                    File.AppendAllText(log,"Master "+((AppItemViewModel)appStrip.Source).PeakValue1+" "+((AppItemViewModel)appStrip.Source).PeakValue2+" Live peaks "+string.Join(", ",bars.Select(b=>b.PeakValue1.ToString("F4")))+"\n");
                    Click((Button)appStrip.Children[1]);
                }
                File.AppendAllText(log,dev.DisplayName+" channels="+count+" strips="+strips.Length+" app expanded="+(appStrip!=null)+"\n");
            }
            Shutdown();
        }catch(Exception ex){File.AppendAllText(log,ex.ToString());Environment.Exit(1);}
    }
}
}
