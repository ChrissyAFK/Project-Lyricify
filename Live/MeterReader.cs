using System;
using System.Diagnostics;
using System.Threading;

namespace Lyricify
{
    internal partial class Studio
    {
        partial void AttachMeter(ref IBeatSource source){source=new MeterReader();}
    }

    internal sealed class MeterReader : IBeatSource
    {
        readonly object gate=new object();
        readonly AutoResetEvent wake=new AutoResetEvent(false);
        readonly Stopwatch clock=Stopwatch.StartNew();
        BeatTracker tracker=new BeatTracker();
        Thread thread;
        volatile bool enabled,closed;
        volatile string status="Idle";
        public string Status {get{return status;}}

        public void Enable(bool running,bool reset)
        {
            if(closed || (enabled==running && !reset))return;
            lock(gate)
            {
                enabled=running;
                tracker=new BeatTracker();
                if(enabled && thread==null)
                {
                    thread=new Thread(Work){IsBackground=true,Name="Lyricify session meter"};
                    thread.SetApartmentState(ApartmentState.MTA);
                    thread.Start();
                }
                wake.Set();
            }
        }

        public Rhythm Read()
        {
            lock(gate)return tracker.Read(clock.ElapsedMilliseconds);
        }

        void Work()
        {
            using(var meter=new SessionMeter())
            {
                long nextScan=0;
                while(!closed)
                {
                    if(!enabled)
                    {
                        meter.Dispose();status="Idle";nextScan=0;
                        wake.WaitOne();continue;
                    }
                    try
                    {
                        long now=clock.ElapsedMilliseconds;
                        if(now>=nextScan)
                        {
                            int count=meter.Open();
                            status=count>0?"Following levels":"Waiting for Spotify output";
                            nextScan=now+(count>0?4500:1200);
                        }
                        double peak=meter.Level();
                        lock(gate)if(enabled)tracker.Sample(clock.ElapsedMilliseconds,peak);
                        wake.WaitOne(12);
                    }
                    catch(Exception)
                    {
                        status="Meter unavailable";
                        meter.Dispose();nextScan=0;
                        wake.WaitOne(1600);
                    }
                }
            }
        }

        public void Dispose()
        {
            closed=true;enabled=false;wake.Set();
            if(thread==null || thread.Join(400))wake.Dispose();
        }
    }
}
