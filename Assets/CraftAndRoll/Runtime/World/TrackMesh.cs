using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static System.Math;

namespace CraftAndRoll
{
    // Bend every corner of the road into the path before uploading it. One
    // batch contains the boards, book spines, brass tacks and lane markings.
    sealed class TrackMesh : IDisposable
    {
        const int Gold=0xf3a335, Brass=0xb76623, Cream=0xffedc1, Red=0xe13924, Teal=0x05858a;
        static readonly int[] Ice={0xa5dfed,0x89cce2,0xa4ebf6};
        static readonly int[] Pine={0xe59a57,0xeaab67,0xdb8d50,0xe29d5e,0xe7a360};
        static readonly int[] Covers={0xb33425,0x106579,0x2d4378,0xb05f22};
        readonly CoursePath path;
        readonly Track track;
        readonly List<Mesh> owned=new List<Mesh>();
        readonly MaterialPropertyBlock waves=new MaterialPropertyBlock();
        MeshRenderer water;

        sealed class Buffer
        {
            public readonly List<Vector3> position=new List<Vector3>();
            public readonly List<Vector3> normal=new List<Vector3>();
            public readonly List<Vector3> uv=new List<Vector3>();
            public readonly List<Vector2> finish=new List<Vector2>();
            public readonly List<Color32> color=new List<Color32>();
            public readonly List<int> indices=new List<int>();
        }
        // These arrays are discarded once the static buffers are uploaded.
        Buffer deck,pool;

        public TrackMesh(Transform parent,CoursePath path,Trial trial,Material timber)
        {
            this.path=path;
            track=trial.track;
            deck=new Buffer(); pool=new Buffer();
            if(track.room==null)
            {
                for(int i=0;i<track.ground.Count;i++) Plank(track.ground[i],i);
                foreach(var c in trial.cues) Chevron(c);
            }
            for(int i=0;i<track.water.Count;i++) Basin(track.water[i],i);
            if(deck.position.Count!=0) Upload(parent,"Course",deck,timber,false);
            if(pool.position.Count!=0) water=Upload(parent,"Ripple",pool,Art.Require<Material>("Materials/water"),true);
            deck=null; pool=null;
        }

        MeshRenderer Upload(Transform parent,string name,Buffer b,Material surface,bool liquid)
        {
            var mesh=new Mesh {name=name, indexFormat=b.position.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            owned.Add(mesh);
            mesh.SetVertices(b.position);
            mesh.SetUVs(0,b.uv);
            if(!liquid)
            {
                mesh.SetNormals(b.normal);
                mesh.SetUVs(1,b.finish);
                mesh.SetColors(b.color);
            }
            mesh.SetTriangles(b.indices,0);
            if(liquid)
            {
                var bounds=mesh.bounds;
                bounds.Expand(.4f); mesh.bounds=bounds;
            }
            mesh.UploadMeshData(true);
            var obj=Art.Group(parent,name).gameObject;
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=obj.AddComponent<MeshRenderer>();
            draw.sharedMaterial=surface;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=!liquid;
            draw.lightProbeUsage=LightProbeUsage.Off;
            draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return draw;
        }

        public void Wake(Replay.Frame frame)
        {
            if(!water) return;
            waves.SetFloat("_Seconds",(float)frame.time);
            waves.SetVector("_Boat",new Vector4((float)frame.position.x,(float)frame.position.z,
                frame.wet?(float)Min(1,.21+.124*Abs(frame.speed)):0,0));
            water.SetPropertyBlock(waves);
        }

        public void Dispose()
        {
            foreach(var mesh in owned) Art.Remove(mesh);
            owned.Clear();
        }

        static void Face(Buffer b,int a,int e,int c,int d)
        {
            b.indices.Add(a); b.indices.Add(c); b.indices.Add(e);
            b.indices.Add(c); b.indices.Add(a); b.indices.Add(d);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tint,int gloss)
        {
            int n=deck.position.Count;
            var normal=Vector3.Cross(c-a,b-a).normalized;
            var color=new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255);
            var finish=new Vector2(gloss,0);
            deck.position.Add(a); deck.position.Add(b); deck.position.Add(c); deck.position.Add(d);
            for(int j=0;j<4;j++) { deck.color.Add(color); deck.finish.Add(finish); deck.normal.Add(normal); }
            deck.uv.Add(Vector3.zero); deck.uv.Add(Vector3.up);
            deck.uv.Add(new Vector3(1,1,0)); deck.uv.Add(Vector3.right);
            Face(deck,n,n+1,n+2,n+3);
        }

        void Board(double x,double y,double z,double w,double h,double d,int tint,int gloss=1,
                   double slope=0,bool stripe=false,double rake=0)
        {
            var u=new V(w/2,slope*w/2,0);
            var v=new V(rake*d/2,0,d/2);
            var top=new V(x,y+h/2,z);
            var a=path.At(top-u-v).Vec(); var b=path.At(top-u+v).Vec();
            var c=path.At(top+u+v).Vec(); var e=path.At(top+u-v).Vec();
            Quad(a,b,c,e,tint,gloss);
            if(stripe) return;
            var drop=Vector3.down*(float)h;
            Quad(b,a,a+drop,b+drop,tint,gloss);
            Quad(c,b,b+drop,c+drop,tint,gloss);
            Quad(e,c,c+drop,e+drop,tint,gloss);
            Quad(a,e,e+drop,a+drop,tint,gloss);
            Quad(a+drop,e+drop,c+drop,b+drop,tint,gloss);
        }

        void Plank(Slab slab,int index)
        {
            double w=slab.width;
            int n=Max(2,(int)Round(w/1.49));
            double width=w/n;
            var colors=slab.ice?Ice:Pine;
            if(index>0)
            {
                var prev=track.ground[index-1];
                var before=prev.Height(prev.b);
                double delta=slab.h-before;
                if(Abs(slab.a-prev.b)<.001 && Abs(delta)>.668 && Abs(delta)<.97)
                {
                    int tone=Covers[index%4];
                    double sign=Sign(delta);
                    double center=slab.h-delta/2;
                    Board(slab.a+.026*sign,center,slab.z,.216,Abs(delta),w-.132,tone);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Board(slab.a+.298*sign,center+s*(Abs(delta)*.5-.091),slab.z,.62,.143,w,tone);
                        for(int j=0;j<2;j++)
                            Board(slab.a-.086*sign,center,slab.z+s*(3.85+.4*j),.047,Abs(delta)-.084,.144,Gold,3);
                    }
                }
            }
            int count=(int)Ceiling((slab.b-slab.a)/2.37);
            double length=(slab.b-slab.a)/count;
            for(int i=0;i<count;i++)
            {
                double x=slab.a+length*(i+.5), y=slab.Height(x);
                Board(x,y-.469,slab.z,length,.567,w,slab.ice?0x457e9a:0x884022,1,slab.k);
                for(int j=0;j<n;j++)
                {
                    double z=slab.z-w*.5+width*(j+.5);
                    Board(x,y-.116,z,length-.018,.224,width-.019,colors[(index*3+j)%colors.Length],1,slab.k);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    double outside=slab.z+side*(w*.5-.078);
                    Board(x,y-.029,outside,length,.218,.173,slab.ice?0x24779f:0x04706e,2,slab.k);
                    Board(x,y+.014,outside-side*.176,length,.02,.055,Cream,6,slab.k,true);
                    Board(x,y+.091,outside,length*.35,.032,.141,0xffcf72,6,slab.k,true);
                    Board(x,y+.016,outside-side*.361,.094,.03,.096,Brass,3,slab.k,true);
                    if(w>6) Board(x,y+.011,slab.z+side*Track.Lane*.5,length*.38,.008,.072,0xffefb5,6,slab.k,true);
                    if(x>=0 && Floor((x-length/2)/2.3)%3==0)
                    {
                        double z=slab.z+side*(w*.5-1.228);
                        Board(x,-7+y/2,z,.64,13+y,1.08,0x79391e);
                        Board(x,y-.832,z,.816,.349,1.368,0xbd6d38);
                    }
                }
            }
        }

        void Chevron(Cue cue)
        {
            int c=cue.action==Part.Eject?Red:cue.action==Part.Rocket?0xff8a26:Teal;
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<3;i++)
                {
                    double x=cue.x+i*.688-.907;
                    double surface=track.Surface(x);
                    if(surface<-20) continue;
                    Board(x,surface+.063,side*2.08,.31,.033,4.7,c,2,track.FloorAt(x)?.k??0,true,side*.408);
                }
        }

        void Basin(Water span,int index)
        {
            const double half=Track.Half;
            double y=span.y,length=span.b-span.a;
            int n=(int)Ceiling(length/.58);
            const int bands=20;
            int start=pool.position.Count;
            for(int i=0;i<=n;i++)
            {
                double x=span.a+length*i/n;
                for(int j=0;j<=bands;j++)
                {
                    double z=half*(2.0*j/bands-1);
                    pool.position.Add(path.At(new V(x,y,z)).Vec());
                    pool.uv.Add(new Vector3((float)x,(float)z,(float)span.flow));
                    int k=start+i*(bands+1)+j;
                    if(i<n && j<bands) Face(pool,k,k+1,k+bands+2,k+bands+1);
                }
            }
            int tiles=(int)Ceiling(length/1.49);
            double w=length/tiles;
            for(int j=0;j<tiles;j++)
            {
                double x=span.a+w*(j+.5);
                Board(x,y-2.27,0,w+.012,.21,2*half+.8,0x114265,6);
                for(int side=-1;side<=1;side+=2)
                {
                    double z=(half+.22)*side;
                    Board(x,y-1.026,z,w+.012,2.573,.502,0x116c8b,2);
                    Board(x,y-.352,z,w+.012,.129,.538,Cream,0);
                    Board(x,y+.235,z,w-.023,.256,.632,(j+index)%2==1?Red:Cream,2);
                    if(j%3==0)
                    {
                        Board(x,y+.382,z,.36,.733,.36,0x2266a1,3);
                        Board(x,y+.78,z,.41,.073,.41,Brass,3);
                        Board(x,y+.86,z,.24,.127,.24,0xffd98b,5);
                    }
                    if(j%6==0) Board(x,y-2.35-(10+y)/2,4.52*side,.74,10+y,.782,0x76361e);
                    if(span.flow!=0 && j%3==1) Board(x,y+.077,.672*side,.234,.053,1.581,0xfff0a2,2,0,true,side*.76);
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                int i=index+side;
                if(i>=0 && i<track.water.Count && (side<0?track.water[i].b==span.a:track.water[i].a==span.b)) continue;
                double x=side<0?span.a:span.b;
                bool bank=track.ground.Exists(g=>side<0?g.b==x:g.a==x);
                Board(x,y-(bank?2.176:1.027),0,.21,bank?.261:2.564,half*2,Teal,6);
            }
        }
    }
}
