using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace Lyricify
{
    internal enum Script { Other, Simplified, Traditional, Japanese }

    internal static class EastAsian
    {
        internal static readonly string[][] Faces={
            new[]{"ZCOOL QingKe HuangYou","Ma Shan Zheng","Chocolate Classical Sans"},
            new[]{"Chocolate Classical Sans","Iansui"},
            new[]{"Zen Maru Gothic","Yuji Syuku","Dela Gothic One"}
        };
        static readonly Regex Kana=new Regex(@"[\u3041-\u3096\u30a1-\u30fa\u31f0-\u31ff\uff66-\uff9d]");
        static readonly Regex Han=new Regex(@"[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff]|[\ud840-\ud88f][\udc00-\udfff]");
        static readonly Regex Pieces=new Regex(@"\S+");
        const string Opening="「『（【《〈〔“‘〖［";
        const string Attached="」』）、。！？：；，．～…、・ー〜々】》〉〕”’〗］!?.,:;~ぁぃぅぇぉゃゅょゎァィゥェォャュョヮヵヶﾞﾟｧｨｩｪｫｬｭｮｰ";
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int LCMapStringEx(string locale,uint flags,string source,int length,StringBuilder dest,int size,IntPtr version,IntPtr reserved,IntPtr param);

        // Compare Windows' regional equivalents for script hints only. Display the original.
        static bool Converts(string text,uint flags)
        {
            var buffer=new StringBuilder(text.Length*2+4);
            int n=LCMapStringEx("zh-CN",flags,text,text.Length,buffer,buffer.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            return n>0 && buffer.ToString()!=text;
        }

        internal static Script Detect(string text,Script context=Script.Other)
        {
            if(string.IsNullOrEmpty(text))return Script.Other;
            if(Kana.IsMatch(text))return Script.Japanese;
            if(!Han.IsMatch(text))return Script.Other;
            if(context==Script.Japanese)return context;
            if(Converts(text,0x02000000))return Script.Traditional;
            if(Converts(text,0x04000000))return Script.Simplified;
            return context==Script.Traditional?context:Script.Simplified;
        }

        internal static Script Context(IEnumerable<Cue> cues)
        {
            int jp=0,zh=0,tc=0;
            foreach(var cue in cues)
            {
                cue.Script=Detect(cue.Text);
                if(cue.Script==Script.Japanese)jp++;
                else if(cue.Script!=Script.Other){zh++;if(cue.Script==Script.Traditional)tc++;}
            }
            return jp>0 && jp>=zh?Script.Japanese:tc>0 && tc*2>=zh?Script.Traditional:Script.Other;
        }

        internal static Script Resolve(Script script,Settings s)
        {
            return script==Script.Other||s.ScriptOverride==0?script:(Script)s.ScriptOverride;
        }

        // UTF-8 and BOM-tagged Unicode take precedence over the regional legacy encoding.
        internal static string ReadFile(string path,int preference)
        {
            try {return System.IO.File.ReadAllText(path,new UTF8Encoding(false,true));}
            catch(DecoderFallbackException)
            {
                if(preference==0)throw new FormatException("Legacy LRC file. Choose a language in Fonts, then import again.");
                int codepage=preference==1?54936:preference==2?950:932;
                var encoding=Encoding.GetEncoding(codepage,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
                return System.IO.File.ReadAllText(path,encoding);
            }
        }

        internal static System.Windows.FontWeight Weight(Settings s,FontFamily font)
        {
            return s.Bold && !font.Source.Contains("Dela Gothic One") && !font.Source.Contains("ZCOOL QingKe HuangYou")
                ?System.Windows.FontWeights.Bold:System.Windows.FontWeights.Normal;
        }

        internal static string Pick(Script script,Settings s)
        {
            int index=(int)script-1;
            string[] options=Faces[index];
            int choice=s.ScriptFonts[index];
            if(choice>0)return options[choice-1];
            if(options.Contains(s.Typeface))return s.Typeface;
            if(new[]{"Caveat Brush","Lobster","Cinzel Decorative","Yuji Syuku","Ma Shan Zheng","Iansui"}.Contains(s.Typeface))return options[1];
            if(script==Script.Japanese && new[]{"Black Ops One","Bungee","Anton","Dela Gothic One"}.Contains(s.Typeface))return options[2];
            return options[0];
        }

        static readonly Dictionary<string,FontFamily> cache=new Dictionary<string,FontFamily>();
        internal static FontFamily Face(Script script,Settings s,bool secondary=false)
        {
            script=Resolve(script,s);
            if(script==Script.Other)
                return secondary && Lettering.IsDisplay(s.Typeface)?new FontFamily("Segoe UI"):Lettering.Family(s.Typeface);
            return Regional(script,secondary?Faces[(int)script-1][0]:Pick(script,s));
        }

        internal static FontFamily Regional(Script script,string name)
        {
            string key=script+"|"+name;
            FontFamily f;
            if(cache.TryGetValue(key,out f))return f;
            string backup=script==Script.Japanese?"Yu Gothic":script==Script.Traditional?"Microsoft JhengHei":"Microsoft YaHei";
            var path=new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Fonts")+System.IO.Path.DirectorySeparatorChar);
            var chain=new[]{name,Faces[(int)script-1][0],"Chocolate Classical Sans"}.Distinct().Select(x=>"./#"+x);
            f=new FontFamily(path,string.Join(", ",chain)+", "+backup+", Segoe UI");
            cache.Add(key,f);
            return f;
        }

        // With no explicit markers, group small kana, punctuation and combining marks
        // with the neighboring character. Keep Latin words intact in bilingual lines.
        internal static IEnumerable<Word> Split(string part,bool preservePhrases=false)
        {
            foreach(Match m in Pieces.Matches(part))
            {
                string value=m.Value;
                bool space=m.Index>0;
                if(preservePhrases || (!Han.IsMatch(value) && !Kana.IsMatch(value)))
                {
                    yield return new Word{Text=value,Space=space};
                    continue;
                }
                var elements=StringInfo.GetTextElementEnumerator(value);
                var pending=new StringBuilder();
                bool latin=false,opening=false;
                while(elements.MoveNext())
                {
                    string el=elements.GetTextElement();
                    int code=char.IsSurrogatePair(el,0)?char.ConvertToUtf32(el,0):el[0];
                    bool open=Opening.IndexOf(el[0])>=0;
                    bool attached=Attached.IndexOf(el[0])>=0 || (code>=0xe0100 && code<=0xe01ef);
                    bool western=!open && !attached && !Han.IsMatch(el) && !Kana.IsMatch(el);
                    if(pending.Length>0 && !opening && !attached && !(latin && western))
                    {
                        yield return new Word{Text=pending.ToString(),Space=space};
                        pending.Clear();space=false;
                    }
                    pending.Append(el);
                    opening=open;
                    if(!attached)latin=western;
                }
                if(pending.Length>0)yield return new Word{Text=pending.ToString(),Space=space};
            }
        }
    }
}
