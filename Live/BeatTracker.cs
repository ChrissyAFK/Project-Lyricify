using System;
using System.Collections.Generic;

namespace Lyricify
{
    // Analyze changes in the app volume meter. No PCM samples are requested.
    internal sealed class BeatTracker
    {
        struct Attack {public long At;public double Weight;}
        readonly List<Attack> hits=new List<Attack>();
        long last=-1,attack=-10000,sound=-10000;
        double previous,ceiling=.02,riseMean,level,impact,period,anchor,confidence;
        static double Unit(double x){return Math.Max(0,Math.Min(1,x));}

        internal void Sample(long time,double peak)
        {
            if(time<=last || double.IsNaN(peak))return;
            peak=Unit(peak);
            double elapsed=last<0?15:Math.Min(200,time-last);
            last=time;
            if(peak>.0005)sound=time;
            ceiling=Math.Max(peak,ceiling*Math.Exp(-elapsed/11000));
            double normalized=peak/Math.Max(.012,ceiling);
            double target=Math.Sqrt(peak)*.48+normalized*normalized*.52*Unit(Math.Sqrt(peak/.20));
            level+=(target-level)*(1-Math.Exp(-elapsed/(target>level?115:510)));
            if(time-sound>450)
            {
                hits.Clear();period=confidence=riseMean=0;attack=-10000;
            }
            // Decay even while the meter repeats the same value. Sustained notes
            // and sparse beats must not inflate the threshold for the next attack.
            riseMean*=Math.Exp(-elapsed/680);
            if(peak==previous)return;
            double rise=Math.Max(0,peak-previous)/Math.Max(.012,ceiling);
            previous=peak;
            double threshold=Math.Max(.032,riseMean*1.8);
            riseMean+=rise*.045;
            if(peak<.002 || rise<threshold || time-attack<135)return;
            impact=Unit(.24+.76*(rise-threshold)/Math.Max(.10,threshold*2));
            attack=time;
            hits.Add(new Attack{At=time,Weight=impact});
            while(hits.Count>0 && time-hits[0].At>6900)hits.RemoveAt(0);
            if(hits.Count>=4)Estimate(time);
        }

        void Estimate(long now)
        {
            // Evaluate candidate beat spacings against recent attacks. A direct
            // neighboring beat scores more than coincidental matches several beats apart.
            double best=0,bestPeriod=0,bestAnchor=0,weight=0;
            foreach(var hit in hits)weight+=hit.Weight;
            for(int lag=325;lag<=860;lag+=5)
            {
                double score=0,near=0;
                for(int i=1;i<hits.Count;i++)
                for(int j=i-1;j>=0;j--)
                {
                    long delta=hits[i].At-hits[j].At;
                    if(delta>lag*5+55)break;
                    int beats=(int)Math.Round(delta/(double)lag);
                    if(beats<1)continue;
                    double error=Math.Abs(delta-lag*beats);
                    if(error>55)continue;
                    double match=hits[i].Weight*hits[j].Weight*(1-error*error/3025.0);
                    if(beats==1)near+=match;
                    score+=match/beats;
                }
                if(near<.35)continue;
                if(period>0 && Math.Abs(lag-period)<24)score*=1.1;
                if(score<=best)continue;
                // Locate the phase of the strongest cluster, ignoring off-beat accents.
                double strongest=0,origin=0;
                for(int i=hits.Count-1;i>=0;i--)
                {
                    double sum=0,correction=0;
                    foreach(var h in hits)
                    {
                        double d=h.At-hits[i].At;
                        d-=lag*Math.Round(d/lag);
                        double w=h.Weight*Unit(1-Math.Abs(d)/74);
                        sum+=w;correction+=d*w;
                    }
                    if(sum>strongest){strongest=sum;origin=hits[i].At+correction/sum;}
                }
                if(strongest<weight*.32)continue;
                best=score;bestPeriod=lag;bestAnchor=origin;
            }
            if(bestPeriod==0 || best/weight<.24){confidence*=.68;return;}
            if(period>0 && Math.Abs(bestPeriod-period)<32)
            {
                double predicted=anchor+Math.Round((now-anchor)/period)*period;
                double observed=bestAnchor+Math.Round((predicted-bestAnchor)/bestPeriod)*bestPeriod;
                anchor=predicted+(observed-predicted)*.27;
                period+=(bestPeriod-period)*.25;
            }
            else {period=bestPeriod;anchor=bestAnchor;}
            confidence=Unit(best/weight);
        }

        internal Rhythm Read(long time)
        {
            if(time-sound>440 || last<0 || time-last>500)return new Rhythm();
            double gate=Unit((440-(time-sound))/320.0);
            double trust=confidence*Unit((1850-(time-attack))/1000.0);
            var signal=Rhythm.Grid(time,anchor,trust>.32?period:0,level,1);
            signal.Confidence=trust;
            signal.Amount=1;signal.Level=Unit(level)*gate;
            double transient=Rhythm.Pulse(time-attack)*impact;
            if(signal.Period>0)
            {
                // Keep syncopation, but let the strongest repeating accents lead.
                double error=Math.Abs(signal.Nearest(attack-time));
                transient*=1-.65*trust*Unit((error-45)/75);
            }
            signal.Hit=gate*Math.Max(transient,signal.Hit*trust*.85);
            return signal;
        }
    }
}
