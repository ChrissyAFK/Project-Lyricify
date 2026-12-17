using System;
using System.Windows;
using System.Windows.Media;

namespace Lyricify
{
    internal sealed partial class KineticShot
    {
        internal long EdgeDuration(bool entering)
        {
            if(last-first<=1)return pageEnd-pageStart;
            return entering?cue.Start(first+1,lineEnd)-pageStart:pageEnd-cue.Start(last-1,lineEnd);
        }

        internal Point Focus
        {
            get
            {
                if(Scene==3 && hot>=first && hot<last)
                {
                    var p=layout[hot-first];
                    return new Point(p.X,p.Y);
                }
                if(Scene==4)
                {
                    double left=W,right=0;
                    foreach(var p in layout)if(p.Index==hot)
                    {
                        left=Math.Min(left,p.X-p.Width/2);
                        right=Math.Max(right,p.X+p.Width/2);
                    }
                    return new Point((left+right)*.5,140);
                }
                return new Point(400,Scene==2?154:140);
            }
        }

        // A fractional index moves through the words without starting a new timer.
        double Playhead()
        {
            if(hot==first)return first;
            double span=Math.Max(1,Math.Min(options.Pace,Math.Min((wordEnd-wordStart)*.76,380)));
            return hot-1+Ease((now-wordStart)/span);
        }

        void Tunnel(DrawingContext dc)
        {
            double head=Playhead();
            double entry=Joined?1:Out((now-pageStart)/inTime);
            double roll=energy*(3-6*phase);
            double wave=Math.Sin(phase*Math.PI);
            double focus=400+energy*16*Math.Sin(phase*2*Math.PI);
            // Words recede along a depth axis. Contours expand beyond the ink
            // as the camera passes the current foreground word.
            for(int i=last-1;i>=first;i--)
            {
                double d=i-head;
                if(d>2.5 || d< -1.05)continue;
                var art=layout[i-first].Art;
                double z=Math.Exp(-d*1.18);
                double scale=Fit(art.Width,art.Height,552,126)*z*(.53+.47*entry)*(.96+.06*wave);
                double y=146-103*Math.Min(1,Math.Max(0,d))+d*6;
                double x=focus+(i%2==0?1:-1)*Math.Min(1,Math.Abs(d))*energy*48;
                double visibility=d>=0?1-Ease(d/2.5):1-Ease(-d);
                double tilt=roll+d*energy*12;
                var accent=Accent(i);
                if(d<.54)
                {
                    double solid=1-Ease(Math.Abs(d)/.54);
                    for(int ring=3;ring>0;ring--)
                    {
                        double expansion=1+ring*(.095+.04*wave+.045*rhythm.Accent)*energy;
                        Draw(dc,art,x,y,scale*expansion,accent,solid*(.48-.11*ring),tilt,1.6);
                    }
                    Draw(dc,art,x,y,scale,accent,solid,tilt);
                }
                Draw(dc,art,x,y,scale,Paper,visibility*Ease(Math.Abs(d)/.42),tilt,2.1);
            }
            if(layout.Count>1)Draw(dc,context,400,253,Fit(context.Width,context.Height,650,21),Paper,.87);
        }

        void Reel(DrawingContext dc)
        {
            double head=Playhead();
            double entry=Joined?1:Out((now-pageStart)/inTime);
            dc.PushTransform(new RotateTransform(energy*(phase-.5)*4,400,140));
            // Project type wrapped around a horizontal cylinder.
            for(int i=first;i<last;i++)
            {
                double d=i-head;
                if(Math.Abs(d)>=1.67)continue;
                var art=layout[i-first].Art;
                double theta=d*.99;
                double depth=Math.Cos(theta);
                double z=1/(1+.65*(1-depth));
                double y=140+Math.Sin(theta)*132*z+(1-entry)*78;
                double scale=Fit(art.Width,art.Height,554,92)*z*(1+.062*rhythm.Accent*(1-Ease(Math.Abs(d))));
                double stretch=Math.Max(.06,depth);
                Draw(dc,art,400,y,scale,Paper,1-Ease(Math.Abs(d)/1.67),0,0,stretch);
                Draw(dc,art,400,y,scale,Accent(i),1-Ease(Math.Abs(d)),0,0,stretch);
            }
            double spread=energy*9*Math.Sin(phase*Math.PI)+rhythm.Accent*16;
            for(int side=-1;side<=1;side+=2)
            {
                double x=400+side*(316+spread);
                dc.DrawLine(new Pen(Accent(hot),4),new Point(x,112),new Point(x,168));
                dc.DrawLine(new Pen(Paper,3),new Point(x,140),new Point(x-side*20,140));
            }
            dc.Pop();
        }

        void Axis(DrawingContext dc)
        {
            double head=Playhead();
            double entry=Joined?1:Out((now-pageStart)/inTime);
            double centerX=400+energy*13*Math.Sin(phase*2*Math.PI);
            double centerY=150+energy*6*Math.Sin(phase*Math.PI);
            // Carry the preceding word into a vertical side caption while the next swings in.
            dc.PushTransform(new RotateTransform(energy*(-3+6*phase),400,140));
            for(int i=first;i<last;i++)
            {
                double d=i-head;
                double distance=Math.Abs(d);
                if(distance>=2)continue;
                var art=layout[i-first].Art;
                double u=Ease(distance);
                double turn=d<0?-1:1;
                double angle=turn*(90+rhythm.Sway*4)*u;
                double x=centerX+turn*(311*u+75*Math.Max(0,distance-1));
                double y=centerY-8*u+64*(1-entry);
                double normal=Fit(art.Width,art.Height,527,130);
                double small=Fit(art.Width,art.Height,175,47);
                double scale=(normal+(small-normal)*u)*(1-.33*Math.Sin(Math.PI*u))*(1+.04*rhythm.Accent*(1-u));
                double alpha=1-Ease(distance-1);
                Draw(dc,art,x,y,scale,Paper,alpha*(1-.34*u),angle);
                Draw(dc,art,x,y,scale,Accent(i),alpha*(1-u),angle);
            }
            double track=552;
            double progress=(head-first+1)/layout.Count;
            dc.DrawRectangle(Paper,null,new Rect(centerX-track/2,234,track,2));
            dc.DrawRectangle(Accent(hot),null,new Rect(centerX-track/2,230,track*progress,8));
            if(layout.Count>1)Draw(dc,context,centerX,42,Fit(context.Width,context.Height,550,23),Paper,.93);
            dc.Pop();
        }
    }
}
