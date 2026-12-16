using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lyricify
{
    internal partial class Studio
    {
        internal static string TimedText(string[] words,List<long> times,HashSet<int> lineStarts=null,HashSet<int> spaces=null)
        {
            var text=new StringBuilder();
            for(int i=0;i<times.Count;i++)
            {
                long t=times[i];
                bool newLine=lineStarts==null || lineStarts.Contains(i);
                if(i!=0)text.Append(newLine?"\n":spaces==null || spaces.Contains(i)?" ":"");
                string stamp=string.Format("{0:00}:{1:00}.{2:000}",t/60000,t/1000%60,t%1000);
                if(newLine)text.Append("["+stamp+"]");
                if(lineStarts!=null)text.Append("<"+stamp+">");
                text.Append(words[i]);
            }
            return text.ToString();
        }

        void TimeLyrics()
        {
            var initial=session;
            string key=trackId;
            if(initial!=null && key=="")return;
            var dialog=new Window {Title="Time lyrics",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=570,Height=530,MinWidth=500,MinHeight=420,Background=panel,Foreground=ink};
            var body=new DockPanel { Margin=new Thickness(26) };
            var top=new StackPanel();
            bool byWord=false;
            HashSet<int> lineStarts=null,spaces=null;
            var wordToggle=Row(Label("Stamp each word   ",14,soft),Switch(false,v=>byWord=v));
            top.Children.Add(Pair(Label("Time lyrics",23,ink,true),wordToggle,38));
            var instructions=Label("Paste plain text, one line per cue. Blank lines are skipped.",14,soft);
            instructions.TextWrapping=TextWrapping.Wrap;instructions.Margin=new Thickness(0,9,0,17);
            top.Children.Add(instructions);
            DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
            var input=new TextBox {AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Background=dark,Foreground=ink,CaretBrush=ink,
                Padding=new Thickness(14),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),FontSize=16,MaxLength=200000};
            var list=new ListBox {Background=dark,Foreground=ink,BorderThickness=new Thickness(0),Padding=new Thickness(10),
                IsHitTestVisible=false,Focusable=false,FontSize=16,Visibility=Visibility.Collapsed};
            var bottom=new StackPanel();
            var message=Label(initial==null?"Silent timer starts on the first tap.":"Following "+SourceName+"  ·  "+title,13,accent);
            message.Margin=new Thickness(0,12,0,5);bottom.Children.Add(message);
            DockPanel.SetDock(bottom,Dock.Bottom);body.Children.Add(bottom);
            var content=new Grid();
            content.Children.Add(input); content.Children.Add(list);
            body.Children.Add(content);dialog.Content=body;
            var watch=new Stopwatch();
            var times=new List<long>();
            string[] words=null;
            Func<bool> valid=()=>session==initial && key==trackId;
            Func<long> now=()=>initial==null?watch.ElapsedMilliseconds:clock.Now;
            var undo=Btn("Undo",()=>{if(times.Count>0){times.RemoveAt(times.Count-1);if(times.Count==0)watch.Reset();}});
            var finish=Btn(initial==null?"Preview":"Link to track",()=>{if(valid() && times.Count>0)dialog.DialogResult=true;},accent);
            finish.Foreground=dark;finish.Margin=new Thickness(10,0,0,0);
            Action mark=()=>{
                if(words==null || !valid() || times.Count>=words.Length)return;
                if(initial==null && !watch.IsRunning)watch.Start();
                long ms=now();
                if(times.Count>0 && ms<=times.Last())return;
                times.Add(ms);
                list.SelectedIndex=times.Count<words.Length?times.Count:-1;
                if(list.SelectedIndex>=0)list.ScrollIntoView(list.SelectedItem);
            };
            Button start=null;
            start=Btn("Start timing",()=>{
                if(words!=null){mark();return;}
                var lines=input.Text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
                if(lines.Length==0||lines.Length>20000){message.Text="Enter between 1 and 20,000 lines.";return;}
                wordToggle.IsEnabled=false;
                if(byWord)
                {
                    lineStarts=new HashSet<int>();
                    spaces=new HashSet<int>();
                    var tokens=new List<string>();
                    foreach(var line in lines)
                    {
                        lineStarts.Add(tokens.Count);
                        foreach(var token in EastAsian.Split(line))
                        {
                            if(token.Space)spaces.Add(tokens.Count);
                            tokens.Add(token.Text);
                        }
                    }
                    words=tokens.ToArray();
                }
                else words=lines;
                input.Visibility=Visibility.Collapsed;list.Visibility=Visibility.Visible;
                list.ItemsSource=byWord?words.Select((w,i)=>(i+1)+"     "+w).ToArray():words;
                list.SelectedIndex=0;start.Content="Stamp   ·   Space";
                instructions.Text=byWord?"Press Space for each highlighted word. Backspace undoes the last tap. Only stamped words are kept.":
                    "Press Space when the highlighted line begins. Backspace undoes the last tap. Only stamped lines are kept.";
                start.Focus();
            });
            var buttons=Pair(start,Row(undo,finish),53);
            bottom.Children.Add(buttons);
            dialog.PreviewKeyDown+=(sender,e)=>{
                if(words==null || (e.Key!=Key.Space && e.Key!=Key.Back))return;
                e.Handled=true;
                if(e.IsRepeat)return;
                if(e.Key==Key.Space)mark();
                else if(undo.IsEnabled)undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            var update=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(80)};
            undo.IsEnabled=finish.IsEnabled=false;
            update.Tick+=delegate {
                if(!valid()){message.Text="Track changed. Close and reopen the timing editor.";buttons.IsEnabled=false;return;}
                buttons.IsEnabled=true;
                if(words==null)return;
                undo.IsEnabled=finish.IsEnabled=times.Count>0;
                bool blocked=times.Count>0 && now()<=times.Last();
                start.IsEnabled=times.Count<words.Length && !blocked;
                message.Text=Time(now())+"     ·     "+times.Count+" of "+words.Length+" stamped"+
                    (blocked?"    ·    Advance playback or undo":initial!=null && !clock.Playing?"    ·    Paused":"");
                if(list.SelectedIndex!=times.Count && times.Count<words.Length)
                {
                    list.SelectedIndex=times.Count;list.ScrollIntoView(list.SelectedItem);
                }
            };
            update.Start();
            dialog.ContentRendered+=delegate {input.Focus();};
            bool accepted=dialog.ShowDialog()==true;
            update.Stop();
            if(!accepted || !valid())return;
            try
            {
                var text=TimedText(words,times,lineStarts,spaces);
                UseLyrics(text,new Lyrics(text),"Timed lyrics");
            }
            catch(Exception e){status.Text=e.Message;}
        }
    }
}
