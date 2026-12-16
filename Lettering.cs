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

        internal struct Frame {public double Scale,X,Y,Opacity;}
        internal static double Ease(double fraction)
        {
            double t=Math.Min(1,Math.Max(0,fraction));
            return t*t*t*(10+t*(-15+6*t));
        }

        // Never let a slow effect cover the beginning of the following word.
        internal static double Duration(Settings s,long span)
        {
            return Math.Max(1,Math.Min(s.Transition,span*.86));
        }

        public static Frame Animate(Settings s,double age,double duration=0)
        {
            if(duration<=0)duration=s.Transition;
            double t=Math.Min(1,Math.Max(0,age/duration));
            double u=Ease(t), tail=1-u;
            double strength=s.Strength*.01, distance=s.Size*strength;
            var f=new Frame {Scale=1,Opacity=1};
            if(s.Motion==0 || (t>=1 && s.Motion!=7))return f;
            switch(s.Motion)
            {
                case 1:
                    f.Scale=1+strength*(t<.52?-.22+.29*Ease(t/.52):.07*(1-Ease((t-.52)/.48)));
                    f.Opacity=1-.50*tail;break;
                case 2: f.Y=tail*distance*.35;f.Opacity=u;break;
                case 3: f.Opacity=1-Math.Min(1,strength)*tail;break;
                case 4:
                    double arc=Math.Sin(Math.PI*t);
                    f.Y=-distance*.34*arc*arc*(.55+.45*Math.Cos(2*Math.PI*(t-.4)));break;
                case 5: f.X=tail*distance*.55;f.Y=tail*distance*.07;f.Opacity=u;break;
                case 6:
                    double wave=Math.Sin(Math.PI*t);
                    f.Y=-distance*.24*wave*wave;f.Opacity=.35+.65*Ease(t*2);break;
                case 7:
                    f.Y=distance*(.20*tail-.095*u*Math.Sin(2*Math.PI*age/(1400+4*s.Transition)));
                    f.Opacity=.35+.65*u;break;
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
            public double Expansion;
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
        long time,start;
        double duration,blend;
        long settledUntil;
        double Extra {get{return style.Delivery==0?0:style.Emphasis*.01-1;}}
        internal int Current {get{return current;}}

        internal void ShowCue(Cue next,long time,long end,Settings s,Brush[] colors,bool styled)
        {
            if(cue!=next || styled)
            {
                cue=next;style=s;paints=colors;
                settledUntil=0;
                Children.Clear();rows.Clear();
                var face=EastAsian.Face(cue.Script,s);
                tokens=cue.Words.Select(w=>new Token(w,s,face,cue.Script!=Script.Other)).ToArray();
                foreach(var token in tokens)Children.Add(token.Label);
                MaxHeight=s.Size*5.1;
                ClipToBounds=true;
                InvalidateMeasure();
            }
            else if(this.time<=time && time<settledUntil)return;
            this.time=time;
            current=cue.WordAt(time,end,out start);
            bool whole=s.Delivery==0;
            if(whole)start=cue.Time;
            long stop=whole || current+1==tokens.Length?end:cue.Start(current+1,end);
            duration=Lettering.Duration(s,stop-start);
            blend=s.Motion==0 || whole?1:Lettering.Ease((time-start)/Math.Min(duration*.76,210));
            settledUntil=s.Motion!=7 && time-start>=duration?stop:0;
            PaintFrame();
        }

        internal void Recolor(Brush[] colors)
        {
            paints=colors;
            if(tokens!=null)InvalidateArrange();
        }

        protected override Size MeasureOverride(Size available)
        {
            if(tokens==null)return new Size();
            double width=0,height=0;
            double room=style.Motion==5?style.Size*.55*style.Strength*.01:style.Motion==1?style.Size*.55:0;
            double limit=Math.Max(1,available.Width-2*room);
            rows.Clear();
            Row row=null;
            for(int i=0;i<tokens.Length;i++)
            {
                var t=tokens[i];
                t.Label.Measure(new Size(limit/(1+Extra),double.PositiveInfinity));
                var size=t.Label.DesiredSize;
                if(row==null || (style.Delivery!=3 && row.Width+t.Gap+size.Width+Math.Max(row.Widest,size.Width)*Extra>limit))
                {
                    row=new Row {From=i};
                    rows.Add(row);
                }
                row.To=i+1;
                row.Widest=Math.Max(row.Widest,size.Width);
                row.Width=style.Delivery==3?row.Widest:row.Width+size.Width+(row.From==i?0:t.Gap);
                double travel=style.Motion==0?0:style.Size*.34*style.Strength*.01;
                row.Height=Math.Max(row.Height,size.Height*(1+Extra)+travel);
            }
            foreach(var r in rows)
            {
                width=Math.Max(width,r.Width+r.Widest*Extra);
                height+=r.Height;
            }
            return new Size(width+room*2,height);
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
                    if(brush is LinearGradientBrush && style.Delivery!=3 && r.Width>0 && size.Width>0)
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

        double OffsetFor(int index)
        {
            if(index<0 || style.Delivery==0 || RenderSize.Height<=0)return 0;
            double top=0;
            foreach(var r in rows)
            {
                top+=r.Height;
                if(index<r.To)return Math.Max(0,top-RenderSize.Height);
            }
            return 0;
        }

        void PaintFrame()
        {
            if(rows.Count==0)return;
            bool whole=style.Delivery==0, solo=style.Delivery==3, karaoke=style.Delivery==2;
            double offset=OffsetFor(current)*blend+OffsetFor(current-1)*(1-blend);
            var frame=Lettering.Animate(style,time-start,duration);
            double age=time-start;
            foreach(var row in rows)
            {
                double total=0;
                for(int i=row.From;i<row.To;i++)
                {
                    var t=tokens[i];
                    bool hot=i==current, old=i==current-1;
                    double emphasis=hot?blend:old?1-blend:0;
                    var motion=frame;
                    if(style.Motion==6 && whole)
                    {
                        double delay=duration*.55*i/Math.Max(1,tokens.Length-1);
                        motion=Lettering.Animate(style,age-delay,duration*.45);
                    }
                    double alpha=1,scale=1,x=0,y=0;
                    if(karaoke)
                    {
                        double quiet=cue.Script==Script.Other?.43:.56;
                        double past=quiet+.26;
                        alpha=hot?quiet+(1-quiet)*blend:old?1-(1-past)*blend:i<current?past:quiet;
                        // Begin from the exact idle pose, even when the nominal entrance fades from zero.
                        scale=1+Extra*emphasis;
                        if(hot)
                        {
                            scale*=1+(motion.Scale-1)*blend;
                            double pulse=4*blend*(1-blend);
                            y=style.Motion==2?-style.Size*.13*pulse*style.Strength*.01:motion.Y*blend;
                            x=-motion.X*blend;
                        }
                    }
                    else if(whole || hot)
                    {
                        alpha=motion.Opacity;scale=motion.Scale*(1+(solo?1:emphasis)*Extra);
                        x=motion.X;y=motion.Y;
                        if(!whole && style.Motion!=0)alpha*=Lettering.Ease(age/Math.Min(85,duration*.55));
                    }
                    else if(solo)
                    {
                        alpha=old?1-blend:0;
                        scale=1+Extra;
                        if(old && style.Motion!=0)
                        {
                            y=-style.Size*.27*blend;
                            if(style.Motion==5)x=-style.Size*.40*blend;
                        }
                    }
                    else if(i>current)alpha=0;
                    else scale=1+Extra*emphasis;

                    if(!whole && style.Motion==6 && !solo && (karaoke || i<=current))
                    {
                        double crest=current-1+blend;
                        double d=Math.Abs(i-crest);
                        y=d<1.5?-style.Size*.23*style.Strength*.01*(1-Lettering.Ease(d/1.5)):0;
                    }
                    if(!whole && style.Motion==7 && !solo)
                    {
                        double phase=(time-cue.Time)*2*Math.PI/(1400+4*style.Transition);
                        y=-style.Size*.085*style.Strength*.01*Math.Sin(phase-i*.65);
                    }
                    t.Label.Opacity=Math.Max(0,Math.Min(1,alpha));
                    t.Zoom.ScaleX=t.Zoom.ScaleY=scale;
                    t.Shift.X=x;
                    t.Shift.Y=y-offset;
                    t.Expansion=solo?0:t.Label.DesiredSize.Width*Math.Max(0,scale-1);
                    total+=t.Expansion;
                }
                // Split the changing width between neighbors. No measuring or line wrapping per frame.
                double delta=-total*.5;
                for(int i=row.From;i<row.To;i++)
                {
                    var t=tokens[i];
                    t.Shift.X+=delta+t.Expansion*.5;
                    delta+=t.Expansion;
                }
            }
        }
    }
}
