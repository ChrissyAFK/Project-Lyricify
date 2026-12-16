using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Lyricify
{
    internal sealed class LiveSession : IDisposable
    {
        internal readonly MediaClock Media;
        internal readonly LrcLookup Library;
        internal CancellationTokenSource Request;
        internal MediaTrack Track;
        public LiveSession(MediaClock media,LrcLookup library){Media=media;Library=library;}
        internal void Cancel()
        {
            if(Request!=null){Request.Cancel();Request.Dispose();Request=null;}
        }
        public void Dispose(){Cancel();Library.Dispose();}
    }

    internal partial class Studio
    {
        internal const string AppFolder="LyricifyLive", AppTitle="Lyricify Live", SourceName="Windows media";
        const string ConnectText="Enable live lyrics", TrackButton="Retry lyrics";
        const string Intro="Silent demo   ·   Enable live lyrics to follow Spotify desktop";
        const bool signingIn=false;
        LiveSession session;

        void RestoreSource()
        {
            connect.ToolTip="Follow Spotify desktop through Windows and look up timed lyrics on LRCLIB.";
            open.ToolTip="Search LRCLIB for this version again. Local lyrics take priority.";
        }

        void ManageSource()
        {
            if(session!=null)
            {
                session.Dispose();session=null;polling=false;
                connect.Content=ConnectText;
                Demo();return;
            }
            var dialog=new Window { Owner=this,Title="Live lyrics",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=465,Background=panel,Foreground=ink,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize };
            var body=new StackPanel { Margin=new Thickness(26) };
            body.Children.Add(Label("Follow Spotify desktop",22,ink,true));
            var text=Label("Lyricify Live reads the Spotify desktop track and playback clock from Windows. For each new song, it sends the title and artist to LRCLIB to find timed lyrics.\n\nNo audio, account token or screen data is sent. Matches stay in memory until you stop. Imported lyrics take priority.",14,soft);
            text.TextWrapping=TextWrapping.Wrap;text.LineHeight=21;text.Margin=new Thickness(0,12,0,14);
            body.Children.Add(text);
            var ok=Btn("Start live lyrics",()=>dialog.DialogResult=true,accent);ok.Foreground=dark;
            body.Children.Add(Pair(Btn("Cancel",dialog.Close),ok,48));
            dialog.Content=body;
            if(dialog.ShowDialog()==true)StartLive(new LiveSession(new MediaClock(),new LrcLookup()));
        }

        internal void StartLive(LiveSession sourceSession)
        {
            session=sourceSession;
            connect.Content="Stop live lyrics";
            trackId="";MatchLyrics();
            title="Waiting for Spotify";artist="Open the desktop app and play a song";
            clock.Duration=0;clock.Set(0,false);
            status.Text="Listening for the Windows playback clock…";
            nextRead=DateTime.MinValue;
            Render();
        }

        partial void LocalLyricsCleared()
        {
            if(session!=null && session.Track!=null)Search(session,false);
        }

        void OpenTrack()
        {
            if(session==null || session.Track==null)return;
            if(currentLrc!=""){status.Text="Local lyrics have priority. Remove the local copy to search.";return;}
            Search(session,true);
        }

        async void Search(LiveSession current,bool refresh)
        {
            current.Cancel();
            var request=current.Request=new CancellationTokenSource();
            var token=request.Token;
            var track=current.Track;
            source.Text="Finding lyrics…";hint.Text="Checking LRCLIB for this version";
            try
            {
                var result=await current.Library.Find(track,token,refresh);
                if(closing || token.IsCancellationRequested || session!=current || track.Id!=trackId || currentLrc!="")return;
                lyrics=result;
                source.Text=result==null?"No timed match":"Live lyrics  ·  LRCLIB";
                hint.Text=result==null?"Try again or import an LRC file":result.Lines.Length+" timed lines  ·  Following playback";
                Render();
            }
            catch(Exception e)
            {
                if(closing || token.IsCancellationRequested || session!=current || currentLrc!="")return;
                source.Text="Lookup unavailable";
                hint.Text=e.Message.StartsWith("LRCLIB")?e.Message:"Check connection and retry lyrics";
            }
        }

        internal void Follow(MediaTrack track)
        {
            var current=session;
            string id=track==null?"":track.Id;
            bool changed=trackId!=id;
            current.Track=track;
            if(changed)
            {
                current.Cancel();
                trackId=id;MatchLyrics();
            }
            if(track==null)
            {
                title="Waiting for Spotify";artist="Open the desktop app and play a song";
                clock.Duration=0;clock.Set(0,false);
                status.Text="Live lyrics on   ·   Waiting for a Spotify desktop track";
            }
            else
            {
                title=track.Title;artist=track.Artist;
                clock.Duration=track.Duration;
                if(changed || track.Playing!=clock.Playing || Math.Abs(track.Position-clock.Now)>160)
                    clock.Set(track.Position,track.Playing);
                status.Text="Windows media   ·   "+(track.Playing?"Playing":"Paused")+"   ·   Spotify desktop";
                if(changed && lyrics==null)Search(current,false);
            }
            Render();
        }

        async void Poll()
        {
            var current=session;
            polling=true;
            int interval=450;
            try
            {
                var track=await Task.Run(()=>current.Media.Read());
                if(closing || session!=current)return;
                Follow(track);
                if(track==null)interval=1200;
            }
            catch(Exception e)
            {
                if(closing || session!=current)return;
                Follow(null);
                status.Text=e is UnauthorizedAccessException?"Windows media access denied. Check media session permissions.":
                    e.Message.StartsWith("Waiting for a playback")?e.Message:"Windows media unavailable. Retrying…";
                interval=1800;
            }
            finally
            {
                if(current==session){polling=false;nextRead=DateTime.UtcNow.AddMilliseconds(interval);}
            }
        }
    }
}
