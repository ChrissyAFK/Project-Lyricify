using System;
using System.Windows;
using System.Windows.Media;

namespace Lyricify
{
    // Playback time selects the lyric. The optional beat grid biases camera timing
    // without moving either lyric boundary.
    internal sealed class KineticStage : FrameworkElement
    {
        KineticShot current=new KineticShot(), adjacent=new KineticShot();
        KineticShot outgoing,incoming;
        Settings options;
        Brush backing;
        Rhythm rhythm;
        long lockedBoundary=long.MinValue;
        double timingBias,speed;
        internal double BeatOffset {get{return timingBias;}}
        internal double CameraZoom {get{return 1+.063*rhythm.Accent+.013*rhythm.Sway;}}
        internal int Scene {get{return current.Scene;}}
        internal int ActiveWord {get{return current.ActiveWord;}}
        internal int FirstWord {get{return current.FirstWord;}}
        internal int LastWord {get{return current.LastWord;}}
        internal int ShapeCount {get{return current.ShapeCount;}}
        internal int Move {get;private set;}
        internal double Travel {get;private set;}

        public KineticStage()
        {
            IsHitTestVisible=false;
            ClipToBounds=true;
        }

        public void Configure(Settings s,Brush color)
        {
            options=s;
            var b=new SolidColorBrush(Color.FromArgb((byte)(s.Opacity*2.55),9,9,22));
            b.Freeze();backing=b;
            current.Configure(s,color);adjacent.Configure(s,color);
            lockedBoundary=long.MinValue;rhythm=new Rhythm();
            outgoing=incoming=null;
            InvalidateVisual();
        }

        public void Recolor(Settings s,Brush color)
        {
            current.Recolor(s,color);adjacent.Recolor(s,color);InvalidateVisual();
        }

        internal void Seek(Lyrics lyrics,long ms,long duration,Rhythm signal=default(Rhythm))
        {
            if(options==null)return;
            rhythm=options.Kinetic==1?signal:new Rhythm();
            current.React(rhythm);adjacent.React(rhythm);
            int index=lyrics.At(ms);
            var line=index<0?null:lyrics.Lines[index];
            Move=0;Travel=0;outgoing=incoming=null;
            if(line==null || line.Words.Length==0)
            {
                lockedBoundary=long.MinValue;
                if(current.Scene!=0){current.Reset();adjacent.Reset();InvalidateVisual();}
                return;
            }
            if(!current.Contains(line,ms) && adjacent.Contains(line,ms))
            {
                var swap=adjacent;adjacent=current;current=swap;
            }
            current.Seek(lyrics,ms,duration);
            if(options.Kinetic==1 && current.ActiveWord>=0)
            {
                // Each half is bounded independently by its own page and by the
                // sung word at the cut. Short cues can never overlap two moves.
                double half=options.TravelTime*.5;
                if(current.Joined && ms-current.Start<Window(current,true,half))
                {
                    adjacent.Seek(lyrics,current.Start-1,duration);
                    Connect(adjacent,current,ms,half);
                }
                else if(current.Continues && current.End-ms<=Window(current,false,half))
                {
                    adjacent.Seek(lyrics,current.End,duration);
                    Connect(current,adjacent,ms,half);
                }
            }
            if(Move==0)lockedBoundary=long.MinValue;
            InvalidateVisual();
        }

        static double Window(KineticShot shot,bool entering,double half)
        {
            return Math.Min(half,Math.Min((shot.End-shot.Start)*.35,shot.EdgeDuration(entering)*.68));
        }

        void Connect(KineticShot a,KineticShot b,long ms,double half)
        {
            if(a.ActiveWord<0 || b.ActiveWord<0 || a.End!=b.Start)return;
            double radius=Math.Min(Window(a,false,half),Window(b,true,half));
            if(radius<1 || Math.Abs(ms-b.Start)>radius)return;
            outgoing=a;incoming=b;
            Move=options.Camera==0?1+a.Number%3:options.Camera;
            // Lock once per crossing. Changes to the detected tempo mid-move
            // cannot send the camera backwards or change lyric timestamps.
            if(lockedBoundary!=b.Start)
            {
                lockedBoundary=b.Start;
                double limit=Math.Min(110,radius*.32);
                double nearest=rhythm.Nearest(b.Start-ms);
                timingBias=Math.Max(-limit,Math.Min(limit,nearest))*rhythm.Confidence*Math.Min(1,rhythm.Amount);
                speed=Math.Min(1,rhythm.Drive);
            }
            double x=(ms-b.Start)/radius;
            double offset=timingBias/radius;
            double t=.5+.5*(x-offset)/(1-x*offset);
            double smooth=t*t*(3-2*t);
            Travel=smooth+(Lettering.Ease(t)-smooth)*speed;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if(current.ActiveWord<0 || current.Scene==0 || ActualWidth<=0 || ActualHeight<=0)return;
            double fit=Math.Min(ActualWidth/KineticShot.W,ActualHeight/KineticShot.H);
            dc.PushTransform(new TranslateTransform((ActualWidth-KineticShot.W*fit)/2,(ActualHeight-KineticShot.H*fit)/2));
            dc.PushTransform(new ScaleTransform(fit,fit));
            if(options.KineticBacking)dc.DrawRoundedRectangle(backing,null,new Rect(6,9,788,262),26,26);
            if(rhythm.Amount>0)
            {
                var camera=Matrix.Identity;
                camera.ScaleAt(CameraZoom,CameraZoom,400,140);
                camera.RotateAt(rhythm.Sway*1.45,400,140);
                camera.Translate(4*rhythm.Sway,-4.5*rhythm.Accent);
                dc.PushTransform(new MatrixTransform(camera));
            }
            if(Move==0)current.DrawScene(dc);
            else
            {
                double t=Travel;
                double bend=Math.Sin(Math.PI*t);
                double dir=(outgoing.Number&1)==0?1:-1;
                double power=options.Energy/100.0*(1+.25*rhythm.Drive+.16*rhythm.Accent);
                if(Move==1)
                {
                    // The next type plane approaches from behind the current word.
                    // Zoom about its ink, then pass the departing strokes at the edges.
                    var pivot=outgoing.Focus;
                    double depth=1.7+.75*power+.18*rhythm.Accent;
                    double near=Math.Exp(depth*t),far=Math.Exp(depth*(t-1));
                    double roll=dir*power*bend*10;
                    double x=(400-pivot.X)*(near-1);
                    double y=(140-pivot.Y)*(near-1);
                    Layer(dc,outgoing,x,y,near,roll,1-Lettering.Ease((t-.18)/.56));
                    Layer(dc,incoming,dir*(1-t)*38,0,far,roll,Lettering.Ease(t/.51));
                }
                else if(Move==2)
                {
                    double scale=1-.31*bend;
                    double roll=dir*power*9*bend;
                    double lift=power*32*Math.Sin(2*Math.PI*t);
                    Layer(dc,outgoing,-dir*690*t*scale,lift-35*t,scale,roll,1-Lettering.Ease((t-.62)/.38));
                    Layer(dc,incoming,dir*690*(1-t)*scale,lift+35*(1-t),scale,roll,Lettering.Ease(t/.38));
                }
                else
                {
                    // Rotate around a shared point below the words, like a page
                    // of type fixed to the rim of a wheel.
                    double scale=1-(.55-.055*rhythm.Accent)*bend;
                    Turn(dc,outgoing,dir*t,scale,1-Lettering.Ease((t-.52)/.48));
                    Turn(dc,incoming,dir*(t-1),scale,Lettering.Ease(t/.48));
                }
            }
            if(rhythm.Amount>0)dc.Pop();
            dc.Pop();dc.Pop();
        }

        static void Turn(DrawingContext dc,KineticShot shot,double step,double scale,double opacity)
        {
            double a=step*Math.PI*.5;
            Layer(dc,shot,-Math.Sin(a)*280,(1-Math.Cos(a))*45,scale,-step*90,opacity);
        }

        static void Layer(DrawingContext dc,KineticShot shot,double x,double y,double scale,double angle,double opacity)
        {
            if(opacity<.001)return;
            var transform=Matrix.Identity;
            transform.Translate(-400,-140);
            transform.Scale(scale,scale);
            transform.Rotate(angle);
            transform.Translate(400+x,140+y);
            dc.PushTransform(new MatrixTransform(transform));
            dc.PushOpacity(opacity);shot.DrawScene(dc);
            dc.Pop();dc.Pop();
        }
    }
}
