using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lyricify
{
    internal partial class Studio
    {
        partial void AttachMeter(ref IBeatSource source);
        IBeatSource meter;
        readonly Taps taps=new Taps();
        readonly Stopwatch wall=Stopwatch.StartNew();
        readonly TextBlock beatLabel=Label("",12,soft);
        readonly Border levelBar=new Border {Height=4,CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left,Background=accent};
        TextBlock detail;
        Rhythm held;
        string lastTrack;
        long lastTime,lastWall;
        bool priorPlaying;

        FrameworkElement BeatControls()
        {
            if(meter==null)AttachMeter(ref meter);
            if(s.BeatMode<0 || s.BeatMode>2 || (meter==null && s.BeatMode==1))s.BeatMode=0;
            if(s.Tempo<60 || s.Tempo>200)s.Tempo=120;
            if(s.Response<10 || s.Response>150)s.Response=90;
            var box=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Width=194,HorizontalAlignment=HorizontalAlignment.Left};
            box.Children.Add(beatLabel);
            var rail=Box(levelBar,field,2);rail.Margin=new Thickness(0,5,0,0);
            box.Children.Add(rail);
            var button=Btn("Beat sync  ›",RhythmDialog);
            button.Padding=new Thickness(13,7,13,7);
            button.ToolTip="Director beat source, tap tempo and motion response";
            return Pair(box,button,40);
        }

        bool CanReact()
        {
            return s.Kinetic==1 && s.Mode!=2 && overlay!=null && overlay.IsVisible && lyrics!=null;
        }

        void UpdateBeatSource()
        {
            bool playing=clock.Playing;
            long now=clock.Now,at=wall.ElapsedMilliseconds;
            bool changed=trackId!=lastTrack;
            bool jump=Math.Abs(now-lastTime-(priorPlaying && playing?at-lastWall:0))>340;
            if(changed)taps.Clear();
            if(changed || jump || s.BeatMode==0 || !CanReact())held=new Rhythm();
            lastTime=now;lastWall=at;priorPlaying=playing;lastTrack=trackId;
            bool auto=CanReact() && s.BeatMode==1 && session!=null && playing;
            if(meter!=null)meter.Enable(auto,auto && (changed || jump));
            string message;
            if(s.Kinetic!=1)message="Select Director for beat sync";
            else if(s.BeatMode==0)message="Beat sync off";
            else if(s.Mode==2)message="Choose Focus or Stack";
            else if(s.BeatMode==1 && session==null)message="Auto · Enable live lyrics";
            else if(lyrics==null)message="Waiting for timed lyrics";
            else if(overlay==null || !overlay.IsVisible)message="Show overlay to sync";
            else if(!playing)message="Paused";
            else if(s.BeatMode==2)message="Manual  ·  "+s.Tempo+" BPM";
            else if(held.Bpm!=0)message="Auto  ·  ~"+held.Bpm+" BPM";
            else if(held.Level>.01)message="Auto  ·  Finding beat";
            else message=meter.Status;
            if(beatLabel.Text!=message)beatLabel.Text=message;
            levelBar.Width=Math.Min(194,194*(held.Level*.6+held.Hit*.4));
            if(detail!=null)detail.Text=message+(held.Level>0 && s.BeatMode==1?"    ·    Intensity "+Math.Round(held.Level*100)+"%":"");
        }

        Rhythm BeatAt(long ms)
        {
            if(!CanReact() || s.BeatMode==0)return new Rhythm();
            if(s.BeatMode==2)return held=Rhythm.Grid(ms,taps.Anchor,60000.0/s.Tempo,.70,s.Response*.01);
            if(session==null || meter==null)return new Rhythm();
            if(clock.Playing)
            {
                held=meter.Read();
                held.Amount=s.Response*.01;
            }
            return held;
        }

        void RhythmDialog()
        {
            var dialog=new Window {Owner=this,Title="Director beat sync",Width=472,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=panel,Foreground=ink};
            var body=new StackPanel {Margin=new Thickness(25)};
            body.Children.Add(Label("Director beat sync",22,ink,true));
            detail=Label(beatLabel.Text,13,accent,true);
            detail.Margin=new Thickness(0,7,0,16);body.Children.Add(detail);
            var description=Label("",14,soft);
            description.TextWrapping=TextWrapping.Wrap;description.LineHeight=21;description.Margin=new Thickness(0,12,0,10);
            var manual=new StackPanel();
            var tempo=Range("Tempo",s.Tempo,60,200,1," BPM",v=>s.Tempo=v);
            manual.Children.Add(tempo);
            var tap=Btn("Tap on the beat",()=>{
                if(!clock.Playing){detail.Text="Start playback before tapping.";return;}
                int bpm=taps.Add(clock.Now);
                if(bpm>0)
                {
                    s.Tempo=bpm;
                    var row=(StackPanel)tempo.Children[1];
                    ((Slider)row.Children[0]).Value=bpm;
                }
                Changed();
            },accent);
            tap.Foreground=dark;
            manual.Children.Add(tap);
            Action update=()=>{
                manual.Visibility=s.BeatMode==2?Visibility.Visible:Visibility.Collapsed;
                description.Text=s.BeatMode==1?
                    "Auto follows Spotify desktop’s Windows volume meter. It estimates the beat and intensity locally. No microphone, audio recording or game audio is used.":
                    s.BeatMode==2?"Tap at least four times with playback running, or set the tempo. Each tap aligns the pulse. Manual mode uses a fixed intensity.":
                    "Director follows lyric timing alone. Turn on beat sync to add rhythmic camera and word movement.";
            };
            var modes=meter==null?new[]{"Off","Manual"}:new[]{"Off","Auto","Manual"};
            body.Children.Add(Choices(modes,s.BeatMode==2?modes.Length-1:s.BeatMode,i=>{
                s.BeatMode=meter==null && i==1?2:i;held=new Rhythm();update();
            }));
            update();body.Children.Add(description);body.Children.Add(manual);
            body.Children.Add(Range("Response",s.Response,10,150,5,"%",v=>s.Response=v));
            var note=Label("Lyrics stay on their timestamps. Camera moves lean toward nearby beats. Use Manual if Auto drifts.",12,soft);
            note.TextWrapping=TextWrapping.Wrap;note.LineHeight=18;note.Margin=new Thickness(0,6,0,17);
            body.Children.Add(note);body.Children.Add(Btn("Done",dialog.Close));
            dialog.Content=body;
            try {dialog.ShowDialog();}
            finally {detail=null;}
        }
    }
}
