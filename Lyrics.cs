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
    }

    internal sealed class Lyrics
    {
        static readonly Regex Stamp = new Regex(@"\[(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?\]");
        static readonly Regex Offset = new Regex(@"\[offset:\s*([+-]?\d{1,8})\]", RegexOptions.IgnoreCase);
        static readonly Regex WordTime = new Regex(@"<\d{1,4}:[0-5]\d(?:\.\d{1,3})?>");
        public readonly Cue[] Lines;

        public Lyrics(string lrc)
        {
            var entries = new List<Cue>();
            int offset;
            int.TryParse(Offset.Match(lrc).Groups[1].Value, out offset);
            foreach (string row in lrc.Split('\n'))
            {
                var stamps = Stamp.Matches(row);
                if (stamps.Count == 0) continue;
                var words = WordTime.Replace(Stamp.Replace(row, ""), "").Trim();
                foreach (Match m in stamps)
                {
                    int ms = int.Parse(m.Groups[3].Value.PadRight(3, '0'));
                    long time = int.Parse(m.Groups[1].Value) * 60000L + int.Parse(m.Groups[2].Value) * 1000 + ms;
                    entries.Add(new Cue { Time = time - offset, Text = words });
                    if (entries.Count > 20000) throw new FormatException("Too many timestamps.");
                }
            }
            if (!entries.Any(c => c.Text.Length > 0)) throw new FormatException("Choose an LRC file with lines like [00:04.50]Your text.");
            Lines = entries.GroupBy(c => c.Time).OrderBy(g => g.Key)
                .Select(g => new Cue { Time = g.Key, Text = string.Join("  /  ", g.Select(c => c.Text).Where(t => t.Length > 0).Distinct()) }).ToArray();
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
        long position;
        public long Duration = 45000;
        public bool Playing { get { return watch.IsRunning; } }
        public long Now { get { return Math.Min(Duration, position + watch.ElapsedMilliseconds); } }
        public void Set(long ms, bool play)
        {
            position = Math.Max(0, Math.Min(Duration, ms));
            watch.Reset();
            if (play) watch.Start();
        }
    }
}
