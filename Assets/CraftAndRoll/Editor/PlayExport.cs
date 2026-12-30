using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CraftAndRoll.Editor
{
    // Called on Unity's generated Gradle project only. Reapplying it is safe on
    // incremental exports, including when switching back to the offline target.
    internal static class PlayExport
    {
        const string Bridge="src/main/java/com/evgeniusg/craftandroll/billing/Channel.java";
        const string Marker="// CraftAndRoll generated channel";
        const string Dependencies=@"dependencies {
    implementation 'com.android.billingclient:billing:8.0.0'
    implementation 'com.google.android.gms:play-services-ads:24.5.0'
    implementation 'com.google.android.ump:user-messaging-platform:3.2.0'
}";
        const string Keep=@"-keep class com.evgeniusg.craftandroll.billing.Channel { public *; }";
        const string Demo="ca-app-pub-3940256099942544";
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false);

        static string Unit(Func<string,string> get,string name,string fallback,bool app=false)
        {
            var value=get("CRAFT_"+name);
            if(string.IsNullOrEmpty(value)) return Demo+fallback;
            if(!Regex.IsMatch(value,@"\Aca-app-pub-[0-9]{16}"+(app?"~":"/")+@"[0-9]{10}\z"))
                throw new FormatException("Invalid AdMob identifier in CRAFT_"+name);
            return value;
        }

        static void Set(string file,string content)
        {
            if(File.Exists(file) && File.ReadAllText(file)==content) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file,content,Utf8);
        }

        static void Block(string path,string comment,string body,bool enabled)
        {
            if(!enabled && !File.Exists(path)) return;
            string original=File.ReadAllText(path);
            string start=comment+" CraftAndRoll begin",end=comment+" CraftAndRoll end";
            string clean=Regex.Replace(original,@"\r?\n"+Regex.Escape(start)+@"\r?\n.*?\r?\n"+Regex.Escape(end)+@"\r?\n",
                "",RegexOptions.Singleline);
            if(clean.Contains(start)) throw new InvalidDataException("Incomplete generated block in "+path);
            if(body=="android.useAndroidX=true" && Regex.IsMatch(clean,@"(?m)^\s*android\.useAndroidX\s*=\s*true\s*$"))
                enabled=false;
            Set(path,enabled?clean+"\n"+start+"\n"+body+"\n"+end+"\n":clean);
        }

        static void Manifest(string path,string appId)
        {
            const string begin="<!-- CraftAndRoll begin -->", end="<!-- CraftAndRoll end -->";
            string original=File.ReadAllText(path);
            string xml=Regex.Replace(original,@"\r?\n *"+begin+".*?"+end,"",RegexOptions.Singleline);
            if(xml.Contains(begin)) throw new InvalidDataException("Incomplete generated manifest");
            if(appId!=null)
            {
                const string permissions=@"<uses-permission android:name=""android.permission.INTERNET""/>
    <uses-permission xmlns:tools=""http://schemas.android.com/tools"" android:name=""com.google.android.gms.permission.AD_ID"" tools:node=""remove""/>
    <uses-permission xmlns:tools=""http://schemas.android.com/tools"" android:name=""android.permission.ACCESS_ADSERVICES_AD_ID"" tools:node=""remove""/>
    <uses-permission xmlns:tools=""http://schemas.android.com/tools"" android:name=""android.permission.ACCESS_ADSERVICES_ATTRIBUTION"" tools:node=""remove""/>
    <uses-permission xmlns:tools=""http://schemas.android.com/tools"" android:name=""android.permission.ACCESS_ADSERVICES_TOPICS"" tools:node=""remove""/>";
                int open=xml.IndexOf("<application",StringComparison.Ordinal);
                int tag=open<0?-1:xml.IndexOf('>',open);
                if(tag<0) throw new InvalidDataException("Missing launcher application");
                // Unity sometimes writes a self-closing application tag.
                if(xml[tag-1]=='/')
                {
                    xml=xml.Remove(tag-1,2).Insert(tag-1,"></application>");
                    tag--;
                }
                string metadata="<meta-data android:name=\"com.google.android.gms.ads.APPLICATION_ID\" android:value=\""+appId+"\"/>";
                xml=xml.Insert(tag+1,"\n        "+begin+"\n        "+metadata+"\n        "+end);
                xml=xml.Insert(open,"\n    "+begin+"\n    "+permissions+"\n    "+end);
            }
            if(xml!=original) { XDocument.Parse(xml); Set(path,xml); }
        }

        internal static void Apply(string library,string source,Func<string,string> get)
        {
            bool enabled=source!=null;
            string root=Directory.GetParent(Path.GetFullPath(library).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)).FullName;
            string java=Path.Combine(library,Bridge);
            string appId=null;
            if(enabled)
            {
                appId=Unit(get,"ADS_APP","~3347511713",true);
                source=source.Replace("@CRAFT_INTERSTITIAL@",Unit(get,"INTERSTITIAL","/1033173712"))
                    .Replace("@CRAFT_REWARDED@",Unit(get,"REWARDED","/5224354917"));
                if(source.Contains("@CRAFT_") || !source.Contains("public final class Channel"))
                    throw new InvalidDataException("Invalid Play bridge source");
            }
            if(File.Exists(java) && !File.ReadAllText(java).StartsWith(Marker,StringComparison.Ordinal))
                throw new IOException("An unrelated Java source already exists at "+java);

            string launcher=Path.Combine(root,"launcher/src/main/AndroidManifest.xml");
            if(enabled || File.Exists(launcher)) Manifest(launcher,appId);
            Block(Path.Combine(library,"build.gradle"),"//",Dependencies,enabled);
            Block(Path.Combine(library,"proguard-unity.txt"),"#",Keep,enabled);
            Block(Path.Combine(root,"gradle.properties"),"#","android.useAndroidX=true",enabled);
            if(enabled) Set(java,Marker+"\n"+source);
            else if(File.Exists(java)) File.Delete(java);
        }
    }
}
