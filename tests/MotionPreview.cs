using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lyricify
{
    // Offline preview using the same Caption renderer as the desktop overlay.
    internal static class MotionPreview
    {
        const int Width=684,Height=276;
        static SolidColorBrush Paint(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}

        [STAThread]
        public static void Main()
        {
            App.Create();
            var view=new Canvas{Width=Width,Height=Height,Background=Paint("#151520")};
            var grid=new Grid[3];
            var captions=new Caption[3];
            var settings=new Settings[3];
            var labels=new[]{"GLIDE","WAVE","FLOAT"};
            var lines=new[]{
                new Lyrics("[00:00]<00:00>Into <00:00.50>the <00:01.05>afterglow"),
                new Lyrics("[00:00]夜风穿过霓虹闪烁的城市"),
                new Lyrics("[00:00]星明かりの街を歩こう")
            };
            for(int i=0;i<3;i++)
            {
                settings[i]=new Settings{Motion=i+5,Mode=0,Fill=2,Delivery=i==0?1:i==1?2:0,
                    Typeface=i==0?"Bungee":"Segoe UI",Transition=440,Size=i==0?29:34,Opacity=0,Shadow=false,Emphasis=125};
                captions[i]=new Caption{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(0)};
                captions[i].StyleText(settings[i],Brushes.White);
                grid[i]=new Grid{Width=562,Height=92};
                grid[i].Children.Add(captions[i]);
                Canvas.SetTop(grid[i],i*92);Canvas.SetLeft(grid[i],110);view.Children.Add(grid[i]);
                var label=new TextBlock{Text=labels[i],FontSize=14,FontWeight=FontWeights.Bold,Foreground=Paint("#C4B4F9")};
                Canvas.SetLeft(label,26);Canvas.SetTop(label,i*92+36);view.Children.Add(label);
                if(i>0)
                {
                    var rule=new Border{Width=Width-52,Height=1,Background=Paint("#393448")};
                    Canvas.SetLeft(rule,26);Canvas.SetTop(rule,i*92);view.Children.Add(rule);
                }
            }
            var palette=new List<Color>();
            var bg=Paint("#151520").Color;
            foreach(string hex in new[]{"#65F2FF","#83D8FF","#A2B5FF","#B89AFF","#CE98EF","#E595DB","#FF92CB","#C4B4F9"})
            {
                var color=Paint(hex).Color;
                for(int j=0;j<32;j++)palette.Add(Color.FromRgb((byte)(bg.R+(color.R-bg.R)*j/31),
                    (byte)(bg.G+(color.G-bg.G)*j/31),(byte)(bg.B+(color.B-bg.B)*j/31)));
            }
            var colors=new BitmapPalette(palette);
            var gif=new GifBitmapEncoder();
            for(int n=0;n<90;n++)
            {
                int t=(n*40+1840)%3600;
                for(int i=0;i<3;i++)
                {
                    captions[i].Update(settings[i],lines[i],t,3200,"","","");
                    grid[i].Opacity=Lettering.Ease(t/180.0)*Lettering.Ease((3600-t)/350.0);
                }
                view.Measure(new Size(Width,Height));view.Arrange(new Rect(0,0,Width,Height));view.UpdateLayout();
                var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
                image.Render(view);
                var indexed=new FormatConvertedBitmap(image,PixelFormats.Indexed8,colors,0);
                gif.Frames.Add(BitmapFrame.Create(indexed));
            }
            SaveLoop(gif,"bin/motion.gif");
            int slot=palette.Count;
            foreach(string hex in new[]{"#FFFDF9","#10101B","#D4D2D1","#928F92","#6D696F","#48464E","#FAE6F1","#E1F7FF"})
                palette[--slot]=Paint(hex).Color;
            KineticPreview(new BitmapPalette(palette));
        }

        static void KineticPreview(BitmapPalette colors)
        {
            const int width=680,height=238;
            var stage=new KineticStage {Width=width,Height=height};
            var surface=new Border {Width=width,Height=height,Child=stage,Background=Paint("#151520")};
            var s=new Settings {Kinetic=1,Fill=2,Energy=100,Pace=460,Shadow=false};
            stage.Configure(s,Paint("#B89AFF"));
            // Duplicate the cycle so the loop includes a real camera move at the seam.
            var lyrics=new Lyrics("[00:00][00:14.40]Into the afterglow\n"+
                "[00:02.40][00:16.80]Catch the last light\n"+
                "[00:04.80][00:19.20]Over the horizon\n"+
                "[00:07.20][00:21.60]Through the stars\n"+
                "[00:09.60][00:24.00]Turning into dawn\n"+
                "[00:12.00][00:26.40]We fly home\n[00:28.80]");
            var gif=new GifBitmapEncoder();
            for(int n=0;n<360;n++)
            {
                int t=n*40+9120;
                // Visual test grid only. No audio is generated or read.
                double intensity=.16+.78*(1-Math.Cos(t*Math.PI/3600))*.5;
                stage.Seek(lyrics,t,28800,Rhythm.Grid(t,70,480,intensity,1.12));
                surface.Measure(new Size(width,height));
                surface.Arrange(new Rect(0,0,width,height));surface.UpdateLayout();
                var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                image.Render(surface);
                var indexed=new FormatConvertedBitmap(image,PixelFormats.Indexed8,colors,0);
                gif.Frames.Add(BitmapFrame.Create(indexed));
            }
            SaveLoop(gif,"bin/kinetic.gif");
        }

        static void SaveLoop(GifBitmapEncoder gif,string path)
        {
            using(var data=new MemoryStream())
            using(var file=File.Create(path))
            {
                gif.Save(data);
                var bytes=data.ToArray();
                int start=13+((bytes[10]&128)==0?0:3*(2<<(bytes[10]&7)));
                file.Write(bytes,0,start);
                byte[] loop={33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0};
                file.Write(loop,0,loop.Length);
                // The framework encoder omits frame delays. Preserve the LZW blocks.
                byte[] delay={33,249,4,4,4,0,0,0};
                while(bytes[start]==44)
                {
                    file.Write(delay,0,delay.Length);
                    int pos=start+10;
                    if((bytes[pos-1]&128)!=0)pos+=3*(2<<(bytes[pos-1]&7));
                    pos++;
                    while(bytes[pos]!=0)pos+=bytes[pos]+1;
                    file.Write(bytes,start,pos+1-start);
                    start=pos+1;
                }
                if(bytes[start]!=59)throw new InvalidDataException("Invalid GIF trailer");
                file.WriteByte(59);
            }
        }
    }
}
