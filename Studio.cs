using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.IO;
using System.Diagnostics;
using System.Web.Script.Serialization;
using Screen = System.Windows.Forms.Screen;
using Path = System.IO.Path;

namespace Lyricify
{
    internal partial class Studio : Window
    {
        static Brush ColorOf(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        static readonly Brush ink=ColorOf("#F5F4FC"), soft=ColorOf("#AEADBF"), accent=ColorOf("#BCA7FF"),
            panel=ColorOf("#1C1C26"), field=ColorOf("#2A2A37"), dark=ColorOf("#111118");
        static TextBlock Label(string text,double size=14,Brush brush=null,bool bold=false)
        {
            return new TextBlock { Text=text,FontSize=size,Foreground=brush??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis };
        }
        static TextBlock Glyph(string code,int size=16,Brush brush=null)
        {
            var t=Label(code,size,brush); t.FontFamily=new FontFamily("Segoe MDL2 Assets"); return t;
        }
        static StackPanel Row(params UIElement[] children)
        {
            var row=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            foreach(var c in children) row.Children.Add(c);
            return row;
        }
        static Grid Pair(FrameworkElement left,FrameworkElement right,double height)
        {
            var g=new Grid { Height=height };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            Grid.SetColumn(right,1);
            g.Children.Add(left); g.Children.Add(right);
            return g;
        }
        static Button Btn(object content, Action action, Brush bg=null)
        {
            var b=new Button { Content=content,Background=bg??field,VerticalAlignment=VerticalAlignment.Center };
            b.Click+=delegate {action();}; return b;
        }
        static Border Box(UIElement inside,Brush bg,double radius=14,double pad=0)
        {
            return new Border { Child=inside,Background=bg,CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad) };
        }

        readonly Caption preview=new Caption();
        readonly TextBlock song=Label("",17,null,true), by=Label("",13,soft), elapsed=Label("",12,soft), end=Label("",12,soft),
            status=Label("",13,soft), source=Label("",15,null,true), hint=Label("",12,soft), hotkey=Label("Ctrl + Alt + L",12,soft);
        readonly StackPanel lyricsTab=new StackPanel(), placementTab=new StackPanel();
        readonly Slider seek=new Slider { Minimum=0,Width=458 };
        readonly Grid canvas=new Grid { Width=920,Height=420 };
        readonly Button[] swatches=new Button[Settings.Colors.Length];
        Button show,connect,play,prev,next,import,reset,open,adaptive,timeLyrics,export;
        bool placing;

        public Studio(string data,IBeatSource beatSource=null)
        {
            meter=beatSource;
            folder=data;
            Directory.CreateDirectory(folder);
            settingsFile=Path.Combine(folder,"settings.json");
            try { s=json.Deserialize<Settings>(File.ReadAllText(settingsFile))??new Settings(); }
            catch { s=new Settings(); }
            if (s==null || s.Palette<0 || s.Palette>=Settings.Colors.Length || s.Mode<0 || s.Mode>2 || s.Position<0 || s.Position>8 || s.Size<18 || s.Size>84) s=new Settings();
            ValidateEffects();
            Title=AppTitle+" v"+Release.Version;
            Background=dark; Foreground=ink; FontFamily=new FontFamily("Segoe UI"); FontSize=14;
            Width=Math.Min(SystemParameters.WorkArea.Width,1080);
            Height=Math.Min(SystemParameters.WorkArea.Height,768);
            MinWidth=760; MinHeight=540;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var body=new StackPanel {Width=1008, Height=690};
            var logo=new UniformGrid { Columns=5,Height=36,Width=38,Margin=new Thickness(0,0,12,0) };
            foreach(int h in new[]{12,25,35,21,11}) logo.Children.Add(new Rectangle { Width=5, Height=h,RadiusX=3,RadiusY=3,Fill=accent });
            connect=Btn(ConnectText,ManageSource);
            show=Btn("",Toggle,accent);
            show.Foreground=dark;
            show.Margin=new Thickness(12,0,0,0);
            show.MinWidth=152;
            UpdateButton();
            body.Children.Add(Pair(Row(logo,Label(AppTitle,27,null,true)),Row(connect,show),55));
            var columns=new Grid {Margin=new Thickness(0,20,0,0),Height=572};
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(610) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(22) });
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var left=new StackPanel();
            var landscape=new Grid {Height=311};
            landscape.Children.Add(new Scene());
            canvas.Children.Add(preview);
            landscape.Children.Add(new Viewbox { Child=canvas });
            var badge=Box(Row(Label("●  ",11,ColorOf("#87E8C1")),Label("LIVE PREVIEW",11,ink,true)),ColorOf("#99131120"),7);
            badge.Padding=new Thickness(11,6,11,6); badge.Margin=new Thickness(16);
            badge.HorizontalAlignment=HorizontalAlignment.Left; badge.VerticalAlignment=VerticalAlignment.Top;
            landscape.Children.Add(badge);
            left.Children.Add(landscape);
            left.Children.Add(Player());
            left.Children.Add(ImportBox());
            columns.Children.Add(left);
            var side=Box(SettingsPanel(),panel,15,22);
            Grid.SetColumn(side,2);
            columns.Children.Add(side);
            body.Children.Add(columns);
            var foot=Pair(Row(Glyph("\uE946",14,soft),Label("  "),status),Row(Glyph("\uE765",16,soft),Label("   Toggle overlay     ",13,soft),Box(hotkey,field,5,6)),44);
            foot.Margin=new Thickness(0,10,0,0);
            body.Children.Add(foot);
            Content=new Viewbox { Child=body,Margin=new Thickness(22,12,22,12) };
            AllowDrop=true;
            Drop+=delegate(object sender,DragEventArgs e) {
                var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths!=null && paths.Length>0) LoadFile(paths[0]);
            };
            Initialize();
        }

        FrameworkElement Player()
        {
            var stack=new StackPanel();
            var tile=Box(Glyph("\uE8D6",23,accent),ColorOf("#39304E"),10);
            tile.HorizontalAlignment=HorizontalAlignment.Left; tile.Width=tile.Height=52;
            ((TextBlock)tile.Child).HorizontalAlignment=HorizontalAlignment.Center;
            var info=new StackPanel { Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,Width=320 };
            info.Children.Add(song); info.Children.Add(by);
            prev=Btn(Glyph("\uE892"),()=>Step(-1),Brushes.Transparent);
            next=Btn(Glyph("\uE893"),()=>Step(1),Brushes.Transparent);
            prev.ToolTip="Previous line"; next.ToolTip="Next line";
            play=Btn("",()=>{clock.Set(clock.Now,!clock.Playing);Render();},accent);
            play.Height=play.Width=42; play.Padding=new Thickness(0);
            open=Btn(TrackButton,OpenTrack);
            stack.Children.Add(Pair(Row(tile,info),Row(prev,play,next,open),60));
            var time=Row(elapsed,seek,end);
            elapsed.Width=end.Width=50; end.TextAlignment=TextAlignment.Right;
            time.Margin=new Thickness(2,10,0,0);
            seek.ValueChanged+=delegate { if(!updating && session==null) { clock.Set((long)seek.Value,clock.Playing);Render(); } };
            stack.Children.Add(time);
            var box=Box(stack,panel,14,22);
            box.Margin=new Thickness(0,15,0,0);
            return box;
        }

        FrameworkElement ImportBox()
        {
            var detail=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Width=222,Margin=new Thickness(14,0,0,0)};
            detail.Children.Add(source); detail.Children.Add(hint); hint.Margin=new Thickness(0,4,0,0);
            import=Btn("Import LRC",ChooseFile); reset=Btn(Glyph("\uE74D",15,soft),ResetLyrics,Brushes.Transparent);
            reset.ToolTip="Remove local lyrics";
            timeLyrics=Btn("Time lyrics",TimeLyrics);
            timeLyrics.Margin=new Thickness(0,0,8,0);
            export=Btn(Glyph("\uE74E",15,soft),ExportFile,Brushes.Transparent);
            export.ToolTip="Save a copy as LRC";
            export.Padding=reset.Padding=new Thickness(10);
            var box=Box(Pair(Row(Glyph("\uE8A5",22,accent),detail),Row(export,reset,timeLyrics,import),51),panel,14,22);
            box.Margin=new Thickness(0,15,0,0);
            return box;
        }

        Border Choices(string[] names,int initial,Action<int> change,int columns=0)
        {
            var group=new UniformGrid { Columns=columns==0?names.Length:columns };
            Action<int> choose=index=>{
                for(int i=0;i<names.Length;i++)
                {
                    var button=(Button)group.Children[i];
                    button.Foreground=i==index?ink:soft;
                    button.Background=i==index?ColorOf("#454057"):Brushes.Transparent;
                }
            };
            for(int i=0;i<names.Length;i++)
            {
                int n=i;
                var b=Btn(names[i],()=>{choose(n);change(n);Changed();});
                b.Padding=new Thickness(2,8,2,8);
                group.Children.Add(b);
            }
            choose(initial);
            return Box(group,ColorOf("#13131B"),10,4);
        }

        Grid Range(string title,int value,int min,int max,int step,string suffix,Action<int> set)
        {
            var number=Label(value+suffix,13,accent,true);
            var slider=new Slider { Minimum=min,Maximum=max,TickFrequency=step,IsSnapToTickEnabled=true,Value=value,Width=141 };
            slider.ValueChanged+=delegate { int n=(int)Math.Round(slider.Value); number.Text=n+suffix;set(n);Changed(); };
            number.Width=59;number.TextAlignment=TextAlignment.Right;
            return Pair(Label(title,13),Row(slider,number),43);
        }

        Button Switch(bool enabled,Action<bool> set)
        {
            var knob=new Ellipse {Width=14,Height=14};
            var track=Box(knob,null,11,3);
            track.Width=37;
            Action paint=()=>{
                track.Background=enabled?accent:ColorOf("#454653");
                knob.HorizontalAlignment=enabled?HorizontalAlignment.Right:HorizontalAlignment.Left;
                knob.Fill=enabled?dark:ink;
            };
            paint();
            var button=Btn(track,()=>{enabled=!enabled;paint();set(enabled);Changed();},Brushes.Transparent);
            button.Padding=new Thickness(4);
            return button;
        }

        StackPanel SettingsPanel()
        {
            var stack=new StackPanel();
            var effects=EffectsPanel();
            var scripts=ScriptPanel();
            var kinetic=KineticPanel();
            var tabs=Choices(new[]{"Lyrics","Fonts","Effects","Kinetic","Placement"},0,i=>{
                placing=i==4;
                kinetic.Visibility=i==3?Visibility.Visible:Visibility.Collapsed;
                scripts.Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
                effects.Visibility=i==2?Visibility.Visible:Visibility.Collapsed;
                lyricsTab.Visibility=i==0?Visibility.Visible:Visibility.Collapsed;
                placementTab.Visibility=placing?Visibility.Visible:Visibility.Collapsed;
            });
            foreach(Button tab in ((Panel)tabs.Child).Children)tab.FontSize=12;
            stack.Children.Add(tabs);
            stack.Children.Add(lyricsTab);stack.Children.Add(scripts);stack.Children.Add(effects);stack.Children.Add(kinetic);stack.Children.Add(placementTab);
            placementTab.Visibility=Visibility.Collapsed;
            lyricsTab.Children.Add(Pair(Label("Display mode",14,null,true),Label(""),43));
            lyricsTab.Children.Add(Choices(new[]{"Focus","Stack","Player"},s.Mode,i=>s.Mode=i));
            var font=FontMenu();
            var fonts=Pair(Label("Font",14,null,true),font,54);
            fonts.Margin=new Thickness(0,11,0,0);lyricsTab.Children.Add(fonts);
            lyricsTab.Children.Add(Range("Text size",s.Size,18,84,1," px",v=>s.Size=v));
            lyricsTab.Children.Add(Pair(Label("Bold text",13),Switch(s.Bold,v=>s.Bold=v),35));
            lyricsTab.Children.Add(new Border {Height=1,Margin=new Thickness(0,11,0,6),Background=ColorOf("#33333F")});
            adaptive=Switch(s.Adaptive,v=>{s.Adaptive=v;sample=null;});
            adaptive.ToolTip="Sample 12 pixels on the selected monitor twice a second while the overlay is visible. Nothing is saved.";
            lyricsTab.Children.Add(Pair(Label("Match screen color",14,null,true),adaptive,39));
            var palette=new UniformGrid {Columns=6,Height=48};
            for(int i=0;i<swatches.Length;i++)
            {
                int n=i;
                var dot=new Ellipse {Width=26,Height=26,Fill=ColorOf(Settings.Colors[i])};
                swatches[i]=Btn(dot,()=>{s.Palette=n;setFill(0);},Brushes.Transparent);
                swatches[i].Padding=new Thickness(4);swatches[i].HorizontalAlignment=HorizontalAlignment.Center;
                swatches[i].BorderThickness=new Thickness(2); swatches[i].ToolTip=Settings.Colors[i];
                palette.Children.Add(swatches[i]);
            }
            lyricsTab.Children.Add(palette);
            lyricsTab.Children.Add(Range("Backdrop",s.Opacity,0,100,5,"%",v=>s.Opacity=v));
            lyricsTab.Children.Add(Range("Timing",s.Offset,-5000,5000,50," ms",v=>s.Offset=v));
            lyricsTab.Children.Add(new Border {Height=8});
            lyricsTab.Children.Add(Label("Positive timing brings each line in earlier.",12,soft));

            placementTab.Children.Add(Pair(Label("Screen position",14,null,true),Label(""),52));
            var positions=new UniformGrid {Columns=3,Height=165};
            Action redraw=()=>{
                for(int i=0;i<9;i++)
                {
                    var b=(Button)positions.Children[i];
                    b.Background=i==s.Position?accent:field;
                    b.Foreground=i==s.Position?dark:soft;
                }
            };
            for(int i=0;i<9;i++)
            {
                int n=i;
                var b=Btn(new[]{"↖","↑","↗","←","●","→","↙","↓","↘"}[i],()=>{s.Position=n;redraw();Changed();});
                b.Margin=new Thickness(3);b.FontSize=19;b.VerticalAlignment=VerticalAlignment.Stretch;b.Padding=new Thickness(0);
                positions.Children.Add(b);
            }
            redraw();placementTab.Children.Add(positions);
            placementTab.Children.Add(Range("Edge margin",s.Inset,0,160,5," px",v=>s.Inset=v));
            var screens=Screen.AllScreens;
            var display=new ComboBox { Width=220,ItemsSource=screens.Select((m,i)=>"Display "+(i+1)+"   ·   "+m.Bounds.Width+" × "+m.Bounds.Height).ToArray(),
                SelectedIndex=Math.Max(0,Math.Min(s.Display,screens.Length-1)) };
            display.SelectionChanged+=delegate {s.Display=display.SelectedIndex;Changed();};
            placementTab.Children.Add(Pair(Label("Monitor"),display,55));
            placementTab.Children.Add(Pair(Label("Text shadow"),Switch(s.Shadow,v=>s.Shadow=v),46));
            var note=Label("Mouse clicks pass through the overlay. Use windowed or borderless mode in your game. Minimize Lyricify to keep it running.",13,soft);
            note.TextWrapping=TextWrapping.Wrap;note.LineHeight=21;note.Margin=new Thickness(0,12,0,0);
            placementTab.Children.Add(note);
            return stack;
        }
    }
}
