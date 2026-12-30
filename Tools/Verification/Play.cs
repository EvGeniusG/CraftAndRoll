using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CraftAndRoll.Editor;

internal static partial class Program
{
    static void PlayBuild()
    {
        string dir=Directory.CreateTempSubdirectory("craft-gradle").FullName;
        try
        {
            string library=Path.Combine(dir,"unityLibrary");
            Directory.CreateDirectory(library);
            string Write(string path,string content)
            {
                string file=Path.Combine(dir,path);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file,content);
                return file;
            }
            string gradle=Write("unityLibrary/build.gradle","apply plugin: 'com.android.library'\ndependencies {}\n");
            string proguard=Write("unityLibrary/proguard-unity.txt","# Unity");
            string properties=Write("gradle.properties","org.gradle.parallel=true\n");
            XNamespace android="http://schemas.android.com/apk/res/android";
            string manifest=Write("launcher/src/main/AndroidManifest.xml",
                "<manifest xmlns:android=\""+android+"\"><application android:label=\"Game\" /></manifest>");
            string wire=File.ReadAllText("Tools/Play/Channel.java");
            PlayExport.Apply(library,wire,_=>null);
            string java=Directory.GetFiles(dir,"*.java",SearchOption.AllDirectories).Single();
            var docs=new[]{java,manifest,gradle,properties,proguard};
            string[] Snapshot()=>docs.Select(File.ReadAllText).ToArray();
            var first=Snapshot();
            PlayExport.Apply(library,wire,_=>null);
            Check(first.SequenceEqual(Snapshot()),"incremental Android export must be stable");
            Check(!first[0].Contains("@CRAFT_") && first[0].Contains("UnityPlayer.UnitySendMessage"),"complete Unity Play bridge");
            Check(first[2].Contains("billing:8.0.0") && first[3].Contains("android.useAndroidX=true") &&
                first[4].Contains("billing.Channel"),"Play dependencies");
            var document=XDocument.Load(manifest);
            var app=document.Root.Element("application");
            Check((string)app.Attribute(android+"label")=="Game" &&
                ((string)app.Element("meta-data").Attribute(android+"value")).EndsWith("~3347511713"),"AdMob test application");
            Check(document.Root.Elements("uses-permission").Any(e=>(string)e.Attribute(android+"name")=="com.google.android.gms.permission.AD_ID"
                && (string)e.Attribute(XName.Get("node","http://schemas.android.com/tools"))=="remove"),"remove advertising ID permission");
            bool refused=false;
            try { PlayExport.Apply(library,wire,_=>"invalid"); } catch(FormatException) { refused=true; }
            Check(refused && first.SequenceEqual(Snapshot()),"invalid unit ids rejected before touching Gradle");
            PlayExport.Apply(library,null,null);
            Check(!File.Exists(java) && !File.ReadAllText(gradle).Contains("billing") && !File.ReadAllText(properties).Contains("AndroidX") &&
                !File.ReadAllText(proguard).Contains("billing") && !File.ReadAllText(manifest).Contains("permission") &&
                XDocument.Load(manifest).Descendants("meta-data").Count()==0,"no lingering services after offline export");
        }
        finally { Directory.Delete(dir,true); }
    }
}
