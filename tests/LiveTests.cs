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
            var ui=new Studio(folder);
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
            track.Position=5300;ui.Follow(track);
            Check(hud.Stage.Scene==3 && mock.Calls==1,"Live scene follows seeks without lookup");
            Find<Button>(ui,b=>b.Content as string=="Classic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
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

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if(args.Contains("--integration")){Integration().GetAwaiter().GetResult();return 0;}
                Check(MediaClock.IsDesktopPlayer("Spotify.exe") && MediaClock.IsDesktopPlayer("SpotifyAB.SpotifyMusic_test!Spotify") && !MediaClock.IsDesktopPlayer("browser.exe"),"desktop filter");
                var now=DateTimeOffset.UtcNow;
                Check(MediaTrack.Estimate(3000,90000,true,now.AddSeconds(-4),now)==7000,"elapsed");
                Check(MediaTrack.Estimate(3000,90000,false,now.AddSeconds(-4),now)==3000,"pause");
                Check(MediaTrack.Estimate(89000,90000,true,now.AddSeconds(-4),now)==90000,"clamp");
                TestLookup().GetAwaiter().GetResult();
                RunUI();
                Console.WriteLine("Passed {0} live checks",passed);return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
