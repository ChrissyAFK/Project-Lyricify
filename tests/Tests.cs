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
                var studio=new Studio(temp);
                studio.Show();
                studio.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Capture(studio,"preview");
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
