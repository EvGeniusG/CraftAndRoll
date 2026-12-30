using System;
using System.IO;
using System.Text;

namespace CraftAndRoll
{
    // Alternating slots keep the last valid save intact if a write is
    // interrupted. Demo credits and Play receipts use separate files.
    sealed class Notebook
    {
        readonly string directory,channel;
        long generation;
        int active;

        public Notebook(string directory,bool play)
        {
            this.directory=directory;
            channel=play?"production":"offline";
        }
        string Slot(int n)=>Path.Combine(directory,"workshop-"+channel+"-"+n+".sav");

        public Profile Load(Func<string,Profile> decode)
        {
            Profile profile=null;
            for(int i=0;i<2;i++)
            {
                try
                {
                    if(!File.Exists(Slot(i))) continue;
                    using var stream=File.OpenRead(Slot(i));
                    using var input=new BinaryReader(stream,Encoding.UTF8);
                    if(stream.Length>8*1024*1024 || input.ReadUInt32()!=0x52414343) continue;
                    long id=input.ReadInt64();
                    if(id<=generation) continue;
                    string payload=input.ReadString();
                    if(input.ReadInt64()!=~id || stream.Position!=stream.Length) continue;
                    var decoded=decode(payload);
                    if(decoded==null || decoded.version!=1 || decoded.records==null) continue;
                    generation=id;
                    profile=decoded; active=i;
                }
                catch(Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is ArgumentException)
                {
                    // Ignore the damaged generation and try the other slot.
                }
            }
            return profile;
        }

        public bool Write(string json)
        {
            int target=1-active;
            long id=generation+1;
            try
            {
                Directory.CreateDirectory(directory);
                using(var stream=new FileStream(Slot(target),FileMode.Create,FileAccess.Write,FileShare.None))
                using(var output=new BinaryWriter(stream,Encoding.UTF8))
                {
                    output.Write(0x52414343u);
                    output.Write(id);
                    output.Write(json);
                    output.Write(~id);
                    output.Flush();
                    stream.Flush(true);
                }
                active=target; generation=id;
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                return false;
            }
        }
    }
}
