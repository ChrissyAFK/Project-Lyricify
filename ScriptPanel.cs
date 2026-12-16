using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lyricify
{
    internal partial class Studio
    {
        readonly TextBlock[] scriptSamples=new TextBlock[3];
        readonly ComboBox[] scriptChoices=new ComboBox[3];

        void RefreshScriptSamples()
        {
            for(int i=0;i<3;i++)
            {
                if(scriptSamples[i]==null)continue;
                var script=(Script)(i+1);
                var name=EastAsian.Pick(script,s);
                var sample=scriptSamples[i];
                sample.FontFamily=EastAsian.Regional(script,name);
                sample.ToolTip=name;
                sample.FontWeight=EastAsian.Weight(s,sample.FontFamily);
                sample.Foreground=Lettering.Gradient(s.Stops,0);
                var menu=scriptChoices[i];
                var automatic=(ComboBoxItem)menu.Items[0];
                automatic.Content="Auto · "+(s.ScriptFonts[i]==0?name.Replace("ZCOOL QingKe HuangYou","ZCOOL").Replace("Chocolate Classical Sans","Classical Sans"):"Match style");
                menu.ToolTip=name;
            }
        }

        StackPanel ScriptPanel()
        {
            var pane=new StackPanel {Visibility=Visibility.Collapsed};
            pane.Children.Add(Pair(Label("East Asian lyrics",15,ink,true),Label("Font preference",12,soft),43));
            var mode=Choices(new[]{"Auto","简体中文","繁體中文","日本語"},s.ScriptOverride,i=>s.ScriptOverride=i);
            var group=(Panel)mode.Child;
            for(int i=1;i<=3;i++)
                ((Button)group.Children[i]).FontFamily=EastAsian.Regional((Script)i,EastAsian.Faces[i-1][0]);
            pane.Children.Add(mode);
            var labels=new[]{"Simplified","Traditional","Japanese"};
            var samples=new[]{"夜风穿过霓虹闪烁的城市","微光照亮回家的路","星明かりの街を歩こう"};
            for(int i=0;i<3;i++)
            {
                int n=i;
                var menu=scriptChoices[i]=new ComboBox {Width=215,VerticalAlignment=VerticalAlignment.Center,FontSize=13};
                menu.Items.Add(new ComboBoxItem {Content="Auto · Match style"});
                foreach(string face in EastAsian.Faces[i])menu.Items.Add(new ComboBoxItem {Content=face});
                menu.SelectedIndex=s.ScriptFonts[i];
                menu.SelectionChanged+=delegate {
                    if(menu.SelectedIndex<0)return;
                    s.ScriptFonts[n]=menu.SelectedIndex;Changed();
                };
                var line=Pair(Label(labels[i],13,ink,true),menu,50);
                line.Margin=new Thickness(0,7,0,0);pane.Children.Add(line);
                var sample=scriptSamples[i]=Label(samples[i],25);
                sample.TextAlignment=TextAlignment.Center;
                var card=Box(sample,ColorOf("#12121B"),9);
                card.Height=52;
                pane.Children.Add(card);
            }
            var help=Label("Auto matches the font to each line. For shared characters, choose a language above. The original lyrics stay unchanged.",12,soft);
            help.Margin=new Thickness(0,11,0,0);
            help.TextWrapping=TextWrapping.Wrap;help.LineHeight=17;
            pane.Children.Add(help);
            RefreshScriptSamples();
            return pane;
        }
    }
}
