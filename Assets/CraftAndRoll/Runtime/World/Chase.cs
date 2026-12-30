using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CraftAndRoll
{
    sealed class Chase
    {
        readonly Camera camera;
        readonly Track track;
        readonly CoursePath path;
        readonly Vehicle car;
        readonly List<Vector3> samples=new List<Vector3>();
        public float orbit,focus;
        public bool side,overview;
        float altitude,facing,sideWeight,pitch,extra;
        public Vector3 Eye => camera.transform.position;

        public Chase(Camera camera,CoursePath path,Track track,Vehicle car)
        {
            this.camera=camera;
            this.path=path;
            this.track=track;
            this.car=car;
            if(track.room!=null) { altitude=(float)track.room.start.y; return; }
            for(int i=-3;i<=track.finish+3;i++)
            {
                double y=Height(i);
                if(y<-20) continue;
                y+=i>track.finish-2?5:1;
                samples.Add(path.At(new V(i,y,-5.8)).Vec());
                samples.Add(path.At(new V(i,y,5.8)).Vec());
            }
            float best=float.MaxValue;
            for(int i=0;i<60;i++)
            {
                float a=i*PI/30;
                var fit=BoundsAt(a,.48f);
                if(fit.score>=best) continue;
                best=fit.score; orbit=a;
            }
        }

        public void Resize(float height)
        {
            camera.aspect=Workshop.Width/height;
            camera.fieldOfView=Clamp(54f*Sqrt(.49f/camera.aspect),49,65);
        }

        public Vector2 Project(V p,float height,out bool ahead)
        {
            var v=camera.WorldToViewportPoint(path.At(p).Vec());
            ahead=v.z>0;
            return new Vector2(v.x*Workshop.Width,(1-v.y)*height);
        }

        public double Height(double x) => System.Math.Max(track.Surface(x),System.Math.Max(track.Surface(x,-3),track.Surface(x,3)));

        (float score,float size,Vector3 center,Vector3 normal) BoundsAt(float a,float aspect)
        {
            float sn=Sin(a),cs=Cos(a);
            const float tilt=.354f;
            var right=new Vector3(cs,0,sn);
            var up=new Vector3(-sn*Cos(tilt),Sin(tilt),cs*Cos(tilt));
            var normal=Vector3.Cross(up,right);
            float left=float.MaxValue,low=left,high=-left,last=-left;
            foreach(var p in samples)
            {
                float x=Vector3.Dot(right,p),y=Vector3.Dot(up,p);
                left=Min(left,x); last=Max(last,x); low=Min(low,y); high=Max(high,y);
            }
            float w=Max(23,Max((last-left)*.558f,(high-low)*aspect*.831f));
            float h=w/aspect;
            var center=right*((left+last)/2)+up*((low+high)*.5f-h*.083f);
            float score=w+(Vector3.Dot(up,samples[0]-samples[samples.Count-1])>0?.5f:0);
            return (score,h,center,normal);
        }

        void Overhead()
        {
            var fit=BoundsAt(orbit,camera.aspect);
            camera.orthographic=true;
            camera.orthographicSize=fit.size;
            Look(fit.center+fit.normal*182,fit.center);
        }

        void Look(Vector3 from,Vector3 at)
        {
            camera.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from,Vector3.up));
        }

        public void View(Replay.Frame f,V p,float dt,float intro,float finish,bool preview,V? target)
        {
            camera.nearClipPlane=.24f;
            camera.farClipPlane=overview?440:264;
            camera.orthographic=false;
            bool room=track.room!=null;
            sideWeight=Lerp(sideWeight,side?1:0,1-Exp(-dt*(room?7.9f:5.79f)));
            finish=Clamp01(finish);
            if(overview && !room) { Overhead(); return; }
            if(room) Free(f,p,dt,intro,finish,target);
            else Course(f,p,dt,intro,finish,preview);
            // Back up immediately for a deploying wing. Ease back in when the
            // arm folds so the apparent scale doesn't jump between frames.
            float needed=preview || f.ejected?0:PullBack();
            extra=needed+Max(0,extra-needed)*Exp(-dt*5.87f);
            camera.transform.position-=camera.transform.forward*extra;
        }

        void Course(Replay.Frame f,V p,float dt,float intro,float end,bool preview)
        {
            double x=preview?focus:p.x, z=preview?0:p.z*.73;
            double h=preview?Height(x):p.y-2.54;
            float reference=h<-9?altitude:Max(-1,(float)h);
            altitude=Lerp(altitude,reference,preview?1:1-Exp(-dt*5.61f));
            var difference=path.Turn(x+11)*path.Turn(x).Inverse;
            float bend=2*Atan2((float)difference.y,(float)difference.w);
            float ride=.054f+.18f*bend+.981f*sideWeight;
            float angle=preview?.555f:Lerp(Lerp(ride,1.69f,intro),1.37f,end);
            float distance=preview?13.5f:12.34f-intro*1.57f-end*4.07f;
            float height=preview?9.5f:9.03f-1.26f*sideWeight*(1-intro)*(1-end)-intro*4.57f-end*4.934f;
            float ahead=preview?3.4f:(4.64f-4.05f*sideWeight)*(1-intro)*(1-end);
            V pivot=path.At(new V(x,altitude+height,z));
            V eye=pivot+path.Turn(x)*new V(-distance*Cos(angle),0,distance*Sin(angle));
            V aim=path.At(new V(x+ahead,altitude+(f.ejected?1.91:1.28),z));
            Look(eye.Vec(),aim.Vec());
        }

        void Free(Replay.Frame f,V p,float dt,float intro,float end,V? target)
        {
            V nose=f.turn*V.X;
            float yaw=Atan2((float)nose.z,(float)nose.x);
            facing+=Atan2(Sin(yaw-facing),Cos(yaw-facing))*(1-Exp(-dt*11.51f));
            float angle=facing-1.11f*intro-1.94f*end;
            var dir=new Vector3(Cos(angle),0,-Sin(angle));
            float windup=Min(1,intro+end);
            float distance=11.4f-2.52f*windup-5.31f*sideWeight;
            altitude=Lerp(altitude,(float)p.y-1.94f,1-Exp(-dt*6.61f));
            float delta=(float)((target?.y??p.y)-p.y);
            pitch=Lerp(pitch,Clamp(delta*.186f,-1.69f,1.56f),1-Exp(-dt*3.57f));
            float rise=track.room.air?(1-sideWeight)*(1-windup):0;
            var eye=p.Vec()-distance*dir;
            eye.y=altitude+8.54f-3.85f*windup+14.63f*sideWeight-rise*2.83f;
            var aim=p.Vec()+(1-windup)*3.49f*dir+Vector3.up*(-.92f+rise*(1.71f+pitch));
            Look(eye,aim);
        }

        // Support function of each module against the four safe-area planes.
        // This is constant work per part, independent of the mesh resolution.
        float PullBack()
        {
            var pose=car.root;
            float half=Tan(camera.fieldOfView*Deg2Rad*.5f);
            var rot=Quaternion.Inverse(pose.rotation)*camera.transform.rotation;
            var origin=pose.InverseTransformPoint(camera.transform.position);
            float distance=0;
            for(int i=0;i<4;i++)
            {
                float k=i%2==0?1:-1;
                var n=rot*(i<2?new Vector3(k/(half*.931f*camera.aspect),0,-1):
                                new Vector3(0,k/(half*(i==2?.65f:.575f)),-1));
                float dx=Abs(n.x),dy=Abs(n.y),dz=Abs(n.z);
                float edge=dx+dy*.477f+dz*.82f;
                if(car.key.gameObject.activeSelf)
                    edge=Max(edge,Vector3.Dot(n,car.key.localPosition)+dx*.12f+dy*.251f+dz*.48f);
                foreach(var m in car.modules)
                {
                    if(m.root.parent!=pose) continue;
                    var t=m.piece.type;
                    float x=t==Part.Tread?1.443f:t==Part.Leg?1.134f:m.piece.Axle?.593f:t==Part.Prop || t==Part.Rocket?.821f:.506f;
                    float y=t==Part.Balloon?1.649f:m.piece.Axle?.598f:.511f;
                    float z=t==Part.Leg?1.39f:m.piece.Axle?1.21f:.85f;
                    edge=Max(edge,Vector3.Dot(n,m.root.localPosition)+dx*x+dy*y+dz*z);
                }
                distance=Max(distance,edge-Vector3.Dot(n,origin));
            }
            return distance;
        }
    }
}
