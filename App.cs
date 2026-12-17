using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Markup;
using System.Reflection;
using System.Web.Script.Serialization;
using Screen=System.Windows.Forms.Screen;

namespace Lyricify
{
    internal static class App
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var app=Create();
                app.Run(new Studio(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Studio.AppFolder)));
            }
            catch(Exception e){ MessageBox.Show(e.GetBaseException().Message,"Lyricify"); }
        }

        internal static Application Create()
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                app.Resources=(ResourceDictionary)XamlReader.Load(stream);
            return app;
        }
    }

    internal partial class Studio
    {
        readonly string folder,settingsFile;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly Settings s;
        readonly Timeline clock=new Timeline();
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
        readonly DispatcherTimer save=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(400) };
        Overlay overlay;

        Lyrics lyrics;
        partial void LocalLyricsCleared();
        string trackId="", title="", artist="", currentLrc="";
        bool updating, closing, polling, registered, sampling;
        bool rendering;
        long lastDraw=-1;
        IntPtr hwnd;
        DateTime nextSample,nextRead;
        Color? sample;
        Screen Display {get {return Screen.AllScreens.ElementAtOrDefault(s.Display)??Screen.PrimaryScreen;}}
        string TrackFile {get {return Path.Combine(folder,trackId+".lrc");}}

        void Initialize()
        {
            StateChanged+=delegate {Render();};
            IsVisibleChanged+=delegate {if(!closing)Render();};
            SourceInitialized+=delegate {
                hwnd=new WindowInteropHelper(this).Handle;
                int darkMode=1;
                Native.DwmSetWindowAttribute(hwnd,20,ref darkMode,4);
                HwndSource.FromHwnd(hwnd).AddHook(Hotkey);
                registered=Native.RegisterHotKey(hwnd,1,0x4003,0x4C);
                if(!registered) hotkey.Text="Shortcut unavailable";
            };
            Closed+=delegate {
                closing=true;
                SetRendering(false);
                if(meter!=null)meter.Dispose();
                save.Stop();timer.Stop();
                if(registered) Native.UnregisterHotKey(hwnd,1);
                if(session!=null) session.Dispose();
                if(overlay!=null) overlay.Close();
                Save();
            };
            save.Tick+=delegate {save.Stop();Save();};
            timer.Tick+=delegate {
                if(session!=null && !polling && !signingIn && DateTime.UtcNow>=nextRead) Poll();
                if(!sampling && s.Adaptive && overlay!=null && overlay.IsVisible && DateTime.UtcNow>=nextSample)
                    SampleColor();
                if(session==null && clock.Playing && clock.Now>=clock.Duration) clock.Set(0,true);
                Render(true);
            };
            Demo();
            ApplyStyle();
            RestoreSource();
            timer.Start();
        }

        async void SampleColor()
        {
            sampling=true;
            nextSample=DateTime.UtcNow.AddMilliseconds(500);
            try
            {
                var screen=Display;
                var c=await System.Threading.Tasks.Task.Run(()=>Native.Sample(screen));
                if(closing || !s.Adaptive || !overlay.IsVisible || screen.DeviceName!=Display.DeviceName)return;
                if(c.HasValue && sample.HasValue)
                {
                    var a=sample.Value; var b=c.Value;
                    c=Color.FromRgb((byte)((a.R*2+b.R)/3),(byte)((a.G*2+b.G)/3),(byte)((a.B*2+b.B)/3));
                }
                if(sample==c)return;
                sample=c;
                ApplyStyle(false);
            }
            finally { sampling=false; }
        }

        IntPtr Hotkey(IntPtr h,int msg,IntPtr id,IntPtr data,ref bool handled)
        {
            if(msg==0x312 && id.ToInt32()==1){Toggle();handled=true;}
            return IntPtr.Zero;
        }

        void Save()
        {
            try {File.WriteAllText(settingsFile,json.Serialize(s));}
            catch { status.Text="Settings could not be saved."; }
        }
        void Changed()
        {
            save.Stop();save.Start();
            ApplyStyle();
            Render();
        }

        void ApplyStyle(bool reposition=true)
        {
            Brush color=s.Adaptive && sample.HasValue?new SolidColorBrush(sample.Value):ColorOf(Settings.Colors[s.Palette]);
            if(!reposition)
            {
                preview.Recolor(s,color);
                if(overlay!=null)overlay.Recolor(s,color);
                return;
            }
            RefreshEffects();
            RefreshScriptSamples();
            for(int i=0;i<swatches.Length;i++)
            {
                swatches[i].IsEnabled=!s.Adaptive;
                swatches[i].BorderBrush=i==s.Palette && s.Fill==0?ink:Brushes.Transparent;
            }
            preview.StyleText(s,color);
            int pos=placing?s.Position:4;
            preview.HorizontalAlignment=(HorizontalAlignment)(pos%3);
            preview.VerticalAlignment=(VerticalAlignment)(pos/3);
            preview.MaxWidth=850;
            double ratio=Math.Min(1,(placing?330.0:400.0)/(s.Size*(s.Mode==1?8.5:5.2)+45));
            preview.LayoutTransform=ratio<1?new ScaleTransform(ratio,ratio):Transform.Identity;
            preview.Margin=new Thickness(placing?Math.Min(70,s.Inset*.5):0);
            if(overlay!=null)
            {
                overlay.StyleText(s,color);
                if(reposition && overlay.IsVisible) overlay.Place(s,Display);
            }
        }

        void UpdateButton()
        {
            bool on=overlay!=null && overlay.IsVisible;
            show.Content=Row(Glyph(on?"\uED1A":"\uE7F4",16,dark),Label(on?"   Hide overlay":"   Show overlay",13,dark,true));
        }

        internal void Toggle()
        {
            if(overlay==null)
            {
                overlay=new Overlay();
                // Show() may synchronously trigger a rendering pass during HWND creation.
                overlay.StyleText(s,ColorOf(Settings.Colors[s.Palette]));
            }
            if(overlay.IsVisible){overlay.Hide();sample=null;}
            else overlay.Show();
            ApplyStyle(); Render(); UpdateButton();
        }

        static string Time(long ms) { return (ms/60000)+":"+((ms/1000)%60).ToString("00"); }

        void SetRendering(bool enabled)
        {
            if(rendering==enabled)return;
            rendering=enabled;
            if(enabled)CompositionTarget.Rendering+=DrawFrame;
            else CompositionTarget.Rendering-=DrawFrame;
        }

        void DrawFrame(object sender,EventArgs args)
        {
            long now=clock.Now;
            if(!closing && now!=lastDraw)DrawLyrics(now);
        }

        void DrawLyrics(long now)
        {
            lastDraw=now;
            string label=session!=null?RemoteLabel:"LOCAL PREVIEW";
            if(WindowState!=WindowState.Minimized)
                preview.Update(s,lyrics,now,clock.Duration,title,artist,label);
            if(overlay!=null && overlay.IsVisible)
                overlay.Draw(s,lyrics,now,clock.Duration,title,artist,label,BeatAt(now));
        }
        static readonly string RemoteLabel=SourceName.ToUpperInvariant();

        void Render(bool timerTick=false)
        {
            updating=true;
            bool visible=(IsVisible && WindowState!=WindowState.Minimized) || (overlay!=null && overlay.IsVisible);
            UpdateBeatSource();
            SetRendering(!closing && visible && clock.Playing && clock.Now<clock.Duration
                && lyrics!=null && s.Mode!=2 && (s.Motion!=0 || s.Delivery!=0 ||
                    (s.Kinetic!=0 && overlay!=null && overlay.IsVisible)));
            bool remote=session!=null;
            song.Text=title; by.Text=artist;
            elapsed.Text=Time(clock.Now);end.Text=Time(clock.Duration);
            seek.Maximum=Math.Max(1,clock.Duration);
            seek.Value=clock.Now;
            seek.IsEnabled=!remote;
            play.Visibility=prev.Visibility=next.Visibility=remote?Visibility.Collapsed:Visibility.Visible;
            open.Visibility=remote?Visibility.Visible:Visibility.Collapsed;
            open.IsEnabled=trackId!="";
            if(!remote)
            {
                var glyph=clock.Playing?"\uE769":"\uE768";
                if((play.Tag as string)!=glyph){play.Content=Glyph(glyph,18,dark);play.Tag=glyph;play.ToolTip=clock.Playing?"Pause preview":"Play preview";}
            }
            if(!timerTick || !rendering)DrawLyrics(clock.Now);
            TimingHint();
            updating=false;
        }

        void Step(int direction)
        {
            if(session!=null||lyrics==null)return;
            int i=lyrics.At(clock.Now+s.Offset)+direction;
            i=(i+lyrics.Lines.Length)%lyrics.Lines.Length;
            clock.Set(lyrics.Lines[i].Time-s.Offset,clock.Playing);Render();
        }

        void Demo()
        {
            trackId="";title="Violet Horizon";artist="Lyricify  ·  Silent demo";
            clock.Duration=45000;clock.Set(5300,true);
            lyrics=new Lyrics(Lyrics.Demo);
            source.Text="Demo lyrics";hint.Text="Drop a timed .lrc file here to preview it";
            export.Visibility=reset.Visibility=Visibility.Collapsed;timeLyrics.IsEnabled=import.IsEnabled=true;
            currentLrc="";
            status.Text=Intro;
            Render();
        }

        void ChooseFile()
        {
            var picker=new Microsoft.Win32.OpenFileDialog { Filter="Timed lyrics (*.lrc)|*.lrc" };
            var before=trackId;
            if(picker.ShowDialog(this)!=true)return;
            if(before!=trackId){status.Text="Track changed. Select the file again for this track.";return;}
            LoadFile(picker.FileName);
        }

        Lyrics Parse(string path,out string content)
        {
            if(!string.Equals(Path.GetExtension(path),".lrc",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>1024*1024)
                throw new FormatException("Choose an LRC file up to 1 MB.");
            content=EastAsian.ReadFile(path,s.ScriptOverride);
            return new Lyrics(content);
        }

        internal void LoadFile(string path)
        {
            if(session!=null && trackId==""){status.Text="Start a Spotify track before attaching lyrics.";return;}
            try
            {
                string text;
                var parsed=Parse(path,out text);
                UseLyrics(text,parsed,Path.GetFileName(path));
            }
            catch(Exception e){status.Text=e.Message;}
        }

        void ExportFile()
        {
            string copy=currentLrc;
            var picker=new Microsoft.Win32.SaveFileDialog { Filter="Timed lyrics (*.lrc)|*.lrc",DefaultExt=".lrc" };
            if(picker.ShowDialog(this)!=true)return;
            try {File.WriteAllText(picker.FileName,copy);status.Text="Saved a copy of your lyrics.";}
            catch(Exception e){status.Text=e.Message;}
        }

        void UseLyrics(string text,Lyrics parsed,string name)
        {
            if(session!=null)
            {
                File.WriteAllText(TrackFile,text);
                source.Text="Lyrics linked to this track";
            }
            else
            {
                title=Path.GetFileNameWithoutExtension(name);artist="Local lyrics  ·  Silent preview";
                clock.Duration=Math.Max(6000,parsed.Lines.Last().Time+6000);clock.Set(0,true);
                source.Text=name;
            }
            lyrics=parsed;hint.Text=lyrics.Lines.Length+" timed lines  ·  Drop a file to replace";
            currentLrc=text;
            export.Visibility=reset.Visibility=Visibility.Visible;
            status.Text=session==null?"Local preview   ·   Use the timeline to check timing":"Linked locally   ·   "+SourceName;
            Render();
        }

        void ResetLyrics()
        {
            if(session==null){Demo();return;}
            if(trackId=="")return;
            try { File.Delete(TrackFile); MatchLyrics(); LocalLyricsCleared(); Render(); }
            catch {status.Text="Could not remove the saved lyrics.";}
        }

        void MatchLyrics()
        {
            lyrics=null;
            currentLrc="";
            export.Visibility=reset.Visibility=Visibility.Collapsed;
            timeLyrics.IsEnabled=import.IsEnabled=trackId!="";
            source.Text="No lyrics linked";
            hint.Text=trackId==""?"Start a track in Spotify":"Import an LRC file for this track";
            if(trackId!="" && File.Exists(TrackFile))
            {
                try
                {
                    string text;
                    lyrics=Parse(TrackFile,out text);
                    source.Text="Lyrics linked to this track";
                    hint.Text=lyrics.Lines.Length+" timed lines  ·  Saved locally";
                    currentLrc=text;
                    export.Visibility=reset.Visibility=Visibility.Visible;
                }
                catch {hint.Text="Saved file unreadable. Import a new LRC.";}
            }
        }

    }
}
