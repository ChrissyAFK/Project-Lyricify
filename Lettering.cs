using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lyricify
{
    internal static class Lettering
    {
        static readonly Dictionary<string,FontFamily> bundled=Load();
        static Dictionary<string,FontFamily> Load()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Fonts")+Path.DirectorySeparatorChar;
            var result=new Dictionary<string,FontFamily>();
            if(Directory.Exists(path))
                foreach(var family in Fonts.GetFontFamilies(path))
                    result[family.Source.Split('#').Last()]=family;
            return result;
        }

        public static IEnumerable<string> DisplayFonts {get{return bundled.Keys.OrderBy(n=>n);}}
        public static bool IsDisplay(string name){return name!=null && bundled.ContainsKey(name);}
        public static FontFamily Family(string name)
        {
            return IsDisplay(name)?bundled[name]:new FontFamily(string.IsNullOrWhiteSpace(name)?"Segoe UI":name);
        }

        public static Brush Gradient(string[] stops,int direction)
        {
            var g=new LinearGradientBrush {
                StartPoint=new Point(0,0),EndPoint=new Point(direction==1?0:1,direction==0?0:1)
            };
            for(int i=0;i<3;i++)g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stops[i]),i*.5));
            g.Freeze();
            return g;
        }

        public static Brush[] Paints(Settings s,Brush color)
        {
            if(s.Fill==0)return new[]{color};
            var stops=(string[])s.Stops.Clone();
            if(s.Adaptive)stops[1]=color.ToString();
            if(s.Fill==2)return new[]{Gradient(stops,s.Direction)};
            return stops.Select(x=>(Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(x))).ToArray();
        }

        internal struct Frame {public double Scale,Y,Opacity;}
        public static Frame Animate(Settings s,long age)
        {
            double t=Math.Min(1,Math.Max(0,age/(double)s.Transition));
            double tail=(1-t)*(1-t);
            var f=new Frame {Scale=1,Opacity=1};
            if(t>=1 || s.Motion==0)return f;
            switch(s.Motion)
            {
                case 1: f.Scale=1-tail*Math.Cos(t*Math.PI*2)*.31;break;
                case 2: f.Y=tail*s.Size*.43;f.Opacity=1-tail;break;
                case 3: f.Opacity=1-tail;break;
                case 4: f.Y=-Math.Abs(Math.Sin(2*Math.PI*t))*(1-t)*s.Size*.32;break;
            }
            return f;
        }
    }

    // Keep the same line breaks throughout a cue. Reserve space for the largest
    // emphasized word per row, then animate transforms without reflowing the text.
    internal sealed class WordPanel : Panel
    {
        sealed class Token
        {
            public readonly TextBlock Label;
            public readonly ScaleTransform Zoom=new ScaleTransform();
            public readonly TranslateTransform Shift=new TranslateTransform();
            public readonly double Gap;
            public Token(Word w,Settings s,FontFamily family,bool eastAsian)
            {
                Gap=w.Space?s.Size*.33:eastAsian?s.Size*.055:0;
                var transforms=new TransformGroup();
                transforms.Children.Add(Zoom);transforms.Children.Add(Shift);
                Label=new TextBlock {Text=w.Text,FontSize=s.Size,FontFamily=family,
                    FontWeight=EastAsian.Weight(s,family),TextTrimming=TextTrimming.CharacterEllipsis,
                    RenderTransformOrigin=new Point(.5,.5),RenderTransform=transforms};
            }
        }
        sealed class Row
        {
            public int From,To;
            public double Width,Height,Widest;
        }
        readonly List<Row> rows=new List<Row>();
        Token[] tokens;
        Cue cue;
        Settings style;
        Brush[] paints;
        int current;
        Lettering.Frame frame;
        double Extra {get{return style.Delivery==0?0:style.Emphasis*.01-1;}}
        internal int Current {get{return current;}}

        internal void ShowCue(Cue next,long time,long end,Settings s,Brush[] colors,bool styled)
        {
            if(cue!=next || styled)
            {
                cue=next;style=s;paints=colors;
                Children.Clear();rows.Clear();
                var face=EastAsian.Face(cue.Script,s);
                tokens=cue.Words.Select(w=>new Token(w,s,face,cue.Script!=Script.Other)).ToArray();
                foreach(var token in tokens)Children.Add(token.Label);
                MaxHeight=s.Size*5.1;
                ClipToBounds=true;
                InvalidateMeasure();
            }
            long start;
            current=cue.WordAt(time,end,out start);
            frame=Lettering.Animate(s,time-(s.Delivery==0?cue.Time:start));
            PaintFrame();
        }

        protected override Size MeasureOverride(Size available)
        {
            if(tokens==null)return new Size();
            double width=0,height=0;
            rows.Clear();
            Row row=null;
            for(int i=0;i<tokens.Length;i++)
            {
                var t=tokens[i];
                t.Label.Measure(new Size(available.Width/(1+Extra),double.PositiveInfinity));
                var size=t.Label.DesiredSize;
                if(row==null || (style.Delivery!=3 && row.Width+t.Gap+size.Width+Math.Max(row.Widest,size.Width)*Extra>available.Width))
                {
                    row=new Row {From=i};
                    rows.Add(row);
                }
                row.To=i+1;
                row.Widest=Math.Max(row.Widest,size.Width);
                row.Width=style.Delivery==3?row.Widest:row.Width+size.Width+(row.From==i?0:t.Gap);
                row.Height=Math.Max(row.Height,size.Height*(1+Extra));
            }
            foreach(var r in rows)
            {
                width=Math.Max(width,r.Width+r.Widest*Extra);
                height+=r.Height;
            }
            return new Size(width,height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            double y=0;
            foreach(var r in rows)
            {
                double x=(final.Width-r.Width)*.5;
                for(int i=r.From;i<r.To;i++)
                {
                    var t=tokens[i];var size=t.Label.DesiredSize;
                    if(i!=r.From)x+=t.Gap;
                    if(style.Delivery==3)x=(final.Width-size.Width)*.5;
                    t.Label.Arrange(new Rect(x,y+(r.Height-size.Height)*.5,size.Width,size.Height));
                    Brush brush=paints[i%paints.Length];
                    if(style.Fill==2 && style.Delivery!=3 && r.Width>0 && size.Width>0)
                    {
                        // Continue the gradient across word boundaries.
                        var g=((LinearGradientBrush)brush).Clone();
                        double origin=x-(final.Width-r.Width)*.5;
                        g.MappingMode=BrushMappingMode.Absolute;
                        g.StartPoint=new Point(-origin,0);
                        g.EndPoint=new Point((style.Direction==1?0:r.Width)-origin,style.Direction==0?0:size.Height);
                        brush=g;
                    }
                    t.Label.Foreground=brush;
                    x+=size.Width;
                }
                y+=r.Height;
            }
            PaintFrame();
            return final;
        }

        void PaintFrame()
        {
            double top=0,offset=0;
            foreach(var r in rows)
            {
                if(style.Delivery!=0 && current>=r.From && current<r.To && RenderSize.Height>0)
                    offset=Math.Max(0,top+r.Height-RenderSize.Height);
                top+=r.Height;
            }
            foreach(var row in rows)
            {
                bool here=row.From<=current && current<row.To;
                double dx=here && style.Delivery!=3?tokens[current].Label.DesiredSize.Width*Extra*.5:0;
                for(int i=row.From;i<row.To;i++)
                {
                    var t=tokens[i];
                    bool hot=i==current;
                    bool animate=style.Delivery==0 || hot;
                    bool visible=style.Delivery==0 || style.Delivery==2 || (style.Delivery==1?i<=current:hot);
                    double alpha=style.Delivery==2 && !hot?(i<current?.69:.43):1;
                    if(cue.Script!=Script.Other && alpha<1)alpha+=.13;
                    t.Label.Opacity=visible?alpha*(animate?frame.Opacity:1):0;
                    t.Zoom.ScaleX=t.Zoom.ScaleY=(hot?1+Extra:1)*(animate?frame.Scale:1);
                    t.Shift.X=hot?0:(i<current?-dx:dx);
                    t.Shift.Y=(animate?frame.Y:0)-offset;
                }
            }
        }
    }
}
