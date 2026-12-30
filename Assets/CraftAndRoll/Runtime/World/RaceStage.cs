using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CraftAndRoll
{
    sealed class RaceStage : IDisposable
    {
        public readonly Transform root;
        public readonly Chase chase;
        public readonly CoursePath path;
        readonly Track track;
        readonly Trial trial;
        readonly TrackMesh road;
        readonly Vehicle car;
        readonly Camera camera;
        readonly Light key;
        readonly Transform pad,shadow,pilotShadow,desk,bed,ceiling;
        readonly Transform[] walls=new Transform[4],shelves,stars,prizes,obstacles;
        readonly Skin[] paint;
        readonly Material veil;
        readonly float[] brokenAt;
        readonly bool room,air;

        public RaceStage(Transform parent,Camera camera,Light key,Material timber,Trial trial,int route,int outfit)
        {
            this.trial=trial;
            this.camera=camera;
            this.key=key;
            track=trial.track;
            room=track.room!=null;
            air=room && track.room.air;
            root=Art.Group(parent,room?"Free drive":"Toy course");
            path=new CoursePath(room?-1:route);
            var house=Art.Model(root,"bedroom",new V(0,room?12.3:0));
            for(int i=0;i<4;i++) walls[i]=house.FindJoint("wall"+i);
            ceiling=house.FindJoint("roof");
            desk=house.FindJoint("desk");
            bed=house.FindJoint("bed");
            if(!room && route==2) bed.localPosition=new Vector3(-12,-12.3f,0);
            if(room)
            {
                house.FindJoint("toys").Show(false);
                house.FindJoint("floor").Show(false);
                Art.Model(root,air?"room-air":track.room.boat?"room-boat":"room-land");
            }
            else
            {
                double h=track.PoolAt(track.finish)?.y+.055??track.finishY;
                path.Put(Art.Model(root,"start"),new V(1.546,(track.PoolAt(1.546)?.y??-.055)+.055));
                bool toss=trial.Has(Part.Eject);
                path.Put(Art.Model(root,toss?"finish-air":"finish"),new V(track.finish,h));
                if(toss)
                {
                    pad=Art.Model(root,"pad");
                    path.Put(pad,new V(track.finish+4.124,h));
                }
            }
            road=new TrackMesh(root,path,trial,timber);
            shelves=new Transform[room?0:track.segments.Length];
            for(int i=0;i<shelves.Length;i++)
            {
                double x=Track.Begin+Track.Step*(i+1)+4;
                double y=track.Surface(x);
                if(y<-20) y=track.Surface(x+7);
                if(y<-20) y=track.Surface(x-7);
                if(y<-20) y=0;
                var shelf=shelves[i]=Art.Model(root,"shelf-"+((i+4)%5));
                path.Put(shelf,new V(x,y-2.37,i%2==0?10.498:-10.498));
            }
            obstacles=new Transform[track.obstacles.Count];
            paint=new Skin[obstacles.Length];
            brokenAt=new float[obstacles.Length];
            veil=Art.Require<Material>("Materials/ghost");
            for(int i=0;i<obstacles.Length;i++)
            {
                var o=track.obstacles[i];
                if(o.kind=="room") continue;
                var prop=obstacles[i]=Art.Model(root,"barrier-"+o.kind);
                path.Put(prop,o.Position);
                V size=Dimensions(o.kind);
                prop.localScale=Art.Scale(o.w/size.x,o.h/size.y,o.d/size.z);
                paint[i]=new Skin(prop);
                brokenAt[i]=-1;
            }

            stars=new Transform[track.stars.Count]; prizes=new Transform[stars.Length];
            for(int i=0;i<stars.Length;i++)
            {
                var s=stars[i]=Art.Model(root,"star",path.At(track.stars[i]));
                prizes[i]=s.FindJoint("prize");
                if(air) Art.Model(s,"ribbon");
            }
            shadow=Art.Shadow(root,default,6.58,4.118);
            pilotShadow=Art.Shadow(root,default,2.11,1.24);
            Art.Shade(shadow,.835f); Art.Shade(pilotShadow,.67f);
            car=new Vehicle(root,trial.data,trial.original,outfit);
            chase=new Chase(camera,path,track,car);
            trial.Effect+=OnEffect;
            key.transform.rotation=Quaternion.LookRotation(room?new Vector3(4.01f,-10.24f,-4.13f):new Vector3(5.194f,-8.68f,-4.72f));
        }

        static V Dimensions(string id) => id switch
        {
            "cube"=>new V(2,2,2), "books"=>new V(3,4,3.54), "crate"=>new V(1.8,2.92,2.081),
            "wall"=>new V(1.05,5.19,10.56), "roof"=>new V(4.31,1.14,10.8),
            "step"=>new V(10.98,1.367,1.288), "buoy"=>new V(1.31,2.38,3.336),
            _=>throw new ArgumentException("Unknown obstacle "+id)
        };

        void OnEffect(Signal signal,int index)
        {
            if(signal==Signal.Smash && index>=0 && index<brokenAt.Length) brokenAt[index]=(float)trial.time;
        }

        public void Dispose()
        {
            trial.Effect-=OnEffect;
            Art.Remove(root.gameObject);
            road.Dispose();
            Art.Directional(key);
            Art.Lighting(false);
        }

        public void Frame(Replay.Frame f,float t,float dt,float intro=0,float finish=0,bool preview=false,V? target=null)
        {
            V p=f.pilot;
            bool won=trial.status==Result.Won && finish>0;
            float delivery=won && f.ejected && !room?Clamp01(finish/.69f):0;
            bool landed=f.ejected && (f.land>=0 || delivery>=1);
            if(pad)
            {
                float bounce=Sin(Clamp01((finish-.69f)*3.95f)*PI);
                p.x+=4.073*(1-Pow(1-delivery,1.39f));
                p.y+=(pad.localPosition.y+2.181-p.y)*Pow(delivery,1.67f)+.26*bounce;
                pad.localScale=new Vector3(1,1-.23f*bounce,1);
            }

            car.Drive(f,root,path,p,t,intro,finish,won,landed);
            if(f.ejected)
            {
                double h=track.Surface(p.x,p.z)+(p.x>track.finish+1 && pad?.87*pad.localScale.y:0);
                pilotShadow.Show(h>-10);
                path.Put(pilotShadow,new V(p.x,h+.049,p.z));
            }
            else pilotShadow.Show(false);

            var pos=f.position;
            bool table=air && pos.x>=-52 && pos.x< -18 && pos.z>13 && pos.z<39 && pos.y>11.45;
            bool mattress=air && Math.Abs(pos.x+25)<12 && Math.Abs(pos.z)<8.7 && pos.y>7.69;
            var slab=track.FloorAt(pos.x,pos.z);
            double y=table?11.607:mattress?7.724:slab?.Height(pos.x)??-50;
            shadow.Show(y>-10 && pos.y>y);
            path.Put(shadow,new V(pos.x,y+.056,pos.z));
            if(!mattress && !table && slab!=null) shadow.localRotation*=Art.Roll(Math.Atan(slab.k));
            if(room)
            {
                V nose=f.turn*V.X;
                shadow.localRotation*=Art.Yaw(-Math.Atan2(nose.z,nose.x));
            }

            road.Wake(f);
            chase.View(f,p,dt,intro,finish,preview,target);
            Art.Lighting(true,chase.overview?.0019f:.0082f);
            double x=preview?chase.focus:p.x;
            Furniture(x,p,preview || intro>.12f || finish>.16f || chase.side);
            Prizes(f,t);
            Obstacles(f,p,x,preview);
        }

        void Furniture(double x,V p,bool side)
        {
            var eye=chase.Eye;
            for(int i=0;i<4;i++)
            {
                float depth=i==0?eye.z:i==1?-eye.x:i==2?-eye.z:eye.x;
                walls[i].Show(chase.overview?Cos(chase.orbit-i*PI/2)>-.05f:depth<(i%2==1?54:room?41:42));
            }
            ceiling.Show(!chase.overview && (!room || eye.y<50.72f));
            if(room)
            {
                V start=p,end=new V(eye.x,eye.y,-eye.z);
                bed.Show(!Intersects(start,end,new V(-25,0),new V(12.37,air?7.65:9.97,8.75)));
                desk.Show(!Intersects(start,end,new V(-35,0,26),new V(17.42,air?11.43:26.8,13.33)));
            }
            for(int i=0;i<shelves.Length;i++)
            {
                double offset=Track.Begin+Track.Step*(i+1)+4-x;
                bool visible=offset> -14 && offset<48 && !(i%2==0 && offset<3.96 && side);
                shelves[i].Show(chase.overview || visible);
            }
        }

        void Prizes(Replay.Frame f,float t)
        {
            var eye=camera.transform;
            for(int i=0;i<stars.Length;i++)
            {
                var s=stars[i];
                s.Show((f.stars&(1<<i))==0);
                if(!s.gameObject.activeSelf) continue;
                var at=s.position;
                at.y=(float)track.stars[i].y+Sin(t*(room?3.1f:3.72f)+i)*(room?.164f:.188f);
                s.position=at;
                var to=at-eye.position;
                to.y=0;
                s.rotation=chase.overview?eye.rotation:Quaternion.LookRotation(to.sqrMagnitude>.0001f?to:eye.forward,Vector3.up);
                var prize=prizes[i];
                prize.localRotation=chase.overview?Quaternion.identity:Art.Yaw(.394*Sin(t*4+i))*Art.Roll(Sin(t*2.14f+i)*.158);
                prize.localScale=Vector3.one*(chase.overview?2.16f:room?1+Min(1.09f,Vector3.Distance(at,eye.position)*.009f):1);
            }
        }

        void Obstacles(Replay.Frame f,V p,double x,bool preview)
        {
            var eye=chase.Eye;
            V from=path.At(p)+new V(0,.273);
            V to=new V(eye.x,eye.y,-eye.z);
            for(int i=0;i<obstacles.Length;i++)
            {
                var obj=obstacles[i];
                if(!obj) continue;
                var o=track.obstacles[i];
                if((f.broken&(1UL<<i))!=0)
                {
                    float age=Max(0,(float)f.time-brokenAt[i]);
                    obj.Show(age<.84f);
                    if(age>=.84f) continue;
                    paint[i].Fade(null);
                    path.Put(obj,o.Position+new V(age*12,age*7.31-12*age*age,(o.z<0?-1:1)*age*10));
                    obj.localRotation*=Art.Roll(age*9.432);
                    continue;
                }
                if(brokenAt[i]>=0) path.Put(obj,o.Position);
                bool visible=room || chase.overview || o.x>x-6 && o.x<x+48;
                obj.Show(visible);
                if(!visible) continue;
                var center=path.At(o.Position);
                var inv=path.Turn(o.x).Inverse;
                bool hide=!preview && !chase.overview && (room || Math.Abs(o.x-x)<19) &&
                    Intersects(inv*(from-center),inv*(to-center),default,o.HalfSize+new V(.599,.62,.599));
                paint[i].Fade(hide?veil:null);
            }
        }

        static bool Intersects(V a,V b,V center,V size)
        {
            double enter=.017,exit=.993;
            bool Axis(double x,double d,double r)
            {
                if(Math.Abs(d)<.00001) return Math.Abs(x)<r;
                double t=(-r-x)/d,u=(r-x)/d;
                enter=Math.Max(enter,Math.Min(t,u));
                exit=Math.Min(exit,Math.Max(t,u));
                return enter<=exit;
            }
            var rel=a-center;
            var delta=b-a;
            return Axis(rel.x,delta.x,size.x) && Axis(rel.y,delta.y,size.y) && Axis(rel.z,delta.z,size.z);
        }
    }
}
