using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace Lyricify
{
    internal sealed class Cue
    {
        public long Time;
        public string Text;
        public Word[] Words;
        public bool Timed;
        public Script Script;
        public int PhraseNumber;

        internal int WordAt(long ms,long end,out long start)
        {
            start=Time;
            if(Words.Length==0)return -1;
            int lo=0,hi=Words.Length;
            while(lo<hi)
            {
                int mid=(lo+hi)/2;
                if(Start(mid,end)<=ms)lo=mid+1;
                else hi=mid;
            }
            if(lo>0)start=Start(lo-1,end);
            return lo-1;
        }

        internal long Start(int i,long end)
        {
            var w=Words[i];
            var last=w.End??end;
            return w.Anchor+(long)(Math.Max(0,last-w.Anchor)*w.Fraction);
        }
    }

    internal sealed class Word
    {
        public string Text;
        public bool Space;
        public long Anchor;
        public long? End;
        public double Fraction;
    }

    internal sealed class Lyrics
    {
        static readonly Regex Stamp = new Regex(@"\[(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?\]");
        static readonly Regex Offset = new Regex(@"\[offset:\s*([+-]?\d{1,8})\]", RegexOptions.IgnoreCase);
        static readonly Regex WordTime = new Regex(@"<(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?>");
        public readonly Cue[] Lines;

        static long Millis(Match m)
        {
            return int.Parse(m.Groups[1].Value)*60000L+int.Parse(m.Groups[2].Value)*1000+
                int.Parse(m.Groups[3].Value.PadRight(3,'0'));
        }

        static Cue ParseCue(string raw,long first,long time)
        {
            var cue=new Cue {Time=time,Text=WordTime.Replace(raw,"").Trim()};
            var pieces=new List<Word>();
            int from=0;
            bool pendingSpace=false;
            long anchor=time;
            var marks=WordTime.Matches(raw);
            for(int i=0;i<=marks.Count;i++)
            {
                Match mark=i<marks.Count?marks[i]:null;
                long? until=mark==null?(long?)null:Math.Max(anchor,time+Millis(mark)-first);
                string part=raw.Substring(from,(mark==null?raw.Length:mark.Index)-from);
                int index=pieces.Count;
                double weight=0;
                foreach(var token in EastAsian.Split(part,marks.Count>0))
                {
                    token.Space|=pendingSpace && pieces.Count==index;
                    token.Anchor=anchor;token.End=until;token.Fraction=weight;
                    pieces.Add(token);
                    weight+=Math.Sqrt(Math.Min(16,token.Text.Length));
                }
                for(int k=index;k<pieces.Count;k++)pieces[k].Fraction/=weight;
                if(part.Length>0)pendingSpace=char.IsWhiteSpace(part[part.Length-1]);
                if(mark!=null)
                {
                    from=mark.Index+mark.Length;
                    anchor=until.Value;
                    cue.Timed=true;
                }
            }
            cue.Words=pieces.ToArray();
            return cue;
        }

        public Lyrics(string lrc)
        {
            var entries = new List<Cue>();
            int offset;
            int.TryParse(Offset.Match(lrc).Groups[1].Value, out offset);
            long expanded=0;
            foreach (string row in lrc.Split('\n'))
            {
                var stamps = Stamp.Matches(row);
                if (stamps.Count == 0) continue;
                var words = Stamp.Replace(row, "").Trim();
                expanded+=(long)words.Length*stamps.Count;
                if(expanded>2000000)throw new FormatException("Too much repeated lyric text.");
                foreach (Match m in stamps)
                {
                    entries.Add(ParseCue(words,Millis(stamps[0]),Millis(m)-offset));
                    if (entries.Count > 20000) throw new FormatException("Too many timestamps.");
                }
            }
            if (!entries.Any(c => c.Text.Length > 0)) throw new FormatException("Choose an LRC file with lines like [00:04.50]Your text.");
            Lines = entries.GroupBy(c => c.Time).OrderBy(g => g.Key)
                .Select(g => {
                    var lines=g.Where(c=>c.Text.Length>0).GroupBy(c=>c.Text).Select(a=>a.First()).ToArray();
                    if(lines.Length<=1)return lines.FirstOrDefault()??g.First();
                    return ParseCue(string.Join("  /  ",lines.Select(c=>c.Text)),g.Key,g.Key);
                }).ToArray();
            int phrase=0;
            foreach(var cue in Lines)if(cue.Words.Length>0)cue.PhraseNumber=phrase++;
            var context=EastAsian.Context(Lines);
            if(context!=Script.Other)
                foreach(var cue in Lines)
                    if(cue.Script!=Script.Other && cue.Script!=Script.Japanese)
                        cue.Script=EastAsian.Detect(cue.Text,context);
        }

        public int At(long ms)
        {
            int lo = 0, hi = Lines.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Lines[mid].Time <= ms) lo = mid + 1;
                else hi = mid;
            }
            return lo - 1;
        }

        public string Line(int i) { return i >= 0 && i < Lines.Length ? Lines[i].Text : ""; }
        public Script Language(int i) { return i>=0 && i<Lines.Length?Lines[i].Script:Script.Other; }

        public const string Demo = @"[00:00.00]The city fades behind us
[00:05.00]We run into the afterglow
[00:10.00]Beyond the last streetlight
[00:15.00]The river turns to gold
[00:20.00]Your shadow on the ridgeline
[00:25.00]My jacket on your shoulders
[00:30.00]We count the falling stars
[00:35.00]Until the sky gets lighter
[00:40.00]And all the roads lead home";
    }

    internal sealed class Timeline
    {
        readonly Stopwatch watch = new Stopwatch();
        long position,correction;
        public long Duration = 45000;
        public bool Playing { get { return watch.IsRunning; } }
        public long Now { get { return Math.Min(Duration, Interpolate(position,watch.ElapsedMilliseconds,correction)); } }

        internal static long Interpolate(long origin,long elapsed,long drift)
        {
            // Correct network jitter over the next second without reversing the clock.
            return origin+elapsed+drift*Math.Min(1000,elapsed)/1000;
        }

        public void Follow(long target,bool playing,bool changed)
        {
            long local=Now;
            long delta=target-local;
            if(changed || !playing || !Playing || Math.Abs(delta)>300 || local>=Duration)
            {
                Set(target,playing);
                return;
            }
            position=local;
            correction=Math.Abs(delta)<16?0:delta;
            watch.Restart();
        }

        public void Set(long ms, bool play)
        {
            correction=0;
            position = Math.Max(0, Math.Min(Duration, ms));
            watch.Reset();
            if (play) watch.Start();
        }
    }
}
