using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Lyricify
{
    internal partial class Studio
    {
        StackPanel KineticPanel()
        {
            if(s.Kinetic<0 || s.Kinetic>7)s.Kinetic=0;
            if(s.Camera<0 || s.Camera>3)s.Camera=0;
            if(s.TravelTime<240 || s.TravelTime>1200)s.TravelTime=720;
            if(s.Pace<140 || s.Pace>800)s.Pace=380;
            if(s.Energy<20 || s.Energy>130)s.Energy=90;

            var panel=new StackPanel {Visibility=Visibility.Collapsed};
            Action<int> select=null;
            var enabled=Btn("Classic",()=>{select(0);Changed();});
            var director=Btn("Director",()=>{select(1);Changed();});
            director.ToolTip="Mix all six treatments with continuous camera moves";
            System.Windows.Automation.AutomationProperties.SetName(director,"Director");
            var title=Label("Desktop overlay",15,ink,true);
            var tiles=new UniformGrid {Columns=3,Rows=2,Height=135};
            var camera=Choices(new[]{"Auto","Push","Pan","Turn"},s.Camera,i=>s.Camera=i);
            var travel=Range("Camera time",s.TravelTime,240,1200,40," ms",v=>s.TravelTime=v);
            var help=Label("",13,soft);
            help.TextWrapping=TextWrapping.Wrap;help.LineHeight=19;
            help.Height=43;help.Margin=new Thickness(4,5,0,0);
            string[] names={"Impact","Cutout","Cascade","Tunnel","Reel","Axis"};
            string[] descriptions={
                "Choose Director for continuous camera moves, or pick a single treatment above.",
                "Travel through all six treatments. Auto alternates between push, pan and turn.",
                "Oversized words land with trailing outlines and a sliding underline.",
                "Sliced text forms two rows with a moving color block on the current word.",
                "Letters sweep into a curve and rise as the highlight passes.",
                "Fly through expanding outlines as each new word moves into focus.",
                "Roll through a cylinder of words with the current lyric centered.",
                "Swing each word from the side into the horizontal reading position."
            };
            var buttons=new Button[names.Length];
            select=i=>{
                s.Kinetic=i;
                for(int k=0;k<names.Length;k++)
                {
                    buttons[k].BorderBrush=i==k+2?accent:Brushes.Transparent;
                    buttons[k].Background=i==k+2?ColorOf("#352E4C"):ColorOf("#13131C");
                }
                director.Background=i==1?accent:field;
                director.Foreground=i==1?dark:ink;
                camera.IsEnabled=travel.IsEnabled=i==1;
                camera.Opacity=travel.Opacity=i==1?1:.45;
                enabled.Background=i==0?accent:field;
                enabled.Foreground=i==0?dark:ink;
                help.Text=descriptions[i];
            };
            enabled.Padding=director.Padding=new Thickness(11,6,11,6);
            director.Margin=new Thickness(6,0,0,0);
            enabled.ToolTip="Restore the regular overlay";
            panel.Children.Add(Pair(title,Row(enabled,director),49));
            for(int i=0;i<names.Length;i++)
            {
                int n=i+2;
                var label=Label(names[i],12,ink,true);
                var art=Label(new[]{"HIT","CUT","Flow","ECHO","ROLL","TURN"}[i],i==3?15:18,accent,true);
                art.FontFamily=Lettering.Family(new[]{"Anton","Bungee","Lobster","Black Ops One","Anton","Bungee"}[i]);
                art.Foreground=Lettering.Gradient(Palettes[i],0);
                art.RenderTransformOrigin=new Point(.5,.5);
                art.RenderTransform=new RotateTransform(new[]{-8,3,-6,0,0,-7}[i]);
                var stack=new StackPanel {HorizontalAlignment=HorizontalAlignment.Center};
                label.HorizontalAlignment=art.HorizontalAlignment=HorizontalAlignment.Center;
                art.Height=28;stack.Children.Add(art);stack.Children.Add(label);
                var tile=buttons[i]=Btn(stack,()=>{select(n);Changed();});
                tile.Margin=new Thickness(3);tile.Padding=new Thickness(2);
                tile.BorderThickness=new Thickness(1.5);
                tile.VerticalAlignment=VerticalAlignment.Stretch;
                tile.ToolTip=descriptions[n];
                System.Windows.Automation.AutomationProperties.SetName(tile,names[i]);
                tiles.Children.Add(tile);
            }
            select(s.Kinetic);
            panel.Children.Add(tiles);panel.Children.Add(help);
            panel.Children.Add(camera);
            var movement=Range("Movement",s.Energy,20,130,5,"%",v=>s.Energy=v);
            var entrance=Range("Entrance",s.Pace,140,800,20," ms",v=>s.Pace=v);
            travel.Height=movement.Height=entrance.Height=35;
            panel.Children.Add(travel);panel.Children.Add(movement);panel.Children.Add(entrance);
            panel.Children.Add(Pair(Row(Label("Preset fonts  ",13),Switch(s.ArtFonts,v=>s.ArtFonts=v)),
                Row(Label("Backdrop  ",13),Switch(s.KineticBacking,v=>s.KineticBacking=v)),41));
            var hint=Label("Visible on the desktop overlay in Focus or Stack. The studio preview keeps your classic effects.",12,soft);
            hint.TextWrapping=TextWrapping.Wrap;hint.LineHeight=17;hint.Margin=new Thickness(0,3,0,0);
            panel.Children.Add(hint);
            return panel;
        }
    }
}
