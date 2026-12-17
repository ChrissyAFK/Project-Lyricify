using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;

namespace Lyricify
{
    // Render brand assets from the same waveform, landscape and text used by the app.
    internal static class Showcase
    {
        static SolidColorBrush Paint(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
        static LinearGradientBrush Tint()
        {
            return new LinearGradientBrush(Paint("#81EDFF").Color,Paint("#D59AFF").Color,13);
        }
        static void Mark(DrawingContext dc,double x,double y,double size,Brush brush)
        {
            double[] heights={.34,.74,1,.60,.32};
            for(int i=0;i<5;i++)
            {
                double h=size*heights[i];
                dc.DrawRoundedRectangle(brush,null,new Rect(x+i*size*.212,y+(size-h)/2,size*.137,h),size*.069,size*.069);
            }
        }
        internal static byte[] Render(Visual view,int width,int height)
        {
            var element=view as FrameworkElement;
            if(element!=null)
            {
                element.Measure(new Size(width,height));
                element.Arrange(new Rect(0,0,width,height));element.UpdateLayout();
            }
            var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            img.Render(view);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
            using(var stream=new MemoryStream()){png.Save(stream);return stream.ToArray();}
        }
        static void Icon()
        {
            int[] sizes={16,24,32,48,64,128,256};
            var frames=new List<byte[]>();
            foreach(int size in sizes)
            {
                var icon=new DrawingVisual();
                using(var dc=icon.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(size/256.0,size/256.0));
                    dc.DrawRoundedRectangle(Paint("#19162F"),null,new Rect(0,0,256,256),56,56);
                    Mark(dc,36,33,190,Tint());
                    dc.Pop();
                }
                frames.Add(Render(icon,size,size));
            }
            using(var writer=new BinaryWriter(File.Create("assets/Lyricify.ico")))
            {
                writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
                int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++)
                {
                    writer.Write((byte)(sizes[i]%256));writer.Write((byte)(sizes[i]%256));
                    writer.Write((short)0);writer.Write((short)1);writer.Write((short)32);
                    writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;
                }
                foreach(var bytes in frames)writer.Write(bytes);
            }
        }
        static void Type(DrawingContext dc,string text,string family,double size,Brush color,double x,double y)
        {
            var fmt=new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(family),size,color,1.0);
            dc.DrawText(fmt,new Point(x,y));
        }
        static void Cover()
        {
            var bg=new Scene {Width=1300,Height=680};
            bg.Measure(new Size(1300,680));bg.Arrange(new Rect(0,0,1300,680));bg.UpdateLayout();
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(bg),null,new Rect(-10,-20,1300,680));
                var gradient=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(1,.15)};
                gradient.GradientStops.Add(new GradientStop(Paint("#FA101020").Color,0));
                gradient.GradientStops.Add(new GradientStop(Paint("#DA17132E").Color,.34));
                gradient.GradientStops.Add(new GradientStop(Paint("#16110E22").Color,.81));
                dc.DrawRectangle(gradient,null,new Rect(0,0,1280,640));
                Mark(dc,86,143,74,Tint());
                Type(dc,"Lyricify","Segoe UI Bold",109,Brushes.White,78,228);
                Type(dc,"Live lyrics over your game","Segoe UI Semibold",33,Paint("#DFD8FF"),85,383);
                Type(dc,"WINDOWS   /   x64      •      v"+Release.Version,"Segoe UI Semibold",19,Paint("#B9ADDB"),87,494);
            }
            File.WriteAllBytes("docs/media/social.png",Render(visual,1280,640));
        }
        [STAThread] public static void Main()
        {
            Directory.CreateDirectory("assets");Directory.CreateDirectory("docs/media");
            Icon();Cover();
            var app=App.Create();
            var temp=Path.Combine(Path.GetTempPath(),"LyricifyShowcase-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var settings=new Settings {Typeface="Bungee",Fill=2,Motion=6,Delivery=2,Kinetic=1,Size=38};
            File.WriteAllText(Path.Combine(temp,"settings.json"),new JavaScriptSerializer().Serialize(settings));
            var studio=new Studio(temp);
            studio.RenderShowcase();
            studio.Close();
            File.Delete(Path.Combine(temp,"settings.json"));Directory.Delete(temp);
            GC.KeepAlive(app);
        }
    }

    internal partial class Studio
    {
        internal void RenderShowcase()
        {
            clock.Set(8390,false);Render();
            var body=(FrameworkElement)Content;
            Content=null;
            var page=new Border {Child=body,Background=Background};
            TextBlock.SetFontFamily(page,FontFamily);TextBlock.SetFontSize(page,14);
            var tabs=UniformGridHost(body);
            foreach(string tab in new[]{"Kinetic","Effects","Fonts"})
            {
                tabs.Children.OfType<Button>().First(b=>(b.Content as string)==tab).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                File.WriteAllBytes("docs/media/"+tab.ToLowerInvariant()+".png",Showcase.Render(page,1080,730));
            }
        }

        static Panel UniformGridHost(FrameworkElement root)
        {
            var body=(StackPanel)((Viewbox)root).Child;
            var columns=(Grid)body.Children[1];
            var settings=(StackPanel)((Border)columns.Children[1]).Child;
            return (Panel)((Border)settings.Children[0]).Child;
        }
    }
}
