using System;
using System.IO;
using System.Linq;
using CraftAndRoll.Editor;

internal static partial class Program
{
    const string Assets="Assets/CraftAndRoll/Resources/";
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
        foreach(var item in data.items.Values) Check(File.Exists(Assets+"Icons/"+item.icon+".png"),item.id+" icon");
        Console.WriteLine($"GLB {files} models, {verts} vertices, {tri} triangles");
    }
}
