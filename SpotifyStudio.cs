using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Markup;
using System.Reflection;
using System.Web.Script.Serialization;
using Screen=System.Windows.Forms.Screen;

namespace Lyricify
{
    internal partial class Studio
    {
        internal const string AppFolder="Lyricify", AppTitle="Lyricify", SourceName="Spotify";
        const string ConnectText="Connect Spotify", TrackButton="Open in Spotify ↗";
        const string Intro="Preview mode   ·   Connect Spotify to follow a track";
        string tokenFile;
        Spotify session;
        bool signingIn;
        void RestoreSource()
        {
            tokenFile=Path.Combine(folder,"spotify.dat");
            if(s.ClientId!="" && File.Exists(tokenFile))
            {
                try
                {
                    session=new Spotify(s.ClientId,tokenFile);
                    session.Restore(); Connected();
                }
                catch { Disconnect("Saved sign-in unavailable. Connect Spotify again."); }
            }
        }
        void OpenTrack()
        {
            if(trackId!="") Launch("https://open.spotify.com/track/"+trackId);
        }
        void Launch(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
            catch {status.Text="Could not open the default browser.";}
        }

        async void ManageSource()
        {
            if(session!=null)
            {
                Disconnect("Spotify disconnected   ·   Silent preview");return;
            }
            var dialog=new Window { Title="Connect Spotify",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Width=478,Background=panel,Foreground=ink };
            var body=new StackPanel { Margin=new Thickness(24) };
            body.Children.Add(Label("Connect Spotify",22,null,true));
            var detail=Label("Create a Web API app in your Spotify dashboard and register this exact redirect URI. Use the client ID only. Lyricify reads what’s playing and keeps lyrics on this PC.",14,soft);
            detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new Thickness(0,12,0,14);body.Children.Add(detail);
            var uri=new TextBox {Text=Spotify.Redirect,IsReadOnly=true,Foreground=ink,Background=dark,Padding=new Thickness(9),BorderThickness=new Thickness(0)};
            body.Children.Add(uri);
            body.Children.Add(Pair(Label("Client ID",14,null,true),Label("Premium required",12,soft),42));
            var id=new TextBox {Text=s.ClientId,Foreground=ink,Background=dark,CaretBrush=ink,FontSize=15,Padding=new Thickness(9),BorderThickness=new Thickness(0)};
            body.Children.Add(id);
            var error=Label("",12,accent);
            body.Children.Add(error);
            var ok=Btn("Sign in ↗",()=>{
                if(!Regex.IsMatch(id.Text.Trim(),@"\A[a-fA-F0-9]{32}\z")){error.Text="Enter the 32-character Spotify client ID.";return;}
                dialog.DialogResult=true;
            },accent);
            ok.Foreground=dark;
            body.Children.Add(Pair(Btn("Developer dashboard ↗",()=>Launch("https://developer.spotify.com/dashboard")),ok,66));
            dialog.Content=body;
            if(dialog.ShowDialog()!=true)return;
            signingIn=true;
            var pending=new Spotify(id.Text.Trim(),tokenFile);
            session=pending;
            connect.Content="Cancel sign-in";
            status.Text="Finish signing in through your browser.";
            trackId="";MatchLyrics();title="Connecting…";artist="Spotify";clock.Duration=0;clock.Set(0,false);Render();
            try
            {
                await pending.Connect();
                if(session!=pending||closing)return;
                s.ClientId=id.Text.Trim();Save();Connected();
            }
            catch(Exception e)
            {
                if(session==pending && !closing) Disconnect(e is InvalidOperationException?e.Message:"Sign-in failed. Check the client ID, redirect URI and browser.");
            }
        }

        void Connected()
        {
            signingIn=false;connect.Content="Disconnect Spotify";
            status.Text="Reading Spotify playback…";
            trackId="";title="Connecting…";artist="Spotify";
            clock.Duration=0;clock.Set(0,false);MatchLyrics();Render();nextRead=DateTime.MinValue;
        }

        void Disconnect(string message)
        {
            if(session!=null)session.Dispose();
            session=null;signingIn=false;polling=false;
            connect.Content="Connect Spotify";
            Demo();status.Text=message;
            try {File.Delete(tokenFile);} catch {status.Text="Remove spotify.dat in LocalAppData to clear sign-in.";}
        }

        async void Poll()
        {
            var current=session;
            polling=true;
            try
            {
                var p=await current.Read();
                if(closing||session!=current)return;
                string newId=p==null?"":p.item.id;
                bool changed=newId!=trackId;
                if(changed){trackId=newId;MatchLyrics();}
                title=p==null?"Waiting for a track":p.item.name;
                artist=p==null?"Spotify":p.item.By;
                clock.Duration=p==null?0:p.item.duration_ms;
                clock.Follow(p==null?0:p.progress_ms.Value,p!=null&&p.is_playing,changed);
                status.Text=p==null?"Spotify   ·   Start a track on an active device":p.is_playing?"Spotify   ·   Now playing":"Spotify   ·   Paused";
                Render();
            }
            catch(UnauthorizedAccessException e){if(!closing && session==current)Disconnect(e.Message);}
            catch(Exception e)
            {
                if(!closing && session==current)
                {
                    clock.Set(clock.Now,false);
                    status.Text=e is InvalidOperationException?e.Message:"Spotify unavailable. Retrying automatically.";
                }
            }
            finally
            {
                if(session==current){nextRead=DateTime.UtcNow.AddSeconds(current.RetrySeconds);polling=false;}
            }
        }
    }
}
