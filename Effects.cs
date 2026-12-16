using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

namespace Lyricify
{
    internal partial class Studio
    {
        static readonly string[][] Palettes={
            new[]{"#65F2FF","#B89AFF","#FF92CB"},new[]{"#FF6499","#FF9D63","#FFED92"},
            new[]{"#47DFC4","#BDFF93","#FFF492"},new[]{"#64B1FF","#83F7FF","#F6FCFF"},
            new[]{"#FFA0DD","#FF548E","#FFCAA6"},new[]{"#B4ABFF","#EEE8FF","#AA86FF"}
        };
        readonly Button[] stops=new Button[3];
        readonly Button[] palettes=new Button[Palettes.Length];
        readonly TextBlock timingHint=Label("",12,soft);
        Action<int> setFill;
        ComboBox direction;
        Grid emphasis,duration,strength;

        void ValidateEffects()
        {
            if(s.ScriptOverride<0 || s.ScriptOverride>3)s.ScriptOverride=0;
            if(s.ScriptFonts==null || s.ScriptFonts.Length!=3)s.ScriptFonts=new int[3];
            for(int i=0;i<3;i++)
                if(s.ScriptFonts[i]<0 || s.ScriptFonts[i]>EastAsian.Faces[i].Length)s.ScriptFonts[i]=0;
            if(s.Stops==null || s.Stops.Length!=3 || s.Stops.Any(c=>!Regex.IsMatch(c??"",@"^#[0-9a-fA-F]{6}$")))
                s.Stops=(string[])Palettes[0].Clone();
            if(s.Fill<0||s.Fill>2)s.Fill=0;
            if(s.Delivery<0||s.Delivery>3)s.Delivery=0;
            if(s.Motion<0||s.Motion>7)s.Motion=0;
            if(s.Strength<20||s.Strength>140)s.Strength=100;
            if(s.Direction<0||s.Direction>2)s.Direction=0;
            if(s.Transition<100||s.Transition>800)s.Transition=320;
            if(s.Emphasis<100||s.Emphasis>160)s.Emphasis=120;
        }

        ComboBox FontMenu()
        {
            var menu=new ComboBox {Width=222,ToolTip="Display fonts first, then installed Windows fonts"};
            var faces=Lettering.DisplayFonts.Where(x=>!EastAsian.Faces.Any(group=>group.Contains(x)))
                .Concat(Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(x=>x)).Distinct();
            foreach(var name in faces)
            {
                bool special=Lettering.IsDisplay(name);
                var item=new ComboBoxItem {Content=name, Tag=name};
                if(special)
                {
                    item.FontFamily=Lettering.Family(name);
                    item.FontSize=16;
                    item.ToolTip="Included display font";
                }
                menu.Items.Add(item);
                if(name==s.Typeface)menu.SelectedItem=item;
            }
            menu.FontFamily=Lettering.IsDisplay(s.Typeface)?Lettering.Family(s.Typeface):new FontFamily("Segoe UI");
            menu.SelectionChanged+=delegate {
                var selected=menu.SelectedItem as ComboBoxItem;
                if(selected==null)return;
                s.Typeface=(string)selected.Tag;
                menu.FontFamily=Lettering.IsDisplay(s.Typeface)?Lettering.Family(s.Typeface):new FontFamily("Segoe UI");
                RefreshScriptSamples();
                Changed();
            };
            return menu;
        }

        void TimingHint()
        {
            string message;
            if(lyrics==null || s.Mode==2)message="Select Focus or Stack with a timed lyric file.";
            else if(s.Delivery==0)message="Choose a word style to emphasize each word.";
            else
            {
                int index=lyrics.At(clock.Now+s.Offset);
                message=index>=0 && lyrics.Lines[index].Timed?"Using embedded word timestamps.":"Estimating word timing from line timestamps.";
            }
            if(timingHint.Text!=message)timingHint.Text=message;
        }

        void RefreshEffects()
        {
            for(int i=0;i<stops.Length;i++)
            {
                stops[i].Background=ColorOf(s.Stops[i]);
                stops[i].ToolTip="Edit color "+(i+1)+"   "+s.Stops[i];
                stops[i].IsEnabled=i!=1 || !s.Adaptive;
            }
            for(int i=0;i<palettes.Length;i++)
                palettes[i].BorderBrush=s.Fill!=0 && s.Stops.SequenceEqual(Palettes[i])?ink:Brushes.Transparent;
            direction.IsEnabled=s.Fill==2;
            direction.Opacity=s.Fill==2?1:.5;
            emphasis.IsEnabled=s.Delivery!=0;
            emphasis.Opacity=emphasis.IsEnabled?1:.5;
            duration.IsEnabled=s.Motion!=0;
            duration.Opacity=duration.IsEnabled?1:.5;
            strength.IsEnabled=duration.IsEnabled;
            strength.Opacity=duration.Opacity;
        }

        sealed class OwnerHandle : Forms.IWin32Window
        {
            public IntPtr Handle {get;set;}
        }

        void PickStop(int index)
        {
            using(var picker=new Forms.ColorDialog())
            {
                picker.FullOpen=true;
                picker.Color=System.Drawing.ColorTranslator.FromHtml(s.Stops[index]);
                if(picker.ShowDialog(new OwnerHandle {Handle=hwnd})!=Forms.DialogResult.OK)return;
                s.Stops[index]="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");
                setFill(s.Fill==0?2:s.Fill);
            }
        }

        StackPanel EffectsPanel()
        {
            var pane=new StackPanel {Visibility=Visibility.Collapsed};
            pane.Children.Add(Pair(Label("Word display",14,null,true),Label(""),34));
            pane.Children.Add(Choices(new[]{"Line","Reveal","Karaoke","Solo"},s.Delivery,i=>s.Delivery=i));
            pane.Children.Add(Pair(Label("Animation",14,null,true),Label(""),34));
            pane.Children.Add(Choices(new[]{"Off","Pop","Rise","Fade","Bounce","Glide","Wave","Float"},s.Motion,i=>s.Motion=i,4));
            emphasis=Range("Word size",s.Emphasis,100,160,5,"%",v=>s.Emphasis=v);
            emphasis.Margin=new Thickness(0,4,0,0);
            duration=Range("Animation time",s.Transition,100,800,20," ms",v=>s.Transition=v);
            strength=Range("Motion strength",s.Strength,20,140,5,"%",v=>s.Strength=v);
            emphasis.Height=duration.Height=strength.Height=35;
            pane.Children.Add(emphasis);pane.Children.Add(duration);pane.Children.Add(strength);
            pane.Children.Add(new Border {Height=1,Background=ColorOf("#373742"),Margin=new Thickness(0,6,0,2)});
            pane.Children.Add(Pair(Label("Text color",14,null,true),Label(""),30));
            var fill=Choices(new[]{"Solid","Alternate","Gradient"},s.Fill,i=>s.Fill=i);
            pane.Children.Add(fill);
            setFill=i=>((Button)((UniformGrid)fill.Child).Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var row=new UniformGrid {Columns=Palettes.Length,Height=45};
            var names=new[]{"Aurora","Sunset","Citrus","Glacier","Coral","Lilac"};
            for(int i=0;i<Palettes.Length;i++)
            {
                int n=i;
                var band=Box(null,Lettering.Gradient(Palettes[i],0),5);
                band.Width=39;band.Height=23;
                var choice=Btn(band,()=>{s.Stops=(string[])Palettes[n].Clone();setFill(s.Fill==0?2:s.Fill);},Brushes.Transparent);
                choice.BorderThickness=new Thickness(1.5);choice.Padding=new Thickness(3);
                choice.HorizontalAlignment=HorizontalAlignment.Center;choice.ToolTip=names[i];
                palettes[n]=choice;row.Children.Add(choice);
            }
            pane.Children.Add(row);
            var edit=Row();
            for(int i=0;i<3;i++)
            {
                int n=i;
                stops[i]=Btn(null,()=>PickStop(n));
                stops[i].Width=36;stops[i].Height=32;stops[i].Margin=new Thickness(0,0,6,0);
                edit.Children.Add(stops[i]);
            }
            direction=new ComboBox {ItemsSource=new[]{"Horizontal","Vertical","Diagonal"},SelectedIndex=s.Direction,Width=158,VerticalAlignment=VerticalAlignment.Center};
            direction.SelectionChanged+=delegate {s.Direction=direction.SelectedIndex;Changed();};
            pane.Children.Add(Pair(edit,direction,43));
            timingHint.Margin=new Thickness(0,7,0,0);
            pane.Children.Add(timingHint);
            return pane;
        }
    }
}
