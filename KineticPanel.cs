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
            if(s.Kinetic<0 || s.Kinetic>4)s.Kinetic=0;
            if(s.Pace<140 || s.Pace>800)s.Pace=380;
            if(s.Energy<20 || s.Energy>130)s.Energy=90;

            var panel=new StackPanel {Visibility=Visibility.Collapsed};
            var enabled=Btn("Classic",()=>{});
            var title=Label("Desktop overlay",15,ink,true);
            var tiles=new UniformGrid {Columns=2,Rows=2,Height=186};
            var help=Label("",13,soft);
            help.TextWrapping=TextWrapping.Wrap;help.LineHeight=19;
            help.Height=50;help.Margin=new Thickness(4,6,0,0);
            string[] names={"Director","Impact","Cutout","Cascade"};
            string[] descriptions={
                "Use the regular lyric settings. Choose a style above to try kinetic typography on the overlay.",
                "Rotate through Impact, Cutout and Cascade as each new line starts.",
                "Punch in on each word with a tilted title, trailing outlines and a sliding underline.",
                "Build two rows from sliced text. A moving color block marks the current word.",
                "Sweep letters into a curve, then pass the color and lift from word to word."
            };
            var buttons=new Button[4];
            Action<int> select=i=>{
                s.Kinetic=i;
                for(int k=0;k<4;k++)
                {
                    buttons[k].BorderBrush=i==k+1?accent:Brushes.Transparent;
                    buttons[k].Background=i==k+1?ColorOf("#352E4C"):ColorOf("#13131C");
                }
                enabled.Background=i==0?accent:field;
                enabled.Foreground=i==0?dark:ink;
                help.Text=descriptions[i];
            };
            enabled.Click+=delegate {select(0);Changed();};
            enabled.Padding=new Thickness(12,6,12,6);
            enabled.ToolTip="Restore the regular overlay";
            panel.Children.Add(Pair(title,enabled,49));
            for(int i=0;i<4;i++)
            {
                int n=i+1;
                var label=Label(names[i],13,ink,true);
                var art=Label(new[]{"Aa / 字","HIT","CUT","Flow"}[i],i==2?21:26,accent,true);
                art.FontFamily=Lettering.Family(new[]{"Segoe UI","Anton","Bungee","Lobster"}[i]);
                art.Foreground=Lettering.Gradient(Palettes[i],0);
                art.RenderTransformOrigin=new Point(.5,.5);
                art.RenderTransform=new RotateTransform(new[]{0,-8,3,-6}[i]);
                var stack=new StackPanel {HorizontalAlignment=HorizontalAlignment.Center};
                label.HorizontalAlignment=art.HorizontalAlignment=HorizontalAlignment.Center;
                art.Height=39;stack.Children.Add(art);stack.Children.Add(label);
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
            panel.Children.Add(Range("Movement",s.Energy,20,130,5,"%",v=>s.Energy=v));
            panel.Children.Add(Range("Entrance",s.Pace,140,800,20," ms",v=>s.Pace=v));
            panel.Children.Add(Pair(Label("Use preset fonts",13),Switch(s.ArtFonts,v=>s.ArtFonts=v),33));
            panel.Children.Add(Pair(Label("Use lyric backdrop",13),Switch(s.KineticBacking,v=>s.KineticBacking=v),33));
            var hint=Label("Select Focus or Stack and show the overlay. The studio preview keeps your classic effects.",12,soft);
            hint.TextWrapping=TextWrapping.Wrap;hint.LineHeight=17;hint.Margin=new Thickness(0,7,0,0);
            panel.Children.Add(hint);
            return panel;
        }
    }
}
