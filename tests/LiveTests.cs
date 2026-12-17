using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lyricify
{
    internal static class LiveTests
    {
        static int passed;
        static void Check(bool ok,string name)
        {
            if(!ok)throw new Exception("Failed: "+name);
            passed++;
        }

        sealed class MockClock : MediaClock
        {
            public MediaTrack Track;
            internal override Task<MediaTrack> Read(){return Task.FromResult(Track);}
        }
        sealed class MockMeter : IBeatSource
        {
            internal bool Active;
            internal int Resets;
            public void Enable(bool running,bool reset){Active=running;if(reset)Resets++;}
            public string Status {get{return "Meter ready";}}
            public Rhythm Read(){return Active?Rhythm.Grid(0,0,500,.87,1):new Rhythm();}
            public void Dispose(){Active=false;}
        }
        sealed class MockLookup : HttpMessageHandler
        {
            internal int Calls;
            internal bool RateLimit;
            internal TaskCompletionSource<HttpResponseMessage> Pending;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel)
            {
                Calls++;
                Check(request.RequestUri.Host=="lrclib.net" && request.RequestUri.AbsolutePath=="/api/search","only LRCLIB");
                Check(!request.RequestUri.Query.Contains("album") && !request.RequestUri.Query.Contains("duration") && request.Headers.Authorization==null,"minimal request");
                if(Pending!=null)return Pending.Task;
                if(RateLimit)return Task.FromResult(new HttpResponseMessage((HttpStatusCode)429));
                var response=new HttpResponseMessage(HttpStatusCode.OK);
                response.Content=new StringContent(@"[{""trackName"":""Night sky"",""artistName"":""Test Artist"",""duration"":130,""syncedLyrics"":""[00:00.00]First cue\n[00:04.50]Second cue\n[00:09.25]Third cue""}]");
                return Task.FromResult(response);
            }
        }
        static IEnumerable<string> Text(DependencyObject parent)
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            {
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is TextBlock)yield return ((TextBlock)child).Text;
                foreach(var nested in Text(child))yield return nested;
            }
        }
        static T Find<T>(DependencyObject node,Func<T,bool> matches) where T:DependencyObject
        {
            if(node is T && matches((T)node))return (T)node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            {
                var found=Find<T>(VisualTreeHelper.GetChild(node,i),matches);
                if(found!=null)return found;
            }
            return null;
        }
        static void RunUI()
        {
            var app=App.Create();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            var folder=Path.Combine(Path.GetTempPath(),"LyricifyLiveTests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var meter=new MockMeter();
            var ui=new Studio(folder,meter);
            ui.Show();
            var mock=new MockLookup();
            var track=new MediaTrack {Title="Night sky",Artist="Test Artist",Album="Testing",Duration=130000,Position=5100};
            var media=new MockClock {Track=track};
            ui.StartLive(new LiveSession(media,new LrcLookup(mock)));
            ui.Follow(track);
            ui.Toggle();
            ui.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            var hud=app.Windows.OfType<Overlay>().Single();
            Check(Text(ui).Contains("Live lyrics  ·  LRCLIB") && Text(hud).Contains("Second cue"),"automatic lyrics");
            Check(mock.Calls==1,"one lookup");
            var bounds=new Rect(0,0,ui.ActualWidth,ui.ActualHeight);
            var bmp=new RenderTargetBitmap((int)bounds.Width,(int)bounds.Height,96,96,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using(var ctx=drawing.RenderOpen())ctx.DrawRectangle(new VisualBrush(ui){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds},null,bounds);
            bmp.Render(drawing);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create("bin/live-preview.png"))png.Save(file);
            track.Position=11500;ui.Follow(track);
            Check(!Text(hud).Contains("First cue") && Text(hud).Contains("Third cue") && mock.Calls==1,"seek without another lookup");
            track.Position=10;ui.Follow(track);
            Check(!Text(hud).Contains("Third cue"),"backward seek");
            foreach(string name in new[]{"Effects","Karaoke","Rise","Gradient"})
                Find<Button>(ui,b=>name.Equals(b.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            hud.UpdateLayout();
            var panel=Find<WordPanel>(hud,p=>p.IsVisible);
            Check(panel!=null && panel.Current==0,"Live inferred first word");
            track.Position=3850;ui.Follow(track);
            Check(panel.Current==1 && mock.Calls==1,"Live inferred next word");
            Find<Button>(ui,b=>b.Content as string=="Kinetic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Find<Button>(ui,b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Director").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(hud.Stage.IsVisible && hud.Stage.ActiveWord==1,"Live kinetic lyrics");
            Exception failure=null;
            ui.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=app.Windows.OfType<Window>().Single(w=>w.Title=="Director beat sync");
                try
                {
                    Check(Text(dialog).Any(t=>t.Contains("Windows volume meter")),"Auto selected by default");
                    Find<Button>(dialog,b=>b.Content as string=="Manual").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    dialog.UpdateLayout();
                    var slider=Find<Slider>(dialog,x=>x.Maximum==200);
                    Check(slider.IsVisible,"Manual tempo control");
                    slider.Value=140;
                    dialog.UpdateLayout();
                    Check(Text(dialog).Contains("140 BPM"),"Manual BPM updates");
                    var frame=new RenderTargetBitmap((int)dialog.ActualWidth,(int)dialog.ActualHeight,96,96,PixelFormats.Pbgra32);
                    var art=new DrawingVisual();
                    using(var dc=art.RenderOpen())dc.DrawRectangle(new VisualBrush(dialog),null,new Rect(0,0,dialog.ActualWidth,dialog.ActualHeight));
                    frame.Render(art);
                    var capture=new PngBitmapEncoder();capture.Frames.Add(BitmapFrame.Create(frame));
                    using(var file=File.Create("bin/beat-sync.png"))capture.Save(file);
                    Find<Button>(dialog,b=>b.Content as string=="Auto").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                catch(Exception e){failure=e;}
                finally {dialog.Close();}
            }));
            Find<Button>(ui,b=>b.Content as string=="Beat sync  ›").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(failure!=null)throw failure;
            Check(!meter.Active,"No metering during pause");
            track.Playing=true;ui.Follow(track);
            Check(meter.Active && hud.Stage.CameraZoom>1,"Director connects live meter to camera");
            ui.Toggle();Check(!meter.Active,"Hidden overlay stops metering");
            ui.Toggle();Check(meter.Active,"Visible overlay resumes metering");
            int resets=meter.Resets;
            track.Position=5300;ui.Follow(track);
            Check(meter.Resets>resets,"Seek clears transient history");
            Check(hud.Stage.Scene==3 && mock.Calls==1,"Live scene follows seeks without lookup");
            Find<Button>(ui,b=>b.Content as string=="Classic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!meter.Active,"Classic restores meter idle state");
            track.Playing=false;ui.Follow(track);
            Find<Button>(ui,b=>b.Content as string=="Effects").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach(string name in new[]{"Line","Off","Solid"})
                Find<Button>(ui,b=>name.Equals(b.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            media.Track=null;ui.Follow(null);
            Check(!Text(hud).Contains("First cue"),"clear on session loss");
            ui.Follow(track);
            Check(mock.Calls==1,"memory cache");
            string local=Path.Combine(folder,track.Id+".lrc");
            File.WriteAllText(local,"[00:00]Local override");
            ui.Follow(null);ui.Follow(track);
            Check(Text(hud).Contains("Local override") && mock.Calls==1,"local priority");
            mock.Pending=new TaskCompletionSource<HttpResponseMessage>();
            ui.Follow(new MediaTrack{Title="Other",Artist="Example",Duration=141000});
            ui.Follow(track);
            mock.Pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("[]")});
            ui.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(Text(hud).Contains("Local override"),"ignore stale result");
            ui.Close();
            File.Delete(local);File.Delete(Path.Combine(folder,"settings.json"));Directory.Delete(folder);
        }

        static void TestBeats()
        {
            // Synthetic level readings only. These tests never access the sound device.
            foreach(int spacing in new[]{375,500,625,750})
            {
                var detector=new BeatTracker();
                for(int time=0;time<=spacing*12;time+=15)
                    detector.Sample(time,time%spacing<45?.82:.13);
                var state=detector.Read(spacing*12+32);
                Console.WriteLine("Spacing {0} ms · detected {1:F1} · hit {2:F2} · confidence {3:F2}",spacing,state.Period,state.Hit,state.Confidence);
                Check(Math.Abs(state.Period-spacing)<=15,"Estimated spacing "+spacing+" got "+state.Period);
                Check(state.Confidence>.50 && state.Hit>.60,"Onset and confidence");
                Check(Math.Abs(state.Nearest(spacing-32))<25,"Beat phase");
                detector.Sample(spacing*12+500,0);
                Check(detector.Read(spacing*12+530).Level==0 && detector.Read(spacing*12+530).Period==0,"Silence releases motion");
            }
            var steady=new BeatTracker();
            for(int i=0;i<2000;i+=20)steady.Sample(i,.025);
            var quiet=steady.Read(2000);
            Check(quiet.Hit==0 && quiet.Period==0,"No phantom tempo");
            for(int i=2000;i<3000;i+=20)steady.Sample(i,.93);
            Check(steady.Read(3000).Level>quiet.Level+.25,"Higher levels drive more motion");
            Check(steady.Read(3800).Hit==0 && steady.Read(3800).Level==0,"Stale source");
        }

        static async Task TestLookup()
        {
            var track=new MediaTrack{Title="Night sky",Artist="Test Artist",Duration=130000};
            var entry=new LrcLookup.Entry{trackName="Night sky",artistName="Other",duration=130,syncedLyrics="[00:00]First"};
            Check(LrcLookup.Best(track,new[]{entry})==null,"wrong artist");
            entry.artistName=track.Artist;entry.duration=141;
            Check(LrcLookup.Best(track,new[]{entry})==null,"wrong duration");
            entry.duration=130;entry.trackName="Night sky (Live)";
            Check(LrcLookup.Best(track,new[]{entry})==null,"live version");
            entry.trackName=track.Title;entry.syncedLyrics="No timing";
            Check(LrcLookup.Best(track,new[]{entry})==null,"unsynced lyrics");
            var jp=new MediaTrack {Title="街の光Ａ",Artist="テスト",Duration=130000};
            var jaEntry=new LrcLookup.Entry {trackName="街の光A",artistName="ﾃｽﾄ",duration=130,syncedLyrics="[00:00]街の光"};
            Check(LrcLookup.Best(jp,new[]{jaEntry}).Lines[0].Script==Script.Japanese,"Half-width kana and full-width Latin metadata");
            var mock=new MockLookup {RateLimit=true};
            using(var api=new LrcLookup(mock))
            {
                for(int i=0;i<2;i++)
                {
                    try { await api.Find(track,CancellationToken.None);throw new Exception("Expected limit"); }
                    catch(InvalidOperationException){}
                }
                Check(mock.Calls==1,"rate limit respected");
            }
        }

        static async Task Integration()
        {
            var session=await Task.Run(()=>new MediaClock().Read());
            Console.WriteLine(session==null?"Windows media manager OK. No desktop track.":"Windows desktop clock available.");
            using(var api=new LrcLookup())
            {
                var l=await api.Find(new MediaTrack {Title="Amazing Grace", Artist="Judy Collins",Duration=225000},CancellationToken.None);
                Check(l!=null && l.Lines.Length>2,"live LRCLIB match");
                Console.WriteLine("Fixed test lookup returned {0} cues.",l.Lines.Length);
            }
        }

        static void CheckWindowsMeter()
        {
            using(var reader=new MeterReader())
            {
                reader.Enable(true,true);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                int active=0,locked=0;
                double max=0;
                while(watch.ElapsedMilliseconds<12000)
                {
                    Thread.Sleep(25);
                    var r=reader.Read();
                    if(r.Level>0)active++;
                    if(r.Bpm>0)locked++;
                    max=Math.Max(max,r.Hit);
                }
                Console.WriteLine("Meter status {0}. Active readings {1}, tempo estimates {2}, strongest pulse {3:F2}",reader.Status,active,locked,max);
                reader.Enable(false,false);
                Check(reader.Read().Level==0 && reader.Read().Period==0,"Meter clears after stop");
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if(args.Contains("--integration")){Integration().GetAwaiter().GetResult();return 0;}
                if(args.Contains("--meter")){CheckWindowsMeter();return 0;}
                Check(MediaClock.IsDesktopPlayer("Spotify.exe") && MediaClock.IsDesktopPlayer("SpotifyAB.SpotifyMusic_test!Spotify") && !MediaClock.IsDesktopPlayer("browser.exe"),"desktop filter");
                var now=DateTimeOffset.UtcNow;
                Check(MediaTrack.Estimate(3000,90000,true,now.AddSeconds(-4),now)==7000,"elapsed");
                Check(MediaTrack.Estimate(3000,90000,false,now.AddSeconds(-4),now)==3000,"pause");
                Check(MediaTrack.Estimate(89000,90000,true,now.AddSeconds(-4),now)==90000,"clamp");
                TestLookup().GetAwaiter().GetResult();
                TestBeats();
                RunUI();
                Console.WriteLine("Passed {0} live checks",passed);return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
