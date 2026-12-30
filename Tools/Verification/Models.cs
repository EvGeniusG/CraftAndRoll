using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CraftAndRoll.Editor;

internal static partial class Program
{
    const string Assets="Assets/CraftAndRoll/Resources/";
    static readonly HashSet<string> sprites=new HashSet<string>();
    static void Models()
    {
        int files=0,verts=0,tri=0;
        var list=Directory.GetFiles(Assets+"Models","*.glb");
        foreach(var file in list)
        {
            var id=Path.GetFileNameWithoutExtension(file);
            var model=BinaryModel.Load(file,Read<BinaryModel>);
            files++;
            int meshCount=0;
            Check(model.nodes[0].name==id,id+" root");
            Check(model.nodes.Select(v=>v.name).Distinct().Count()==model.nodes.Length,id+" names");
            Check(model.nodes.SelectMany(n=>n.children??Array.Empty<int>()).Distinct().Count()==model.nodes.Length-1,id+" hierarchy");
            foreach(var node in model.nodes)
            {
                var mesh=model.MeshOf(node);
                if(mesh==null) continue;
                meshCount++;
                foreach(var primitive in mesh.primitives)
                {
                    var draw=new BinaryModel.Draw(model,primitive);
                    int n=draw.positions.count;
                    bool valid=true;
                    for(int i=0;i<draw.indices.count;i++)
                        if(draw.indices.Index(i)<0 || draw.indices.Index(i)>=n) valid=false;
                    for(int i=0;i<n;i++)
                    {
                        double length=0;
                        for(int a=0;a<3;a++)
                        {
                            double value=draw.normals.Get(i,a);
                            length+=value*value;
                            if(!float.IsFinite(draw.positions.Get(i,a))) valid=false;
                        }
                        if(Math.Abs(length-1)>.0001 || draw.finish.Get(i,0)>.76f) valid=false;
                    }
                    Check(valid,id+" mesh bounds and normals");
                    tri+=draw.indices.count/3; verts+=n;
                }
            }
            Check(meshCount==model.meshes.Length,id+" number of imported meshes");
            void Has(string name)=>Check(model.nodes.Any(n=>n.name==name),id+" rig "+name);
            if(id.StartsWith("pilot-")) foreach(var n in new[]{"head","bust","eye0","eye1","arm0","arm1","leg0","leg1","scarf"}) Has(n);
            if(id=="seat") {Has("back");Has("key");}
            if(id=="bedroom") foreach(var n in new[]{"roof","desk","wall0","wall1","wall2","wall3","floor","toys","bed"}) Has(n);
            if(id=="wheel" || id=="hub" || id=="leg") {Has("wheel0");Has("wheel1");}
            if(id=="tread") for(int i=0;i<6;i++) Has("wheel"+i);
            if(id=="leg") foreach(string p in new[]{"upper","lower","foot"}) {Has(p+0);Has(p+1);}
            if(id=="rotor" || id=="prop" || id=="screw") {Has("blade0");Has("blade1");}
            if(id=="piston" || id=="hinge" || id=="spring" || id=="glove") Has("act");
            if(id=="piston") Has("rodUnit");
        }
        foreach(var t in data.parts) Check(File.Exists(Assets+"Models/"+t.id+".glb"),t.id+" model");
        var meta=File.ReadAllText(Assets+"Interface.png.meta").Replace("\r","");
        var atlas=File.ReadAllBytes(Assets+"Interface.png");
        int Size(int at)=>atlas[at]*16777216+atlas[at+1]*65536+atlas[at+2]*256+atlas[at+3];
        int w=Size(16),h=Size(20);
        var used=new bool[w*h];
        foreach(Match match in Regex.Matches(meta,@"name: (\S+)\s+rect:\s+serializedVersion: 2\s+x: (\d+)\s+y: (\d+)\s+width: (\d+)\s+height: (\d+)"))
        {
            string key=match.Groups[1].Value;
            Check(sprites.Add(key),"Duplicate sprite "+key);
            int At(int i)=>int.Parse(match.Groups[i].Value);
            int x=At(2),y=At(3),x1=x+At(4),y1=y+At(5);
            Check(x1<=w && y1<=h && x1>x && y1>y,"Atlas bounds "+key);
            for(int j=y;j<y1;j++) for(int i=x;i<x1;i++)
            {
                if(used[i+j*w]) throw new Exception("Atlas overlap "+key);
                used[i+j*w]=true;
            }
        }
        foreach(var item in data.items.Values) Check(sprites.Contains(item.icon),item.id+" icon");
        foreach(var plan in data.plans) Check(sprites.Contains("plan-"+plan.slug),plan.slug+" thumbnail");
        for(int i=0;i<data.uniforms.Length;i++) Check(sprites.Contains("style-"+i),"Style "+i);
        Console.WriteLine($"UI {sprites.Count} sprites, {w}x{h} atlas");
        Console.WriteLine($"GLB {files} models, {verts} vertices, {tri} triangles");
    }
}
