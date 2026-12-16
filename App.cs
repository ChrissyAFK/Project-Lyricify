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
                app.Run(new Studio(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Lyricify")));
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
        readonly string folder,settingsFile,tokenFile;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly Settings s;
        readonly Timeline clock=new Timeline();
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
        readonly DispatcherTimer save=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(400) };
        Overlay overlay;
        Spotify session;
        Lyrics lyrics;
        string trackId="", title="", artist="", currentLrc="";
        bool updating, closing, polling, signingIn, registered, sampling;
        IntPtr hwnd;
        DateTime nextSample,nextRead;
        Color? sample;
        Screen Display {get {return Screen.AllScreens.ElementAtOrDefault(s.Display)??Screen.PrimaryScreen;}}
        string TrackFile {get {return Path.Combine(folder,trackId+".lrc");}}

        void Initialize()
        {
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
                Render();
            };
            Demo();
            ApplyStyle();
            if(s.ClientId!="" && File.Exists(tokenFile))
            {
                try
                {
                    session=new Spotify(s.ClientId,tokenFile);
                    session.Restore(); Connected();
                }
                catch { Disconnect("Saved sign-in unavailable. Connect Spotify again."); }
            }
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
            for(int i=0;i<swatches.Length;i++)
            {
                swatches[i].IsEnabled=!s.Adaptive;
                swatches[i].BorderBrush=i==s.Palette?ink:Brushes.Transparent;
            }
            preview.StyleText(s,color);
            int pos=placing?s.Position:4;
            preview.HorizontalAlignment=(HorizontalAlignment)(pos%3);
            preview.VerticalAlignment=(VerticalAlignment)(pos/3);
            preview.MaxWidth=850;
            preview.Margin=new Thickness(placing?Math.Min(70,s.Inset*.5):0);
            if(overlay!=null)
            {
                overlay.Text.StyleText(s,color);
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
            if(overlay==null) overlay=new Overlay();
            if(overlay.IsVisible){overlay.Hide();sample=null;}
            else overlay.Show();
            ApplyStyle(); Render(); UpdateButton();
        }

        static string Time(long ms) { return (ms/60000)+":"+((ms/1000)%60).ToString("00"); }

        void Render()
        {
            updating=true;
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
            preview.Update(s,lyrics,clock,title,artist,remote);
            if(overlay!=null && overlay.IsVisible) overlay.Text.Update(s,lyrics,clock,title,artist,remote);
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
            status.Text="Preview mode   ·   Connect Spotify to follow a track";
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

        static Lyrics Parse(string path,out string content)
        {
            if(!string.Equals(Path.GetExtension(path),".lrc",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>1024*1024)
                throw new FormatException("Choose an LRC file up to 1 MB.");
            content=File.ReadAllText(path);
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
            status.Text=session==null?"Local preview   ·   Use the timeline to check timing":"Linked locally   ·   Spotify";
            Render();
        }

        void ResetLyrics()
        {
            if(session==null){Demo();return;}
            if(trackId=="")return;
            try { File.Delete(TrackFile); MatchLyrics(); Render(); }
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

        void OpenTrack()
        {
            if(trackId!="") Launch("https://open.spotify.com/track/"+trackId);
        }
        void Launch(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
            catch {status.Text="Could not open the default browser.";}
        }

        async void ManageSpotify()
        {
            if(session!=null)
            {
                Disconnect("Spotify disconnected   ·   Silent preview");return;
            }
            var dialog=new Window { Title="Connect Spotify",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Width=478,Background=panel,Foreground=ink };
            var body=new StackPanel { Margin=new Thickness(24) };
            body.Children.Add(Label("Connect Spotify",22,null,true));
            var detail=Label("Create a Web API app in your Spotify dashboard and register this exact redirect URI. Use the client ID only. Lyricify reads what’s playing and keeps lyrics on this PC.",14,soft);
            detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new Thickness(0,12,0,14);body.Children.Add(detail);
            var uri=new TextBox {Text=Spotify.Redirect,IsReadOnly=true,Foreground=ink,Background=dark,Padding=new Thickness(9),BorderThickness=new Thickness(0)};
            body.Children.Add(uri);
            body.Children.Add(Pair(Label("Client ID",14,null,true),Label("Premium required",12,soft),42));
            var id=new TextBox {Text=s.ClientId,Foreground=ink,Background=dark,CaretBrush=ink,FontSize=15,Padding=new Thickness(9),BorderThickness=new Thickness(0)};
            body.Children.Add(id);
            var error=Label("",12,accent);
            body.Children.Add(error);
            var ok=Btn("Sign in ↗",()=>{
                if(!Regex.IsMatch(id.Text.Trim(),@"\A[a-fA-F0-9]{32}\z")){error.Text="Enter the 32-character Spotify client ID.";return;}
                dialog.DialogResult=true;
            },accent);
            ok.Foreground=dark;
            body.Children.Add(Pair(Btn("Developer dashboard ↗",()=>Launch("https://developer.spotify.com/dashboard")),ok,66));
            dialog.Content=body;
            if(dialog.ShowDialog()!=true)return;
            signingIn=true;
            var pending=new Spotify(id.Text.Trim(),tokenFile);
            session=pending;
            connect.Content="Cancel sign-in";
            status.Text="Finish signing in through your browser.";
            trackId="";MatchLyrics();title="Connecting…";artist="Spotify";clock.Duration=0;clock.Set(0,false);Render();
            try
            {
                await pending.Connect();
                if(session!=pending||closing)return;
                s.ClientId=id.Text.Trim();Save();Connected();
            }
            catch(Exception e)
            {
                if(session==pending && !closing) Disconnect(e is InvalidOperationException?e.Message:"Sign-in failed. Check the client ID, redirect URI and browser.");
            }
        }

        void Connected()
        {
            signingIn=false;connect.Content="Disconnect Spotify";
            status.Text="Reading Spotify playback…";
            trackId="";title="Connecting…";artist="Spotify";
            clock.Duration=0;clock.Set(0,false);MatchLyrics();Render();nextRead=DateTime.MinValue;
        }

        void Disconnect(string message)
        {
            if(session!=null)session.Dispose();
            session=null;signingIn=false;polling=false;
            connect.Content="Connect Spotify";
            Demo();status.Text=message;
            try {File.Delete(tokenFile);} catch {status.Text="Remove spotify.dat in LocalAppData to clear sign-in.";}
        }

        async void Poll()
        {
            var current=session;
            polling=true;
            try
            {
                var p=await current.Read();
                if(closing||session!=current)return;
                string newId=p==null?"":p.item.id;
                if(newId!=trackId){trackId=newId;MatchLyrics();}
                title=p==null?"Waiting for a track":p.item.name;
                artist=p==null?"Spotify":p.item.By;
                clock.Duration=p==null?0:p.item.duration_ms;
                clock.Set(p==null?0:p.progress_ms.Value,p!=null&&p.is_playing);
                status.Text=p==null?"Spotify   ·   Start a track on an active device":p.is_playing?"Spotify   ·   Now playing":"Spotify   ·   Paused";
                Render();
            }
            catch(UnauthorizedAccessException e){if(!closing && session==current)Disconnect(e.Message);}
            catch(Exception e)
            {
                if(!closing && session==current)
                {
                    clock.Set(clock.Now,false);
                    status.Text=e is InvalidOperationException?e.Message:"Spotify unavailable. Retrying automatically.";
                }
            }
            finally
            {
                if(session==current){nextRead=DateTime.UtcNow.AddSeconds(current.RetrySeconds);polling=false;}
            }
        }
    }
}
