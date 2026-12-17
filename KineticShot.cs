using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Lyricify
{
    // A vector scene with lyric timing and an optional transient motion signal.
    internal sealed partial class KineticShot
    {
        internal const double W=800,H=280;
        static readonly Brush Paper=Frozen("#FFFDF9"), Ink=Frozen("#10101B");
        static readonly Brush Shade=Frozen("#A6000010");
        static Brush Frozen(string hex)
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();return brush;
        }
        static double Clamp(double v){return Math.Max(0,Math.Min(1,v));}
        static double Ease(double v){return Lettering.Ease(v);}
        static double Out(double v){return 1-Math.Pow(1-Clamp(v),4);}
        static double Fit(double width,double height,double targetW,double targetH)
        {
            return Math.Min(targetW/Math.Max(1,width),targetH/Math.Max(1,height));
        }

        internal sealed class Shape
        {
            public readonly Geometry Path;
            public readonly double Width,Height,Advance;
            public Shape(string text,Typeface face)
            {
                var fmt=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,100,Paper,1.0);
                var path=fmt.BuildGeometry(new Point());
                var b=path.Bounds;
                Advance=Math.Max(1,fmt.WidthIncludingTrailingWhitespace);
                if(b.IsEmpty){Path=Geometry.Empty;Width=Advance;Height=80;return;}
                Width=b.Width;Height=b.Height;
                var group=new GeometryGroup {FillRule=FillRule.Nonzero};
                group.Children.Add(path);
                group.Transform=new TranslateTransform(-b.X-b.Width/2,-b.Y-b.Height/2);
                group.Freeze();Path=group;
            }
        }

        sealed class Part
        {
            public int Index;
            public double X,Y,Scale,Width,Height;
            public Shape Art;
        }
        readonly List<Part> layout=new List<Part>();
        readonly Dictionary<string,Shape> shapes=new Dictionary<string,Shape>();
        Settings options;
        Brush[] paints;

        Typeface face;
        Cue cue;
        Shape context;
        long now,pageStart,pageEnd,lineEnd,wordStart,wordEnd;
        double energy,phase,inTime,exit;
        Rhythm rhythm;
        internal void React(Rhythm signal)
        {
            rhythm=signal;
            energy=options.Energy*.01*(1+.18*rhythm.Drive+.08*rhythm.Accent);
        }
        int first,last,hot;
        internal int Scene {get;private set;}
        internal int ActiveWord {get{return hot;}}
        internal int FirstWord {get{return first;}}
        internal int LastWord {get{return last;}}
        internal int ShapeCount {get{return shapes.Count;}}

        internal long Start {get{return pageStart;}}
        internal long End {get{return pageEnd;}}
        internal int Number {get{return cue.PhraseNumber+first;}}
        internal bool Joined {get;private set;}
        internal bool Continues {get;private set;}

        public void Configure(Settings s,Brush color)
        {
            options=s;Reset();
            energy=s.Energy/100.0;
            Recolor(s,color);
        }

        internal void Reset()
        {
            cue=null;layout.Clear();shapes.Clear();context=null;hot=-1;Scene=0;
        }

        public void Recolor(Settings s,Brush color){paints=Lettering.Paints(s,color);}

        internal bool Contains(Cue line,long ms)
        {
            return cue!=null && line==cue && ms>=pageStart && ms<pageEnd;
        }

        Brush Accent(int index){return paints[Math.Max(0,index)%paints.Length];}

        Shape Type(string text)
        {
            Shape result;
            if(!shapes.TryGetValue(text,out result))shapes[text]=result=new Shape(text,face);
            return result;
        }

        string WordText(int index)
        {
            string text=cue.Words[index].Text;
            return options.ArtFonts?text.ToUpperInvariant():text;
        }

        internal void Seek(Lyrics lyrics,long ms,long duration)
        {
            int index=lyrics.At(ms);
            var next=index>=0?lyrics.Lines[index]:null;
            if(next==null || next.Words.Length==0 || options==null)
            {
                Reset();
                return;
            }
            long end=index+1<lyrics.Lines.Length?lyrics.Lines[index+1].Time:duration;
            long lastTime=index+1<lyrics.Lines.Length?end:Math.Min(duration,next.Time+Math.Max(2200,next.Words.Length*950L));
            if(next==cue && ms==now && lastTime==lineEnd)return;
            int word=next.WordAt(ms,lastTime,out wordStart);
            int scene=options.Kinetic==1?next.PhraseNumber%6+2:options.Kinetic;
            if(cue!=next || Scene!=scene || lastTime!=lineEnd || Math.Max(0,word)<first || word>=last)
            {
                Scene=scene;cue=next;lineEnd=lastTime;
                BuildPage(Math.Max(0,word),end);
                bool director=options.Kinetic==1;
                Joined=director && (first>0 || (index>0 && lyrics.Lines[index-1].Words.Length>0 && cue.Start(0,lineEnd)<=cue.Time));
                Continues=director && (last<cue.Words.Length || (index+1<lyrics.Lines.Length &&
                    lyrics.Lines[index+1].Words.Length>0 && lyrics.Lines[index+1].Words[0].Anchor<=end));
            }
            hot=word;now=ms;
            wordEnd=hot+1<cue.Words.Length?cue.Start(hot+1,lineEnd):pageEnd;
            if(hot<0)wordStart=cue.Time;
            double span=Math.Max(1,pageEnd-pageStart);
            phase=Clamp((ms-pageStart)/span);
            inTime=Math.Max(1,Math.Min(options.Pace,span*.48));
            exit=Continues?0:1-Ease((pageEnd-ms)/Math.Min(inTime*.53,165));

        }

        void BuildPage(int index,long end)
        {
            // Short phrases keep type legible on narrow screens, including unspaced lyrics.
            int count=cue.Script==Script.Other?7:12;
            int pages=(cue.Words.Length+count-1)/count;
            int pageSize=(cue.Words.Length+pages-1)/pages;
            first=(index/pageSize)*pageSize;
            last=Math.Min(first+pageSize,cue.Words.Length);
            pageStart=first==0?cue.Time:cue.Start(first,lineEnd);
            pageEnd=last==cue.Words.Length?end:cue.Start(last,lineEnd);
            shapes.Clear();layout.Clear();
            var family=EastAsian.Face(cue.Script,options);
            if(options.ArtFonts)
            {
                Script language=EastAsian.Resolve(cue.Script,options);
                if(language==Script.Other)
                    family=Lettering.Family(Scene==2 || Scene==6?"Anton":Scene==3?"Bungee":Scene==5?"Black Ops One":"Segoe UI Black");
                else if(options.ScriptFonts[(int)language-1]==0 && language==Script.Japanese)
                    family=EastAsian.Regional(language,Scene==2?"Dela Gothic One":"Zen Maru Gothic");
            }
            face=new Typeface(family,FontStyles.Normal,options.ArtFonts?FontWeights.Normal:EastAsian.Weight(options,family),FontStretches.Normal);
            string text="";
            for(int i=first;i<last;i++)
            {
                if(i>first && cue.Words[i].Space)text+=" ";
                text+=WordText(i);
                layout.Add(new Part {Index=i,Art=Type(WordText(i))});
            }
            context=new Shape(text,new Typeface(EastAsian.Face(cue.Script,options,true),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal));
            if(Scene==3)LayoutCutout();
            if(Scene==4)LayoutCascade();
        }

        void LayoutCutout()
        {
            // Balance two rows by measured ink width rather than character count.
            double total=layout.Sum(x=>x.Art.Width+23),width=0,best=double.MaxValue;
            int cut=layout.Count;
            for(int i=1;i<layout.Count;i++)
            {
                width+=layout[i-1].Art.Width+23;
                double diff=Math.Abs(width-total*.48);
                if(diff<best){cut=i;best=diff;}
            }
            for(int r=0;r<2;r++)
            {
                var row=layout.Skip(r==0?0:cut).Take(r==0?cut:layout.Count-cut).ToArray();
                if(row.Length==0)continue;
                double gap=cue.Script==Script.Other?24:9;
                double w=row.Sum(a=>a.Art.Width)+gap*(row.Length-1);
                double scale=Fit(w,row.Max(a=>a.Art.Height),650,layout.Count==1?148:r==0?78:91);
                double x=(800-w*scale)/2+(layout.Count==1?0:r==0?-22:22);
                foreach(var p in row)
                {
                    p.Scale=scale;p.Width=p.Art.Width*scale;p.Height=p.Art.Height*scale;
                    p.X=x+p.Width/2;p.Y=layout.Count==1?140:r==0?91:189;
                    x+=p.Width+gap*scale;
                }
            }
        }

        void LayoutCascade()
        {
            var words=layout.ToArray();
            layout.Clear();
            double x=0;
            foreach(var part in words)
            {
                if(part.Index>first && cue.Words[part.Index].Space)x+=26;
                string text=WordText(part.Index);
                var glyphs=StringInfo.GetTextElementEnumerator(text);
                // Preserve joined scripts and ligatures where splitting breaks shaping.
                bool intact=System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u0590-\u0dff\u200d]") || text.Length>42;
                while(glyphs.MoveNext())
                {
                    var art=intact?part.Art:Type(glyphs.GetTextElement());
                    double advance=Math.Max(art.Advance,art.Width+3);
                    layout.Add(new Part {Index=part.Index,Art=art,X=x+advance*.5});
                    x+=advance+2;
                    if(intact)break;
                }
            }
            double scale=Fit(x,layout.Max(a=>a.Art.Height),648,99);
            foreach(var p in layout)
            {
                p.Scale=scale;p.X=400+(p.X-x/2)*scale;
                p.Width=p.Art.Width*scale;p.Height=p.Art.Height*scale;
            }
        }

        internal void DrawScene(DrawingContext dc)
        {
            if(cue==null || hot<0 || layout.Count==0)return;
            dc.PushOpacity(1-exit);
            switch(Scene)
            {
                case 2:Poster(dc);break;
                case 3:Cutout(dc);break;
                case 4:Cascade(dc);break;
                case 5:Tunnel(dc);break;
                case 6:Reel(dc);break;
                case 7:Axis(dc);break;
            }
            dc.Pop();
        }

        // Ink is centered on its own bounds so pivots stay attached to the word.
        void Draw(DrawingContext dc,Shape art,double x,double y,double scale,Brush fill,double opacity=1,
            double rotation=0,double outline=0,double stretch=1)
        {
            if(opacity<=.002 || scale<=0)return;
            var matrix=Matrix.Identity;
            matrix.Scale(scale,scale*stretch);matrix.Rotate(rotation);matrix.Translate(x,y);
            dc.PushTransform(new MatrixTransform(matrix));dc.PushOpacity(Clamp(opacity));
            if(outline>0)dc.DrawGeometry(null,new Pen(fill,outline/scale){LineJoin=PenLineJoin.Round},art.Path);
            else
            {
                if(options.Shadow)
                {
                    dc.PushTransform(new TranslateTransform(1.5/scale,3/scale));
                    dc.DrawGeometry(Shade,new Pen(Shade,3/scale){LineJoin=PenLineJoin.Round},art.Path);dc.Pop();
                }
                dc.DrawGeometry(fill,null,art.Path);
            }
            dc.Pop();dc.Pop();
        }

        double WordPhase()
        {
            if(Joined && hot==first)return 1;
            return Clamp((now-wordStart)/Math.Max(1.0,Math.Min(options.Pace,Math.Max(1,wordEnd-wordStart)*.8)));
        }

        void Poster(DrawingContext dc)
        {
            var art=layout[hot-first].Art;
            double t=WordPhase(),a=Out(t),dir=(hot&1)==0?1:-1;
            double hit=Math.Sin(Math.PI*t)*(1-t)*energy;
            double zoom=1-.44*(1-a)*energy+.14*hit+.035*phase+.045*rhythm.Accent;
            double scale=Fit(art.Width,art.Height,565,134)*zoom;
            double y=153+energy*(1-a)*79-15*hit-26*exit;
            double x=400+dir*energy*((1-a)*125-14*hit+9*(phase-.5));
            double tilt=energy*(-4+dir*(1-a)*23+phase*3);
            Brush accent=Accent(hot);
            // A pair of delayed contour prints peels away on each hit.
            for(int n=2;n>=1;n--)
            {
                double lag=1-Out(t/(1+.38*n));
                double offset=n*energy*(10+lag*26+rhythm.Accent*7);
                Draw(dc,art,x+dir*offset,y+offset*.85,scale,accent,.46/n,tilt+dir*lag*9,2.4);
            }
            if(hot>first && t<.68)
            {
                var prior=layout[hot-first-1].Art;
                double u=Ease(t/.68);
                Draw(dc,prior,400-dir*210*u,153-100*u,Fit(prior.Width,prior.Height,565,134)*(1-.45*u),
                    Paper,1-u,-4-dir*u*16,2);
            }
            Draw(dc,art,x,y,scale,accent,.14+.86*Ease(t*3),tilt);
            double underline=Math.Min(585,art.Width*scale+24)*Out(t*1.45);
            dc.PushTransform(new RotateTransform(tilt,x,y));
            dc.DrawRectangle(Paper,null,new Rect(x-underline*.5,y+art.Height*scale*.5+9,underline,4));
            dc.Pop();
            if(layout.Count>1)
                Draw(dc,context,400,33-16*exit,Fit(context.Width,context.Height,656,24),Paper,.94);
        }

        void Cutout(DrawingContext dc)
        {
            double entering=Joined?1:Clamp((now-pageStart)/inTime);
            double tilt=energy*(-3.6+phase*5.5);
            dc.PushTransform(new RotateTransform(tilt,400,140));
            foreach(var p in layout)
            {
                double order=(p.Index-first)/(double)Math.Max(1,layout.Count-1);
                double f=Out((entering-order*.40)/.60);
                double dir=p.Y>140?-1:1;
                double x=p.X+dir*energy*(1-f)*145;
                double y=p.Y+dir*energy*exit*70;
                if(p.Index==hot)y-=rhythm.Accent*6;
                var accent=Accent(p.Index);
                double t=WordPhase();
                double wipe=p.Index<hot?1:p.Index==hot?Out(t*1.7):0;
                double h=Math.Min(105,p.Height+17+rhythm.Accent*8),w=p.Width+13;
                double u=p.Index==hot?1-Ease((t-.5)*2):0;
                if(p.Index==hot)
                {
                    double width=w*wipe;
                    dc.DrawRectangle(accent,null,new Rect(x-w/2,y-h/2,width,h));
                }
                // Once the shutter locks, draw the complete outline without slice seams.
                if(f==1 && (p.Index!=hot || wipe==1))
                {
                    Draw(dc,p.Art,x,y,p.Scale,p.Index==hot?Ink:p.Index<hot?accent:Paper);
                    continue;
                }
                // Horizontal shutters arrive from opposite sides, then lock together.
                for(int band=0;band<3;band++)
                {
                    double shift=(band==1?1:-1)*energy*dir*((1-f)*67+u*(1-wipe)*18);
                    double slice=(p.Height+14)/3;
                    dc.PushClip(new RectangleGeometry(new Rect(x-w/2-6,y-1.5*slice+band*slice,w+12,slice+.6)));
                    Draw(dc,p.Art,x+shift,y,p.Scale,p.Index<hot?accent:Paper,.14+.86*f);
                    if(p.Index==hot)
                    {
                        dc.PushClip(new RectangleGeometry(new Rect(x-w/2,y-h/2,w*wipe,h)));
                        Draw(dc,p.Art,x+shift,y,p.Scale,Ink);
                        dc.Pop();
                    }
                    dc.Pop();
                }
            }
            dc.Pop();
        }

        void Cascade(DrawingContext dc)
        {
            double enter=Joined?1:Clamp((now-pageStart)/inTime);
            double beat=Ease(WordPhase());
            double drift=phase*Math.PI*2;
            for(int i=0;i<layout.Count;i++)
            {
                var p=layout[i];
                double q=(i+.5)/layout.Count;
                double a=Out((enter-q*.60)/.40);
                double origin=(i%2==0?-1:1);
                double trail=(1-a)*energy;
                double arc=Math.Sin(q*4.1+drift);
                double focus=p.Index==hot?beat:p.Index==hot-1?1-beat:0;
                double wave=energy*(arc*(14+6*rhythm.Sway)-(20+10*rhythm.Accent)*focus);
                double x=p.X+(q-.5)*trail*210+Math.Sin(q*Math.PI)*energy*exit*68;
                double y=146+wave+origin*trail*122-45*exit;
                double roll=energy*(Math.Cos(q*4.1+drift)*5+origin*(1-a)*73-22*exit);
                double scale=p.Scale*(.5+.5*a)*(1+.065*focus*rhythm.Accent);
                Brush accent=Accent(p.Index);
                double alpha=.18+.82*Ease(a);
                if(trail>.03)Draw(dc,p.Art,x,y+origin*trail*32,scale,accent,alpha*.6,roll,1.6);
                Draw(dc,p.Art,x,y,scale,Paper,alpha,roll);
                if(focus>.001)
                {
                    Draw(dc,p.Art,x,y,scale,accent,alpha*focus,roll);
                    dc.PushOpacity(focus*.9);
                    dc.DrawRoundedRectangle(accent,null,new Rect(x-p.Width*.5,y+p.Height*.5+11,p.Width,3),1.5,1.5);
                    dc.Pop();
                }
            }
        }
    }
}
