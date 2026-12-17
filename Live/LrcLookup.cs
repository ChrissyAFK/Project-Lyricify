using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Lyricify
{
    internal sealed class LrcLookup : IDisposable
    {
        internal sealed class Entry
        {
            public string artistName {get;set;}
            public string trackName {get;set;}
            public string albumName {get;set;}
            public string syncedLyrics {get;set;}
            public double duration {get;set;}
            public bool instrumental {get;set;}
        }
        readonly HttpClient http;
        readonly Dictionary<string,Lyrics> recent=new Dictionary<string,Lyrics>();
        DateTime limited;
        public LrcLookup(HttpMessageHandler handler=null)
        {
            http=new HttpClient(handler??new HttpClientHandler {AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip});
            http.Timeout=TimeSpan.FromSeconds(10);
            http.MaxResponseContentBufferSize=4*1024*1024;
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LyricifyLive/"+Release.Version+" (+https://github.com/ChrissyAFK/Project-Lyricify)");
        }

        static string Key(string s)
        {
            return Regex.Replace((s??"").Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        }
        static string Primary(string artist)
        {
            return Regex.Split(artist??"",@", |; | feat\.? | ft\.? | & | • ",RegexOptions.IgnoreCase)[0].Trim();
        }
        static string BaseTitle(string s)
        {
            return Regex.Replace(s??"", @"\s*[\[(](?:feat\.?|ft\.?|featuring)\s+.*?[\])]","",RegexOptions.IgnoreCase).Trim();
        }

        internal static Lyrics Best(MediaTrack track,IEnumerable<Entry> rows)
        {
            string artist=Key(track.Artist), main=Key(Primary(track.Artist)), title=Key(BaseTitle(track.Title));
            if(main=="" || title=="")return null;
            var ranked=rows.Where(x=>x!=null && !x.instrumental && !string.IsNullOrWhiteSpace(x.syncedLyrics)
                && x.syncedLyrics.Length<=1024*1024 && Math.Abs(x.duration-track.Duration/1000.0)<=2.5
                && Key(BaseTitle(x.trackName))==title && (Key(x.artistName)==artist || Key(Primary(x.artistName))==main))
                .OrderByDescending(x=>Key(x.artistName)==artist)
                .ThenByDescending(x=>Key(x.trackName)==Key(track.Title))
                .ThenByDescending(x=>Key(x.albumName)==Key(track.Album))
                .ThenBy(x=>Math.Abs(x.duration-track.Duration/1000.0));
            foreach(var row in ranked)
            {
                try
                {
                    var parsed=new Lyrics(row.syncedLyrics);
                    if(parsed.Lines.Any(c=>c.Text.Length>0 && c.Time<track.Duration))return parsed;
                }
                catch(FormatException){}
            }
            return null;
        }

        public async Task<Lyrics> Find(MediaTrack track,CancellationToken cancel,bool refresh=false)
        {
            string id=track.Id;
            Lyrics cached;
            lock(recent)
            {
                if(!refresh && recent.TryGetValue(id,out cached))return cached;
            }
            var searches=new[] {new[]{track.Title,track.Artist},new[]{BaseTitle(track.Title),Primary(track.Artist)}};
            string last="";
            foreach(var pair in searches)
            {
                cancel.ThrowIfCancellationRequested();
                string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(pair[0])+"&artist_name="+Uri.EscapeDataString(pair[1]);
                if(url==last)continue;
                last=url;
                if(DateTime.UtcNow<limited)throw new InvalidOperationException("LRCLIB busy. Retry later.");
                using(var res=await http.GetAsync(url,cancel).ConfigureAwait(false))
                {
                    if(res.StatusCode==HttpStatusCode.NotFound)continue;
                    if((int)res.StatusCode==429)
                    {
                        var h=res.Headers.RetryAfter;
                        limited=DateTime.UtcNow.Add(h!=null && h.Delta.HasValue?h.Delta.Value:TimeSpan.FromMinutes(1));
                        throw new InvalidOperationException("LRCLIB busy. Retry later.");
                    }
                    res.EnsureSuccessStatusCode();
                    var json=new JavaScriptSerializer {MaxJsonLength=4*1024*1024};
                    var rows=json.Deserialize<Entry[]>(await res.Content.ReadAsStringAsync().ConfigureAwait(false));
                    cancel.ThrowIfCancellationRequested();
                    var found=Best(track,rows??new Entry[0]);
                    if(found!=null)
                    {
                        lock(recent)
                        {
                            cancel.ThrowIfCancellationRequested();
                            if(recent.Count>=24)recent.Remove(recent.Keys.First());
                            recent[id]=found;
                        }
                        return found;
                    }
                }
            }
            return null;
        }

        public void Dispose(){http.Dispose();}
    }
}
