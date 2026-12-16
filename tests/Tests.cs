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
                var studio=new Studio(temp);
                studio.Show();
                studio.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Capture(studio,"preview");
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
