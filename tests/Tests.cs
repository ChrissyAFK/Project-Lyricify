using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lyricify
{
    internal static class Tests
    {
        static int count;
        static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            {
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is T)yield return (T)child;
                foreach(var nested in Find<T>(child))yield return nested;
            }
        }
        static void Click(Window w,string name)
        {
            var button=Find<Button>(w).First(b=>b.Content as string==name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Check(bool result,string reason)
        {
            if(!result)throw new Exception(reason);
            count++;
        }

        class Mock : HttpMessageHandler
        {
            public int calls;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token)
            {
                var res=new HttpResponseMessage(HttpStatusCode.OK);
                if(req.RequestUri.Host=="accounts.spotify.com")
                {
                    res.Content=new StringContent(@"{""access_token"":""example"",""expires_in"":3600,""refresh_token"":""test""}");
                }
                else
                {
                    Check(req.RequestUri.AbsolutePath=="/v1/me/player/currently-playing" && req.Headers.Authorization.Parameter=="example","Read current track only");
                    calls++;
                    if(calls==1)res.StatusCode=HttpStatusCode.Unauthorized;
                    if(calls==2)res.Content=new StringContent(@"{""is_playing"":true,""progress_ms"":7020,""item"":{""id"":""1234567890123456789012"",""name"":""Test"",""artists"":[{""name"":""A""},{""name"":""B""}],""duration_ms"":88000}}");
                    if(calls==3)res.StatusCode=HttpStatusCode.NoContent;
                    if(calls==4)
                    {
                        res.StatusCode=(HttpStatusCode)429;
                        res.Headers.RetryAfter=new RetryConditionHeaderValue(TimeSpan.FromSeconds(41));
                    }
                }
                return Task.FromResult(res);
            }
        }

        static async Task Network(string folder)
        {
            var mock=new Mock();
            string file=Path.Combine(folder,"fake.dat");
            using(var api=new Spotify("test",file,mock))
            {
                var item=await api.Read();
                Check(mock.calls==2 && item.item.By=="A, B" && item.progress_ms==7020,"Refresh and metadata");
                Check(await api.Read()==null,"Inactive device");
                try {await api.Read();throw new Exception("Rate limit ignored");}
                catch(InvalidOperationException){Check(api.RetrySeconds>=41,"Retry-After");}
            }
            using(var api=new Spotify("test",file,mock))api.Restore();
            File.Delete(file);
        }

        static void Capture(FrameworkElement ui,string name)
        {
            ui.UpdateLayout();
            var image=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen())
            {
                var bounds=new Rect(0,0,ui.ActualWidth,ui.ActualHeight);
                if(name=="preview") dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(17,17,24)),null,bounds);
                var brush=new VisualBrush(ui) { ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds };
                dc.DrawRectangle(brush,null,bounds);
            }
            image.Render(drawing);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create("bin/"+name+".png"))png.Save(f);
        }

        static void TestWords()
        {
            var lyrics=new Lyrics("[offset:100]\n[00:01][00:12]<00:01.20>We <00:02.00>go <00:03.5>now<00:05.000>\n[00:06]A B C");
            long start;
            Check(lyrics.Line(0)=="We go now" && lyrics.Lines[0].Timed,"Clean enhanced LRC text");
            Check(lyrics.Lines[0].Words[1].Space && lyrics.Lines[0].Words[2].Space,"Whitespace before timestamps");
            var split=new Lyrics("[00:01]<00:01>one<00:02> two<00:03>three");
            Check(split.Lines[0].Words[1].Space && !split.Lines[0].Words[2].Space,"Whitespace after timestamps and joined syllables");
            Check(lyrics.Lines[0].WordAt(1099,5900,out start)==-1,"Delayed first word");
            Check(lyrics.Lines[0].WordAt(1900,5900,out start)==1 && start==1900,"Word offset");
            Check(lyrics.Lines[2].WordAt(14400,16000,out start)==2 && start==14400,"Repeated word timestamps");
            Check(lyrics.Lines[1].WordAt(7900,11900,out start)==1,"Estimated boundaries");
            Check(lyrics.Lines[0].WordAt(1200,5900,out start)==0,"Backward word seek");
            Check(!lyrics.Lines[1].Timed && lyrics.Lines[1].Words.Length==3,"Line-only timing");
            var taps=Studio.TimedText(new[]{"one","two","three","missed"},new List<long>{0,530,1625},new HashSet<int>{0,2});
            var saved=new Lyrics(taps);
            Check(saved.Line(0)=="one two" && saved.Line(1)=="three" && saved.Lines[1].Time==1625,"Word tap line breaks");
            Check(saved.Lines[0].WordAt(530,1625,out start)==1 && start==530,"Word tap export");
            var settings=new Settings {Motion=1};
            Check(Lettering.Animate(settings,0).Scale<1 && Lettering.Animate(settings,320).Scale==1,"Pop");
            settings.Motion=2;
            Check(Lettering.Animate(settings,50).Y>0 && Lettering.Animate(settings,320).Y==0,"Rise");
            settings.Motion=3;
            Check(Lettering.Animate(settings,0).Opacity==0 && Lettering.Animate(settings,320).Opacity==1,"Fade");
            settings.Motion=4;
            Check(Lettering.Animate(settings,65).Y<0 && Lettering.Animate(settings,320).Y==0,"Bounce");
        }

        static void TestFluidMotion()
        {
            var settings=new Settings {Delivery=2,Motion=5,Size=32,Emphasis=135};
            var words=new WordPanel();
            var cue=new Lyrics("[00:00]<00:00>Longer <00:00.600>one <00:00.800>three").Lines[0];
            var ink=new Brush[]{Brushes.White};
            Action<long> frame=t=>{
                words.ShowCue(cue,t,1500,settings,ink,false);
                words.Measure(new Size(720,300));words.Arrange(new Rect(words.DesiredSize));
            };
            frame(599);
            var labels=words.Children.Cast<TextBlock>().ToArray();
            Func<int,double> zoom=i=>((ScaleTransform)((TransformGroup)labels[i].RenderTransform).Children[0]).ScaleX;
            Func<int,double> offset=i=>((TranslateTransform)((TransformGroup)labels[i].RenderTransform).Children[1]).X;
            double before=offset(2);
            frame(600);
            Check(Math.Abs(before-offset(2))<.01 && Math.Abs(zoom(0)-1.35)<.001,"Continuous handoff at word boundary");
            frame(665);
            Check(zoom(0)>1 && zoom(1)>1 && zoom(0)<1.35 && zoom(1)<1.35,"Simultaneous easing");
            double halfway=offset(2);
            Check(labels[0].Opacity<1 && labels[1].Opacity>.43 && labels[1].Opacity<1,"Crossfade");
            frame(799);
            Check(Math.Abs(zoom(1)-1.35)<.001 && zoom(0)==1,"Fast words settle in time");
            frame(665);
            Check(Math.Abs(offset(2)-halfway)<.0001,"Backward seek restores exact pose");
            frame(665);
            Check(Math.Abs(offset(2)-halfway)<.0001,"Paused pose remains stable");
            Check(Lettering.Animate(settings,65).X>0 && Lettering.Animate(settings,320).X==0,"Glide");
            settings.Motion=6;
            Check(Lettering.Animate(settings,160).Y<0 && Lettering.Animate(settings,320).Y==0,"Wave");
            settings.Motion=7;
            Check(Math.Abs(Lettering.Animate(settings,500).Y-Lettering.Animate(settings,1500).Y)>1,"Float continues after entrance");
            settings.Motion=0;
            Check(Lettering.Animate(settings,0).Scale==1 && Lettering.Animate(settings,0).Opacity==1,"Motion off");
            for(int motion=1;motion<=7;motion++)
            {
                settings.Motion=motion;
                bool bounded=true;
                for(int t=0;t<=1200;t+=3)
                {
                    var f=Lettering.Animate(settings,t);
                    bounded&=f.Opacity>=0 && f.Opacity<=1 && f.Scale>.5 && f.Scale<1.25 && Math.Abs(f.Y)<32;
                }
                Check(bounded,"Bounded motion "+motion);
            }
            Check(Timeline.Interpolate(1000,500,-200)==1400 && Timeline.Interpolate(1000,1100,-200)==1900,"Small corrections ease into playback");
            var timeline=new Timeline();
            timeline.Set(5000,true);timeline.Follow(2100,true,false);
            Check(timeline.Now>=2100 && timeline.Now<2400,"Large seek takes effect immediately");
            timeline.Follow(3333,false,false);
            Check(!timeline.Playing && timeline.Now==3333,"Pause snaps to the supplied position");
        }

        static void TestDisplayClock(Studio studio)
        {
            Click(studio,"Effects");Click(studio,"Karaoke");Click(studio,"Float");
            studio.Toggle();
            var overlay=Application.Current.Windows.OfType<Overlay>().Single();
            overlay.UpdateLayout();
            var words=Find<WordPanel>(overlay).Single();
            var preview=Find<WordPanel>(studio).Single();
            var samples=new HashSet<double>();
            var loop=new DispatcherFrame();
            var timeout=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(650)};
            timeout.Tick+=delegate {loop.Continue=false;};
            bool aligned=true;
            EventHandler tick=delegate {
                if(words.Children.Count==0 || preview.Children.Count==0)return;
                var first=(TextBlock)words.Children[0];
                samples.Add(((TranslateTransform)((TransformGroup)first.RenderTransform).Children[1]).Y);
                aligned&=words.Current==preview.Current;
            };
            CompositionTarget.Rendering+=tick;
            try {timeout.Start();Dispatcher.PushFrame(loop);}
            finally {timeout.Stop();CompositionTarget.Rendering-=tick;}
            Console.WriteLine("Distinct positions in 650 ms: "+samples.Count);
            Check(samples.Count>=3 && aligned,"Rendering clock advances both visible captions in sync");
            studio.Toggle();
            Click(studio,"Line");Click(studio,"Off");Click(studio,"Lyrics");
        }

        static byte[] DirectorFrame(KineticStage stage,Lyrics lyrics,int time)
        {
            stage.Seek(lyrics,time,16000);
            stage.Measure(new Size(400,140));
            stage.Arrange(new Rect(0,0,400,140));stage.UpdateLayout();
            var target=new RenderTargetBitmap(400,140,96,96,PixelFormats.Pbgra32);
            target.Render(stage);
            byte[] pixels=new byte[400*140*4];
            target.CopyPixels(pixels,400*4,0);
            return pixels;
        }

        static void TestBeatCamera()
        {
            var taps=new Taps();
            taps.Add(20);taps.Add(520);taps.Add(1020);
            Check(taps.Add(1520)==120 && taps.Anchor==1520,"Manual tempo and phase");
            Check(taps.Add(1550)==0 && taps.Anchor==1520,"Tap debouncing");
            var source=new Lyrics("[00:00]First line\n[00:02]Next line\n[00:05]End");
            var stage=new KineticStage();
            var s=new Settings{Kinetic=1,Camera=1};
            stage.Configure(s,Brushes.White);
            var beat=Rhythm.Grid(1520,taps.Anchor,500,.90,1);
            stage.Seek(source,1520,6000,beat);
            Check(stage.CameraZoom>1.04 && beat.Hit==1,"Beat camera accent");
            double high=stage.CameraZoom;
            stage.Seek(source,1520,6000,Rhythm.Grid(1520,taps.Anchor,500,.12,1));
            Check(stage.CameraZoom<high,"Intensity changes camera scale");
            stage.Seek(source,1800,6000,Rhythm.Grid(1800,taps.Anchor,500,.90,1));
            Check(Math.Abs(stage.BeatOffset-20)<.01,"Transition targets nearby beat");
            stage.Seek(source,2000,6000,Rhythm.Grid(2000,2120,500,.9,1));
            Check(stage.Scene==3 && stage.Travel<.5 && Math.Abs(stage.BeatOffset-20)<.01,"Lyric time unchanged and transition lock stable");
            stage.Seek(source,2020,6000,Rhythm.Grid(2020,taps.Anchor,500,.9,1));
            Check(Math.Abs(stage.Travel-.5)<.001,"Midpoint on beat");
            stage.Configure(s,Brushes.White);
            stage.Seek(source,2000,6000,Rhythm.Grid(2000,2200,500,.9,1));
            Check(Math.Abs(stage.BeatOffset)<=110,"Bound transition offset");
            s.Kinetic=2;stage.Configure(s,Brushes.White);
            stage.Seek(source,1520,6000,beat);
            Check(stage.CameraZoom==1,"No beat motion outside Director");
        }

        static void TestCamera()
        {
            var stage=new KineticStage {Width=400,Height=140};
            var s=new Settings {Kinetic=1,Fill=2,Shadow=false};
            var lyrics=new Lyrics("[00:00]Into the afterglow\n[00:02]Catch the last light\n[00:04]Under the stars\n"+
                "[00:06]霓虹照亮夜空\n[00:08]明日へ行こう\n[00:10]We fly home\n[00:12]Begin again\n[00:14]");
            for(int path=0;path<=3;path++)
            {
                s.Camera=path;stage.Configure(s,Brushes.White);
                for(int n=1;n<=6;n++)
                {
                    int time=n*2000;
                    var before=DirectorFrame(stage,lyrics,time-1);
                    var center=DirectorFrame(stage,lyrics,time);
                    var after=DirectorFrame(stage,lyrics,time+1);
                    Check(stage.Move==(path==0?(n-1)%3+1:path),"Expected camera move");
                    long diff=0,ink=0;
                    for(int j=3;j<before.Length;j+=4)
                    {
                        ink+=center[j];
                        diff+=Math.Abs(after[j]-before[j]);
                    }
                    Check(ink>255*200,"Nonempty transition at "+time+" path "+path);
                    Check(diff<ink*.5,"Continuous boundary at "+time+" path "+path+" delta "+diff/(double)ink);
                    stage.Seek(lyrics,125,16000);
                    var seek=DirectorFrame(stage,lyrics,time);
                    Check(center.SequenceEqual(seek) && stage.Travel==.5,"Exact midpoint after backward seek");
                    Check(seek.SequenceEqual(DirectorFrame(stage,lyrics,time)),"Stable paused camera frame");
                }
            }
            stage.Seek(lyrics,13950,16000);
            Check(stage.Move==0,"No transition into an instrumental gap");
            stage.Seek(lyrics,14000,16000);
            Check(stage.ShapeCount==0 && stage.Move==0,"Clear both shots during the gap");
            var quick=new Lyrics("[00:00]One\n[00:00.180]Two\n[00:00.340]Three\n[00:00.520]");
            stage.Seek(quick,260,520);
            Check(stage.Scene==3 && stage.Move==0,"Rapid cue has a readable hold");
            stage.Seek(quick,340,520);
            Check(stage.Move==3 && stage.Travel==.5,"Short transition at rapid cue");
            var pages=new Lyrics("[00:00]A B C D E F G H I J\n[00:10]");
            stage.Seek(pages,5000,10000);
            Check(stage.FirstWord==5 && stage.Travel==.5,"Camera across an internal page boundary");
            var late=new Lyrics("[00:00]Before\n[00:02]<00:02.50>After");
            stage.Seek(late,1999,5000);
            Check(stage.Move==0,"Respect a delayed first word");
            for(int style=5;style<=7;style++)
            {
                s.Kinetic=style;stage.Configure(s,Brushes.White);
                var pixels=DirectorFrame(stage,lyrics,2000);
                Check(stage.Scene==style && stage.Move==0 && pixels.Any(x=>x>0),"Fixed scene "+style);
            }
        }

        static void TestKinetic(Studio studio,string folder)
        {
            string file=Path.Combine(folder,"Midnight.lrc");
            File.WriteAllText(file,"[00:00]<00:00>Keep <00:00.75>the <00:01.25>light\n[00:03]霓虹照亮夜空\n[00:06]星明かりの街\n[00:09]\n[00:10]A B C D E F G H I J K L M N O\n[00:16]");
            studio.LoadFile(file);
            Find<Button>(studio).First(b=>b.ToolTip as string=="Pause preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var seek=Find<Slider>(studio).First(x=>x.Width==458);
            seek.Value=1910;Click(studio,"Kinetic");
            Action<string> choose=name=>Find<Button>(studio).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            choose("Director");studio.Toggle();
            var hud=Application.Current.Windows.OfType<Overlay>().Single();
            var stage=hud.Stage;
            Capture(studio,"kinetic-controls");Capture(hud,"kinetic-impact");
            Check(stage.IsVisible && !hud.Text.IsVisible && !Find<KineticStage>(studio).Any(),"Overlay-only renderer");
            Check(stage.Scene==2 && stage.ActiveWord==2,"Timed impact word");
            int count=stage.ShapeCount;
            seek.Value=2130;
            Check(stage.ShapeCount==count,"Cached geometry");
            seek.Value=4630;Capture(hud,"kinetic-cutout");
            Check(stage.Scene==3 && stage.ActiveWord==3,"Cutout unspaced Han");
            seek.Value=7350;Capture(hud,"kinetic-cascade");
            Check(stage.Scene==4 && stage.ActiveWord>=1,"Cascade Japanese");
            seek.Value=9400;
            Check(stage.ShapeCount==0,"Clear lyric gaps");
            seek.Value=15550;
            Check(stage.LastWord==15 && stage.FirstWord>0,"Long line paging");
            Check(stage.Scene==5,"Instrumental gaps do not skip a scene");
            seek.Value=820;
            Check(stage.Scene==2 && stage.ActiveWord==1 && stage.FirstWord==0,"Backward seek");
            Click(studio,"Push");seek.Value=3000;
            Check(stage.Move==1 && stage.Travel==.5,"Push control");
            Click(studio,"Turn");Check(stage.Move==3,"Turn control");
            Click(studio,"Auto");
            choose("Tunnel");Check(stage.Scene==5,"Manual Tunnel");
            choose("Reel");Check(stage.Scene==6,"Manual Reel");
            choose("Axis");Check(stage.Scene==7,"Manual Axis");
            choose("Cutout");Check(stage.Scene==3,"Manual selection");
            choose("Cascade");Check(stage.Scene==4,"Manual cascade");
            Click(studio,"Lyrics");Click(studio,"Player");
            Check(!stage.IsVisible && hud.Text.IsVisible,"Keep player mode");
            Click(studio,"Stack");Click(studio,"Kinetic");Click(studio,"Classic");
            Check(!stage.IsVisible && hud.Text.IsVisible,"Restore original caption");
            Click(studio,"Lyrics");studio.Toggle();File.Delete(file);
        }

        static void TestScripts(Studio studio,string folder)
        {
            Check(EastAsian.Detect("夏の終わり")==Script.Japanese,"Japanese kana");
            Check(EastAsian.Detect("夜风穿过城市")==Script.Simplified,"Simplified detection");
            Check(EastAsian.Detect("燈光閃爍")==Script.Traditional,"Traditional detection");
            var jp=new Lyrics("[00:00]きょう、空へ！\n[00:04]東京");
            Check(jp.Lines[1].Script==Script.Japanese,"Shared kanji use context");
            Check(jp.Lines[0].Words.Select(w=>w.Text).SequenceEqual(new[]{"きょ","う、","空","へ！"}),"Joined kana and punctuation");
            var zh=new Lyrics("[00:00]「今夜」一起走，OK！\n[00:04]繁體中文");
            Check(zh.Lines[0].Words.Select(w=>w.Text).SequenceEqual(new[]{"「今","夜」","一","起","走，","OK！"}),"Chinese and English");
            Check(zh.Lines[0].Words.All(w=>!w.Space),"No invented spaces");
            long mark;
            var timed=new Lyrics("[00:00]<00:00.00>明天<00:01.25>出发");
            Check(timed.Lines[0].Words.Length==2 && timed.Lines[0].WordAt(1250,4200,out mark)==1,"Respect phrase timestamps");
            Check(EastAsian.Split("は\u3099𠮷野").Count()==3,"Combining marks and supplementary Han");
            var saved=Studio.TimedText(new[]{"夜","空","Blue"},new List<long>{0,200,500},new HashSet<int>{0},new HashSet<int>{2});
            Check(new Lyrics(saved).Line(0)=="夜空 Blue","Tap timing mixed script round trip");
            var file=Path.Combine(folder,"Moonlight.lrc");
            string[] samples={"夜风穿过城市","燈光照亮歸途","街を歩こう"};
            int[] encodings={54936,950,932};
            for(int n=0;n<3;n++)
            {
                var sample="[00:00]"+samples[n];
                File.WriteAllText(file,sample,System.Text.Encoding.GetEncoding(encodings[n]));
                Check(EastAsian.ReadFile(file,n+1)==sample,"Legacy regional file "+n);
            }
            File.WriteAllText(file,"[00:00]夜风穿过霓虹闪烁的城市\n[00:05]星明かりの街を歩こう\n[00:10]燈光照亮回家的路");
            studio.LoadFile(file);
            var seek=Find<Slider>(studio).First(x=>x.Width==458);
            Find<Button>(studio).First(b=>b.ToolTip as string=="Pause preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            seek.Value=2570;
            Click(studio,"Effects");Click(studio,"Karaoke");Click(studio,"Gradient");Click(studio,"Fonts");
            Capture(studio,"chinese");
            var panel=Find<WordPanel>(studio).First();
            Check(panel.Children.Count==11 && panel.Current>=4,"Chinese character animation");
            var drop=Find<ComboBox>(studio).Where(x=>x.Width==215).ToArray();
            Check(drop.Length==3,"Regional font menus");
            drop[0].SelectedIndex=2;
            drop[1].SelectedIndex=2;
            drop[2].SelectedIndex=3;
            seek.Value=7280;
            Capture(studio,"japanese");
            Check(((TextBlock)panel.Children[0]).FontFamily.Source.Contains("Dela Gothic One"),"Japanese display override");
            studio.Toggle();
            var overlay=Application.Current.Windows.OfType<Overlay>().Single();
            seek.Value=11900;
            Capture(overlay,"traditional");
            var words=Find<WordPanel>(overlay).Single();
            Check(((TextBlock)words.Children[0]).FontFamily.Source.Contains("Iansui"),"Traditional overlay family");
            Click(studio,"日本語");
            Capture(overlay,"override");
            Check(((TextBlock)words.Children[0]).FontFamily.Source.Contains("Dela Gothic One"),"Manual language preference");
            Click(studio,"Auto");
            studio.Toggle();
            Click(studio,"Effects");Click(studio,"Line");Click(studio,"Solid");Click(studio,"Fonts");
            seek.Value=2010;Capture(studio,"brush");
            foreach(var menu in drop)menu.SelectedIndex=0;
            Click(studio,"Lyrics");
            File.Delete(file);
        }

        static void TestEffects(Studio studio,string folder)
        {
            Console.WriteLine("Display fonts: "+string.Join(", ",Lettering.DisplayFonts));
            Check(Lettering.DisplayFonts.Count()==15,"Font count");
            foreach(var face in Lettering.DisplayFonts)
            {
                GlyphTypeface glyph;
                var type=new Typeface(Lettering.Family(face),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
                Check(type.TryGetGlyphTypeface(out glyph) && glyph.FontUri.LocalPath.IndexOf("Fonts",StringComparison.OrdinalIgnoreCase)>=0,"Loaded "+face);
            }
            var menu=Find<ComboBox>(studio).First(x=>x.Items.Count>10);
            menu.SelectedItem=menu.Items.Cast<ComboBoxItem>().First(x=>(string)x.Tag=="Bungee");
            string file=Path.Combine(folder,"Violet Horizon.lrc");
            File.WriteAllText(file,"[00:00.00]Beneath the city lights\n[00:04.00]<00:04>Into <00:05>the <00:06>afterglow\n[00:09.00]Over the horizon");
            studio.LoadFile(file);
            var seek=Find<Slider>(studio).First(x=>x.Width==458);
            Find<Button>(studio).First(b=>b.ToolTip as string=="Pause preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            seek.Value=6570;
            Click(studio,"Effects");Click(studio,"Karaoke");Click(studio,"Pop");Click(studio,"Gradient");
            Capture(studio,"effects");
            var panel=Find<WordPanel>(studio).First();
            Check(panel.Current==2 && panel.Children.Count==3,"Karaoke word selection");
            var parts=panel.Children.Cast<TextBlock>().ToArray();
            Check(parts.All(t=>t.Foreground is LinearGradientBrush) && parts[2].Opacity==1 && parts[0].Opacity<1,"Gradient and focus");
            Check(((ScaleTransform)((TransformGroup)parts[2].RenderTransform).Children[0]).ScaleX>1,"Word scaling");
            studio.Toggle();
            var overlay=Application.Current.Windows.OfType<Overlay>().Single();
            overlay.UpdateLayout();
            var overlayWords=Find<WordPanel>(overlay).Single();
            Check(overlayWords.Current==2 && overlayWords.IsVisible,"Karaoke on the desktop overlay");
            var size=Find<Slider>(studio).First(x=>x.Maximum==84);
            size.Value=72;
            var boost=Find<Slider>(studio).First(x=>x.Maximum==160 && x.Minimum==100);
            boost.Value=150;
            Capture(overlay,"large-type");
            Check(overlayWords.Children.Cast<TextBlock>().All(x=>x.FontSize==72),"Large overlay size");
            size.Value=36;boost.Value=120;
            seek.Value=5600;
            Check(overlayWords.Current==1,"Overlay word seek");
            studio.Toggle();
            Click(studio,"Reveal");Click(studio,"Alternate");
            Capture(studio,"reveal");
            parts=panel.Children.Cast<TextBlock>().ToArray();
            Check(parts[2].Opacity==0 && parts[0].Opacity==1 && parts[1].Opacity==1,"Progressive reveal");
            Check(parts[1].Foreground!=parts[0].Foreground,"Alternating colors");
            Click(studio,"Solo");Click(studio,"Bounce");
            Capture(studio,"solo");
            Check(panel.Children.Cast<TextBlock>().Count(t=>t.Opacity>0)==1,"Solo word");
            Click(studio,"Line");Click(studio,"Off");Click(studio,"Solid");Click(studio,"Lyrics");
            Capture(studio,"display-font");
            menu.SelectedItem=menu.Items.Cast<ComboBoxItem>().First(x=>(string)x.Tag=="Segoe UI");
            File.Delete(file);
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                var l=new Lyrics("[offset:+100]\n[00:07.500][00:02.1]again\n[00:03.22]next\n[00:04.00]\n[00:03.22]translation");
                Check(l.At(1999)==-1 && l.At(2000)==0,"Pre-roll and tenths");
                Check(l.Line(l.At(3120))=="next  /  translation","Merged translations");
                Check(l.Line(l.At(3900))=="","Instrumental break");
                Check(l.Line(l.At(7400))=="again","Repeated timestamp");
                Check(new Lyrics("[offset:-150]\n[01:04]a").Lines[0].Time==64150,"Negative offset");
                try { new Lyrics("[00:90]wrong");throw new Exception("Invalid text"); } catch(FormatException){count++;}
                Check(Spotify.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")=="E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM","PKCE vector");
                Check(Native.Tint(255,0,20).R==255 && Native.Tint(0,0,0).G==255,"Dark and saturated color");
                var text=Studio.TimedText(new[]{"One","Two","Unused"},new List<long>{502,73554});
                var parsed=new Lyrics(text);
                Check(parsed.Lines.Length==2 && parsed.At(73553)==0 && parsed.Line(parsed.At(73554))=="Two","Tap timing round trip");
                string temp=Path.Combine(Path.GetTempPath(),"LyricifyTests-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                Network(temp).GetAwaiter().GetResult();
                var app=App.Create();
                TestWords();
                TestFluidMotion();
                TestCamera();
                TestBeatCamera();
                var studio=new Studio(temp);
                studio.Show();
                studio.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Capture(studio,"preview");
                TestDisplayClock(studio);
                TestKinetic(studio,temp);
                TestScripts(studio,temp);
                TestEffects(studio,temp);
                Click(studio,"Placement");
                Click(studio,"↖");
                Capture(studio,"placement");
                Click(studio,"↓");
                Click(studio,"Lyrics");
                Exception failure=null;
                studio.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                    var editor=app.Windows.OfType<Window>().First(w=>w.Title=="Time lyrics");
                    try
                    {
                        Find<TextBox>(editor).First().Text="First\nSecond";
                        Click(editor,"Start timing");
                        Click(editor,"Stamp   ·   Space");
                        Click(editor,"Undo");
                        Click(editor,"Stamp   ·   Space");
                        Capture(editor,"timing");
                        Click(editor,"Preview");
                    }
                    catch(Exception e){failure=e; editor.Close();}
                }));
                Click(studio,"Time lyrics");
                if(failure!=null)throw failure;
                Check(Find<TextBlock>(studio).Any(t=>t.Text=="First"),"Editor preview");
                string file=Path.Combine(temp,"test.lrc");
                File.WriteAllText(file,"[00:00]Overlay check\n[00:11]Second line");
                studio.LoadFile(file);
                Capture(studio,"loaded");
                studio.Toggle();
                studio.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                var hud=(Overlay)app.Windows[1];
                var style=Native.GetWindowLong(new WindowInteropHelper(hud).Handle,-20);
                Check((style&0x08000020)==0x08000020 && hud.Topmost,"Transparent non-activating overlay");
                Check(hud.ActualWidth>250 && hud.Text.ActualWidth>50,"Overlay layout");
                Capture(hud,"overlay");
                studio.Toggle();Check(!hud.IsVisible,"Hide overlay");
                studio.Close();
                File.Delete(file);File.Delete(Path.Combine(temp,"settings.json"));Directory.Delete(temp);
                Console.WriteLine("Passed {0} checks",count);
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
