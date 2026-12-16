using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;

namespace Lyricify
{
    internal sealed class MediaTrack
    {
        public string Title,Artist,Album;
        public long Duration,Position;
        public bool Playing;
        public string Id
        {
            get
            {
                using(var sha=SHA256.Create())
                {
                    var bytes=Encoding.UTF8.GetBytes(Title+"\n"+Artist+"\n"+Album+"\n"+(Duration/1000));
                    return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                }
            }
        }

        internal static long Estimate(long position,long duration,bool playing,DateTimeOffset updated,DateTimeOffset now)
        {
            long age=(long)(now-updated).TotalMilliseconds;
            if(playing && age>=0 && age<=duration)position+=age;
            return Math.Max(0,Math.Min(duration,position));
        }
    }

    internal class MediaClock
    {
        GlobalSystemMediaTransportControlsSessionManager manager;

        // Bridge Windows Runtime operations without a separate Windows SDK installation.
        static async Task<T> Wait<T>(IAsyncOperation<T> op)
        {
            var completion=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed=(o,state)=>{
                try {completion.TrySetResult(o.GetResults());}
                catch(Exception e){completion.TrySetException(e);}
            };
            if(await Task.WhenAny(completion.Task,Task.Delay(4500))!=completion.Task)
            {
                op.Cancel();
                throw new TimeoutException();
            }
            return await completion.Task;
        }

        internal static bool IsDesktopPlayer(string id)
        {
            return !string.IsNullOrEmpty(id) && (id.Equals("Spotify",StringComparison.OrdinalIgnoreCase)
                || id.Equals("Spotify.exe",StringComparison.OrdinalIgnoreCase)
                || id.EndsWith(@"\Spotify.exe",StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("SpotifyAB.SpotifyMusic_",StringComparison.OrdinalIgnoreCase));
        }

        internal virtual async Task<MediaTrack> Read()
        {
            try
            {
                if(manager==null) manager=await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var player=manager.GetSessions().Where(x=>IsDesktopPlayer(x.SourceAppUserModelId))
                    .OrderByDescending(x=>x.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    .FirstOrDefault();
                if(player==null)return null;
                var info=await Wait(player.TryGetMediaPropertiesAsync());
                if(info==null || string.IsNullOrWhiteSpace(info.Title) || string.IsNullOrWhiteSpace(info.Artist))return null;
                var timeline=player.GetTimelineProperties();
                bool playing=player.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                long duration=(long)(timeline.EndTime-timeline.StartTime).TotalMilliseconds;
                long raw=(long)(timeline.Position-timeline.StartTime).TotalMilliseconds;
                if(duration<=0 || duration>86400000 || raw<0)throw new InvalidOperationException("Waiting for a playback timeline from Spotify desktop.");
                return new MediaTrack {
                    Title=info.Title.Trim(), Artist=info.Artist.Trim(), Album=(info.AlbumTitle??"").Trim(),
                    Duration=duration,Playing=playing,
                    Position=MediaTrack.Estimate(raw,duration,playing,timeline.LastUpdatedTime,DateTimeOffset.UtcNow)
                };
            }
            catch {manager=null;throw;}
        }
    }
}
