using System;
using System.IO;
using System.Text;

namespace CraftAndRoll.Editor
{
    // Narrow, import-time reader for the project's unskinned GLB files. The
    // player only instantiates ordinary Unity meshes. No glTF library on device.
    [Serializable]
    public sealed class BinaryModel
    {
        [Serializable] public sealed class Node
        {
            public string name;
            public int[] children;
            public float[] translation,rotation,scale;
            public int mesh;
        }
        [Serializable] public sealed class Surface { public string name; }
        [Serializable] public sealed class MeshDef { public string name; public Primitive[] primitives; }
        [Serializable] public sealed class Primitive { public int material,indices,mode; public Layout attributes; }
        [Serializable] public sealed class Layout { public int POSITION,NORMAL,COLOR_0,TEXCOORD_0,TEXCOORD_1; }
        [Serializable] public sealed class View { public int byteOffset,byteLength,byteStride; }
        [Serializable] public sealed class Accessor
        {
            public int bufferView,byteOffset,componentType,count;
            public bool normalized;
            public string type;
        }
        public Node[] nodes;
        public MeshDef[] meshes;
        public Surface[] materials;
        public View[] bufferViews;
        public Accessor[] accessors;
        [NonSerialized] byte[] bytes;
        [NonSerialized] int first;

        static void Require(bool ok,string reason)
        {
            if(!ok) throw new InvalidDataException(reason);
        }

        public static BinaryModel Load(string path,Func<string,BinaryModel> deserialize)
        {
            byte[] data=File.ReadAllBytes(path);
            int Word(int i) => BitConverter.ToInt32(data,i);
            Require(BitConverter.IsLittleEndian && data.Length>=28 && Word(0)==0x46546c67 && Word(4)==2 &&
                Word(8)==data.Length && Word(16)==0x4e4f534a,"Expected GLB 2.0 with a JSON header");
            int size=Word(12);
            Require(size>0 && size<=data.Length-28 && Word(24+size)==0x004e4942 &&
                Word(20+size)==data.Length-size-28,"Missing GLB binary chunk");
            var model=deserialize(Encoding.UTF8.GetString(data,20,size));
            model.bytes=data; model.first=size+28;
            Require(model.nodes.Length>0 && model.meshes.Length>0,"Model has no root or mesh");
            foreach(var node in model.nodes)
                if(node.children!=null) foreach(int child in node.children)
                    Require(child>0 && child<model.nodes.Length,"Bad child index");
            return model;
        }

        // Mesh and joint names are paired by the exporter. Checking the name also
        // distinguishes nodes without meshes from a zero-based mesh reference.
        public MeshDef MeshOf(Node n)
        {
            if(n.mesh<0 || n.mesh>=meshes.Length || meshes[n.mesh].name!=n.name) return null;
            return meshes[n.mesh];
        }

        public readonly struct Stream
        {
            readonly byte[] data;
            readonly int start,step,size,type;
            public readonly int count;
            public Stream(BinaryModel model,int id,string format)
            {
                data=model.bytes;
                var a=model.accessors[id];
                var b=model.bufferViews[a.bufferView];
                int elements=format=="VEC4"?4:format=="VEC3"?3:format=="VEC2"?2:1;
                Require(a.type==format && a.count>0,"Bad attribute dimensions");
                type=a.componentType;
                Require(elements==1?type==5123 || type==5125:type==5126 || type==5123 && a.normalized,"Unexpected component encoding");
                size=type==5123?2:4;
                count=a.count;
                step=b.byteStride==0?size*elements:b.byteStride;
                Require(b.byteOffset>=0 && a.byteOffset>=0 && step>=size*elements &&
                    a.byteOffset+(long)(count-1)*step+size*elements<=b.byteLength &&
                    model.first+(long)b.byteOffset+b.byteLength<=data.Length,"Attribute outside binary data");
                start=model.first+b.byteOffset+a.byteOffset;
            }
            public int Index(int i) => size==2?BitConverter.ToUInt16(data,start+step*i):BitConverter.ToInt32(data,start+step*i);
            public float Get(int i,int component)
            {
                int at=start+step*i+size*component;
                return type==5123?BitConverter.ToUInt16(data,at)/65535f:BitConverter.ToSingle(data,at);
            }
        }

        public readonly struct Draw
        {
            public readonly Stream positions,normals,colors,uv,finish,indices;
            public readonly string material;
            public Draw(BinaryModel model,Primitive p)
            {
                Require(p.mode==4,"Expected triangles");
                var a=p.attributes;
                positions=new Stream(model,a.POSITION,"VEC3");
                normals=new Stream(model,a.NORMAL,"VEC3");
                colors=new Stream(model,a.COLOR_0,"VEC4");
                uv=new Stream(model,a.TEXCOORD_0,"VEC2");
                finish=new Stream(model,a.TEXCOORD_1,"VEC2");
                indices=new Stream(model,p.indices,"SCALAR");
                material=model.materials[p.material].name;
                Require(indices.count%3==0 && positions.count==normals.count && positions.count==colors.count &&
                    positions.count==uv.count && positions.count==finish.count,"Incomplete triangle list");
            }
        }
    }
}
