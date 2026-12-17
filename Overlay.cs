using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Runtime.InteropServices;
using Screen = System.Windows.Forms.Screen;

namespace Lyricify
{
    public class Settings
    {
        public int Mode = 1, Position = 7, Display, Size = 36, Opacity = 45, Offset, Palette = 1, Inset = 65;
        public bool Adaptive, Bold = true, Shadow = true;
        public string Typeface = "Segoe UI", ClientId = "";
        public int ScriptOverride;
        public int[] ScriptFonts = new int[3];
        public int Delivery, Motion=5, Fill, Direction, Emphasis=120, Transition=320, Strength=100;
        public int Kinetic, Energy=90, Pace=380;
        public int Camera, TravelTime=720;
        public int BeatMode=1, Response=90, Tempo=120;
        public bool ArtFonts=true, KineticBacking;
        public string[] Stops = {"#65F2FF","#B89AFF","#FF92CB"};
        public static readonly string[] Colors = {"#FFFFFF","#D2BCFF","#80E9FB","#8FF5C1","#FFDA8B","#FF9EBA"};
    }

    internal static class Native
    {
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int key);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr h,int key,int value);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);

        // Read sparse color values outside the central HUD area. Only an RGB average survives.
        internal static Color? Sample(Screen display)
        {
            var box = display.Bounds;
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return null;
            try
            {
                double r=0,g=0,b=0,sum=0;
                foreach(int x in new[]{17,39,61,83})
                foreach(int y in new[]{28,50,72})
                {
                    uint pixel = GetPixel(dc,box.X+box.Width*x/100,box.Y+box.Height*y/100);
                    if (pixel == 0xffffffff) continue;
                    int a=(int)(pixel&255),d=(int)((pixel>>8)&255),e=(int)((pixel>>16)&255);
                    double w = 10+Math.Max(a,Math.Max(d,e))-Math.Min(a,Math.Min(d,e));
                    r+=a*w; g+=d*w; b+=e*w; sum+=w;
                }
                if(sum==0) return null;
                return Tint(r/sum,g/sum,b/sum);
            }
            finally { ReleaseDC(IntPtr.Zero,dc); }
        }

        internal static Color Tint(double r,double g,double b)
        {
            double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b));
            double scale=99/Math.Max(45,max-min);
            return Color.FromRgb((byte)(255-(max-r)*scale),(byte)(255-(max-g)*scale),(byte)(255-(max-b)*scale));
        }
    }

    internal sealed class Caption : Border
    {
        readonly TextBlock above = Label(), active = Label(), below = Label();
        readonly WordPanel words = new WordPanel();
        readonly ScaleTransform zoom = new ScaleTransform();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly TranslateTransform stackMotion = new TranslateTransform();
        Brush[] paints;
        bool styled,refreshFonts;
        int lastIndex=-2;
        Lyrics lastLyrics;
        string lastTitle,lastArtist;
        readonly Border progress = new Border { Height=4, CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left };
        readonly Border rail;
        readonly StackPanel content = new StackPanel();
        readonly DropShadowEffect shadow = new DropShadowEffect { BlurRadius=7, ShadowDepth=2,Opacity=.98,Color=Colors.Black };
        static TextBlock Label()
        {
            return new TextBlock { TextAlignment=TextAlignment.Center,Foreground=Brushes.White,
                TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.Wrap };
        }

        public Caption()
        {
            TextOptions.SetTextHintingMode(this,TextHintingMode.Animated);
            CornerRadius=new CornerRadius(16);
            Padding=new Thickness(24,15,24,16);
            rail=new Border { Width=300, Height=4, CornerRadius=new CornerRadius(2), Margin=new Thickness(0,12,0,0),
                Background=new SolidColorBrush(Color.FromArgb(70,255,255,255)), Child=progress };
            content.Children.Add(above);
            content.Children.Add(active);
            content.Children.Add(words);
            var transforms=new TransformGroup();
            transforms.Children.Add(zoom);transforms.Children.Add(slide);
            active.RenderTransformOrigin=new Point(.5,.5);
            active.RenderTransform=transforms;
            content.RenderTransform=stackMotion;
            words.Visibility=Visibility.Collapsed;
            content.Children.Add(below);
            content.Children.Add(rail);
            Child=content;
        }

        public void StyleText(Settings s, Brush color)
        {
            TextOptions.SetTextHintingMode(this,s.Motion==0?TextHintingMode.Fixed:TextHintingMode.Animated);
            Background=new SolidColorBrush(Color.FromArgb((byte)(s.Opacity*2.55),9,9,22));
            content.Effect=s.Shadow ? shadow : null;
            active.FontSize=s.Size;
            active.MaxHeight=s.Size*4.4;
            Recolor(s,color);
            styled=refreshFonts=true;
            above.FontSize=below.FontSize=Math.Max(16,s.Size*.57);
            above.Opacity=.72; below.Opacity=.85;
            above.MaxHeight=below.MaxHeight=s.Size*1.65;
            above.Margin=new Thickness(0,0,0,6);
            below.Margin=new Thickness(0,6,0,0);
        }

        public void Recolor(Settings s,Brush color)
        {
            paints=Lettering.Paints(s,color);
            active.Foreground=progress.Background=paints[0];
            words.Recolor(paints);
        }

        public void Update(Settings s,Lyrics lyrics,long t,long duration,string title,string artist,string sourceName)
        {
            bool player = s.Mode==2 || lyrics==null;
            long ms=t+s.Offset;
            int i=player?-1:lyrics.At(ms);
            Cue cue=i<0?null:lyrics.Lines[i];
            var currentLyrics=player?null:lyrics;
            bool individual=cue!=null && cue.Words.Length>0 && cue.Words.Length<=180 && (s.Delivery!=0 || s.Fill==1 || s.Motion==6);
            if(refreshFonts || lastIndex!=i || lastLyrics!=currentLyrics || (player && (lastTitle!=title || lastArtist!=artist)))
            {
                active.FontFamily=EastAsian.Face(player?EastAsian.Detect(title):lyrics.Language(i),s);
                active.FontWeight=EastAsian.Weight(s,active.FontFamily);
                above.FontFamily=EastAsian.Face(player?Script.Other:lyrics.Language(i-1),s,true);
                below.FontFamily=EastAsian.Face(player?EastAsian.Detect(artist):lyrics.Language(i+1),s,true);
                lastTitle=title;lastArtist=artist;lastIndex=i;lastLyrics=currentLyrics;
                refreshFonts=false;
                active.Visibility=individual?Visibility.Collapsed:Visibility.Visible;
                words.Visibility=individual?Visibility.Visible:Visibility.Collapsed;
                above.Visibility=below.Visibility=player||s.Mode==1?Visibility.Visible:Visibility.Collapsed;
                rail.Visibility=player?Visibility.Visible:Visibility.Collapsed;
                above.Text=player?sourceName:s.Mode==1?lyrics.Line(i-1):"";
                below.Text=player?artist:s.Mode==1?lyrics.Line(i+1):"";
                active.Text=player?title:cue==null||cue.Text.Length==0?"•  •  •":cue.Text;
                active.Opacity=content.Opacity=1;zoom.ScaleX=zoom.ScaleY=1;
                stackMotion.Y=slide.X=slide.Y=0;
            }
            if(player){progress.Width=300.0*t/Math.Max(1,duration);return;}
            if(cue==null || cue.Text.Length==0)return;
            long next=i+1<lyrics.Lines.Length?lyrics.Lines[i+1].Time:duration;
            long age=ms-cue.Time;
            double length=Lettering.Duration(s,next-cue.Time);
            if(s.Motion!=0)
            {
                double enter=Lettering.Ease(age/Math.Min(length,270));
                double leave=i+1==lyrics.Lines.Length?0:1-Lettering.Ease((next-ms)/Math.Min(length*.42,145));
                stackMotion.Y=s.Motion==3?0:s.Size*s.Strength*.0018*((s.Mode==1?1-enter:0)-leave);
                content.Opacity=(.58+.42*enter)*(1-.7*leave);
            }
            if(individual)
            {
                long end=i+1<lyrics.Lines.Length?next:Math.Min(duration,cue.Time+Math.Max(2200,cue.Words.Length*950L));
                words.ShowCue(cue,ms,end,s,paints,styled);
                styled=false;
            }
            else
            {
                var motion=Lettering.Animate(s,age,length);
                zoom.ScaleX=zoom.ScaleY=motion.Scale;
                slide.X=motion.X;slide.Y=motion.Y;
                active.Opacity=motion.Opacity;
            }
        }
    }

    internal sealed class Overlay : Window
    {
        public readonly Caption Text = new Caption();
        internal readonly KineticStage Stage=new KineticStage {Visibility=Visibility.Collapsed};

        public void StyleText(Settings s,Brush color)
        {
            Text.StyleText(s,color);
            Stage.Configure(s,color);
        }

        public void Recolor(Settings s,Brush color)
        {
            Text.Recolor(s,color);
            Stage.Recolor(s,color);
        }

        public void Draw(Settings s,Lyrics lyrics,long now,long duration,string title,string artist,string label,Rhythm rhythm)
        {
            bool kinetic=s.Kinetic>0 && s.Mode!=2 && lyrics!=null;
            if(kinetic!=(Stage.Visibility==Visibility.Visible))
            {
                Stage.Visibility=kinetic?Visibility.Visible:Visibility.Collapsed;
                Text.Visibility=kinetic?Visibility.Collapsed:Visibility.Visible;
            }
            if(kinetic)Stage.Seek(lyrics,now+s.Offset,duration,rhythm);
            else Text.Update(s,lyrics,now,duration,title,artist,label);
        }
        public Overlay()
        {
            WindowStyle=WindowStyle.None;
            AllowsTransparency=true;
            Topmost=true;
            ShowInTaskbar=false;
            ShowActivated=false;
            Focusable=false;
            IsHitTestVisible=false;
            Background=Brushes.Transparent;
            var layer=new Grid { ClipToBounds=true };
            layer.Children.Add(Text);layer.Children.Add(Stage);
            Content=layer;
            Width=1; Height=1;
            SourceInitialized += delegate {
                var hwnd=new WindowInteropHelper(this).Handle;
                const int extended=-20, transparent=0x20, noActivate=0x08000000, tool=0x80;
                Native.SetWindowLong(hwnd,extended,Native.GetWindowLong(hwnd,extended)|transparent|noActivate|tool);
            };
        }

        public void Place(Settings s, Screen display)
        {
            var b=display.Bounds;
            var h=new WindowInteropHelper(this).Handle;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            double w=b.Width/scale, height=b.Height/scale;
            // Limit the transparent window to the caption's footprint.
            double width=Math.Min(920,w*.78), maxHeight=Math.Min(height*.72, s.Size*9+80);
            int ww=(int)(width*scale), hh=(int)(maxHeight*scale);
            int pad=(int)(Math.Min(s.Inset, Math.Min((w-width)/2,(height-maxHeight)/2))*scale);
            int col=s.Position%3, row=s.Position/3;
            int x=col==0?pad:col==2?b.Width-ww-pad:(b.Width-ww)/2;
            int y=row==0?pad:row==2?b.Height-hh-pad:(b.Height-hh)/2;
            Text.HorizontalAlignment=(HorizontalAlignment)col;
            Text.VerticalAlignment=(VerticalAlignment)row;
            Text.MaxWidth=width;
            Stage.HorizontalAlignment=(HorizontalAlignment)col;
            Stage.VerticalAlignment=(VerticalAlignment)row;
            Stage.Width=Math.Min(width,s.Size*19);
            Stage.Height=Math.Min(maxHeight,Stage.Width*.35);
            Native.SetWindowPos(h,new IntPtr(-1),b.Left+x,b.Top+y,ww,hh,0x0010);
        }
    }
}
