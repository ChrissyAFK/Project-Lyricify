using System;
using System.Collections.Generic;

namespace Lyricify
{
    // The renderer only consumes unitless motion controls and a local beat grid.
    internal struct Rhythm
    {
        public double Hit,Level,Period,Phase,Confidence,Amount;
        public double Accent {get{return Hit*(.35+.65*Level)*Amount;}}
        public double Drive {get{return Level*Amount;}}
        public double Sway {get{return Period>0?Math.Sin(2*Math.PI*Phase)*Confidence*Drive:0;}}
        public int Bpm {get{return Period>0?(int)Math.Round(60000/Period):0;}}

        internal static double Pulse(double age)
        {
            if(age<0 || age>=280)return 0;
            return age<32?Lettering.Ease(age/32):Math.Pow(1-(age-32)/248,2.4);
        }

        internal static Rhythm Grid(double ms,double anchor,double period,double intensity,double strength)
        {
            if(period<=0)return new Rhythm();
            double cycle=(ms-anchor)/period;
            double phase=cycle-Math.Floor(cycle);
            return new Rhythm {Phase=phase,Period=period,Confidence=1,Level=intensity,Amount=strength,
                Hit=Pulse((phase*period+32)%period)};
        }

        // Distance from a lyric boundary to its closest predicted beat, in ms.
        internal double Nearest(double delta)
        {
            if(Period<=0)return 0;
            double cycles=Phase+delta/Period;
            return (Math.Round(cycles)-cycles)*Period;
        }
    }

    internal sealed class Taps
    {
        readonly Queue<long> marks=new Queue<long>();
        public long Anchor {get;private set;}
        public int Count {get{return marks.Count;}}
        public void Clear(){marks.Clear();Anchor=0;}
        public int Add(long time)
        {
            if(marks.Count>0)
            {
                long interval=time-Anchor;
                if(interval>1100 || interval<=0)Clear();
                else if(interval<260)return 0;
            }
            marks.Enqueue(time);
            if(marks.Count>8)marks.Dequeue();
            Anchor=time;
            if(marks.Count<2)return 0;
            return Math.Max(60,Math.Min(200,(int)Math.Round(60000.0*(marks.Count-1)/(time-marks.Peek()))));
        }
    }

    internal interface IBeatSource : IDisposable
    {
        void Enable(bool running,bool reset);
        Rhythm Read();
        string Status {get;}
    }
}
