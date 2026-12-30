using System;
using System.Collections.Generic;
using System.Text;

namespace CraftAndRoll
{
    // Advance widths from the two bundled font instances, in thousandths of
    // an em. Text reflows identically in a player and in the layout tests.
    static class Typography
    {
        static readonly int[] Sans={
            279,260,481,600,600,954,745,256,382,382,454,600,260,440,260,331,600,600,
            600,600,600,600,600,600,600,600,260,260,600,600,600,468,952,753,695,684,
            774,605,570,742,780,297,372,688,573,876,753,796,664,796,696,641,632,743,
            727,1120,685,631,615,377,331,377,600,500,388,557,610,478,610,549,382,615,
            595,268,273,558,333,889,595,589,610,610,412,492,404,590,534,861,559,533,
            480,414,302,414,600,753,681,695,569,811,605,1041,632,753,753,695,758,876,
            780,796,772,664,684,632,671,908,685,824,708,1080,1131,816,928,681,684,1067,
            699,573,604,581,470,633,564,852,533,616,616,579,610,700,620,604,617,626,
            494,490,549,864,575,638,587,851,884,645,803,563,523,844,574
        };
        static readonly int[] Serif={
            263,258,326,871,588,904,670,188,296,296,533,530,250,471,233,699,636,406,
            533,560,547,540,575,469,572,576,250,267,530,530,530,503,793,668,661,688,
            759,624,571,754,807,387,451,712,604,972,773,769,639,770,686,598,650,760,
            708,1016,699,667,604,386,699,386,823,832,524,524,573,518,596,538,369,557,
            621,327,302,594,312,920,638,566,601,573,480,485,413,618,538,811,548,551,
            514,368,259,368,530,668,661,661,571,745,624,1037,649,819,819,712,787,972,
            807,769,792,639,688,650,658,857,699,813,737,1100,1111,764,961,634,689,1119,
            736,524,566,579,496,668,538,889,526,658,658,594,671,800,666,566,661,601,
            518,523,551,798,548,684,597,904,927,645,858,569,536,866,591
        };
        static int Advance(char c,bool serif)
        {
            if(c=='\u00a0') c=' ';
            if(c=='Ё') c='Е';
            if(c=='ё') c='е';
            int i=c>=' ' && c<='~'?c-32:c>='А' && c<='я'?c-'А'+95:-1;
            return i>=0?(serif?Serif[i]:Sans[i]):c=='·'?321:c=='«'||c=='»'?540:c=='×'?589:817;
        }
        public static float Width(string text,float size,bool serif=false)
        {
            int w=0,best=0;
            foreach(char c in text)
            {
                if(c=='\n') { best=Math.Max(best,w); w=0; }
                else w+=Advance(c,serif);
            }
            return Math.Max(w,best)*size*.001f;
        }

        static readonly Dictionary<(string,int,int,bool),string> wrapped=new Dictionary<(string,int,int,bool),string>();
        public static string Wrap(string text,float width,int size,bool serif=false)
        {
            if(string.IsNullOrEmpty(text)) return "";
            var id=(text,(int)width,size,serif);
            if(wrapped.TryGetValue(id,out string cached)) return cached;
            if(wrapped.Count>512) wrapped.Clear();
            int limit=(int)(width*976/size);
            var result=new StringBuilder(text.Length+8);
            int start=0,space=-1,row=0;
            for(int i=0;i<text.Length;i++)
            {
                char c=text[i];
                if(c==' ') space=i;
                row+=Advance(c,serif);
                if(c!='\n' && row<=limit) continue;
                int end=c=='\n'?i:space>=start?space:Math.Max(start+1,i);
                result.Append(text,start,end-start).Append('\n');
                start=end+(end<text.Length && (text[end]==' ' || text[end]=='\n')?1:0);
                i=start-1; row=0; space=-1;
            }
            result.Append(text,start,text.Length-start);
            return wrapped[id]=result.ToString();
        }
        public static int Lines(string text)
        {
            int n=1;
            for(int i=0;i<text.Length;i++) if(text[i]=='\n') n++;
            return n;
        }
    }
}
