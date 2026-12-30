using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CraftAndRoll
{
    // Framing and hit testing use the same camera. Screen coordinates are in
    // the portrait canvas' design units, measured from its upper-left corner.
    sealed class Workshop : IDisposable
    {
        public const float Home=.374f, Width=390, Floor=-1.468f;
        const float WorldWidth=6.62f, Pitch=.295f;
        readonly Camera camera;
        public readonly Transform root;
        readonly Transform studio,pivot;
        readonly Material ghost,loose;
        readonly Catalog data;
        Transform shadows,display;
        Pilot figure;
        Vehicle car;
        Workbench subject;
        Piece[] model,fitGuide;
        int revision=-1,outfit=-1;
        Part? test;
        int? layer;
        HashSet<Piece> shed;
        float testStart,stamp=-100,greet=-100,showAt;
        Piece last;
        float angle=Home;
        public float target=Home,tilt,zoom=1,spin;
        public Vector2 pan;
        float height,axis,center,depth,bottom,scale;
        float shadeFloor,minimum;
        readonly List<(Piece item,V point)> samples=new List<(Piece,V)>();
        bool wide;
        public bool Wardrobe => outfit>=0;
        public float Unit => pivot.localScale.x*Width/WorldWidth;
        public Part? Test => test;

        public Workshop(Transform parent,Camera camera,Catalog catalog)
        {
            this.camera=camera;
            data=catalog;
            root=Art.Group(parent,"Window workshop");
            studio=Art.Model(root,"studio");
            var table=Art.Model(root,"bench",new V(0,Floor));
            table.localRotation=Art.Yaw(Home);
            pivot=Art.Group(root,"Turntable");
            ghost=Art.Require<Material>("Materials/ghost");
            loose=Art.Require<Material>("Materials/loose");
        }

        public void Dispose() => Art.Remove(root.gameObject);
        public void HomeView()
        {
            target=angle=Home; tilt=0; pan=default; zoom=1; spin=0;
        }
        public void Wave(float now) { greet=showAt=now; spin=0; }
        public void Added(Piece p,float now) { last=p; stamp=now; }

        public void Resize(float canvasHeight,float toolsTop,float headerBottom)
        {
            height=canvasHeight;
            float mid=Wardrobe?toolsTop-Width*.506f:Min(height*.473f,toolsTop-Width*.437f);
            axis=Clamp(mid/height,Wardrobe?.324f:.37f,Wardrobe?.506f:.474f);
            float h=height*WorldWidth/Width;
            camera.orthographic=true;
            camera.orthographicSize=h*.5f;
            camera.nearClipPlane=.1f;
            camera.farClipPlane=114;
            camera.aspect=Width/height;
            var centerPoint=new Vector3(0,.39f,0);
            var toward=new Vector3(Sin(Home)*Cos(Pitch),Sin(Pitch),-Cos(Home)*Cos(Pitch));
            var eye=camera.transform;
            eye.rotation=Quaternion.LookRotation(-toward,Vector3.up);
            eye.position=centerPoint+53*toward+eye.up*(h*(axis-.5f));
            studio.localRotation=eye.rotation;
            studio.localPosition=centerPoint+eye.up*.53f+eye.forward*15.96f;
            studio.localScale=new Vector3(1,Max(.825f,(h*axis-.617f)/4.91f),1);
            if(Wardrobe)
            {
                float room=mid+1.86f*Width/WorldWidth*Cos(Pitch)-headerBottom;
                display.localScale=Vector3.one*Clamp((room-21)/(Width/WorldWidth*3.12f),.86f,2.06f);
            }
            else Fit();
        }

        public void Style(int index,float now)
        {
            if(outfit==index) return;
            outfit=index;
            HomeView();
            if(display) Art.Remove(display.gameObject);
            car.root.Show(index<0);
            shadows.Show(index<0);
            showAt=now;
            if(index<0) { revision=-1; return; }
            display=Art.Model(root,"pedestal",new V(0,Floor+.003));
            figure=new Pilot(display,index);
            figure.root.localPosition=new V(-.016,.9,-.027).Vec();
        }

        public void Sync(Workbench work,Piece[] preview=null,int? slice=null,Part? testing=null,
                         float now=0,Piece[] fitting=null)
        {
            var next=preview??work.car;
            bool rebuild=model!=next || car==null || work.save.d.uniform!=car.uniform;
            if(!rebuild && work==subject && revision==work.revision && test==testing && layer==slice && fitting==fitGuide) return;
            fitGuide=fitting;
            if(rebuild)
            {
                if(car!=null) Art.Remove(car.root.gameObject);
                if(shadows) Art.Remove(shadows.gameObject);
                model=next;
                car=new Vehicle(pivot,data,model,work.save.d.uniform);
                shadows=Art.Group(pivot,"Contact shadows");
                shadeFloor=-.452f;
                foreach(var p in model) shadeFloor=Min(shadeFloor,(float)p.Position.y-(p.Axle?.598f:.452f));
                foreach(var p in model)
                {
                    if(!p.Axle) continue;
                    float opacity=Clamp(.86f-((float)p.Position.y-shadeFloor-.598f)*.8f,.09f,1);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var s=Art.Shadow(shadows,new V(p.Position.x,shadeFloor+.016,p.Position.z+side),p.type==Part.Tread?3.53:1.485,.863);
                        Art.Shade(s,opacity);
                    }
                }
                car.root.Show(!Wardrobe);
            }
            if(test!=testing || rebuild) testStart=now;
            test=testing;
            layer=slice;
            subject=work;
            revision=work.revision;
            shed=null;
            if(test==Part.Latch)
            {
                shed=new HashSet<Piece>(next);
                shed.ExceptWith(Assembly.Release(next,work.focus?.Stage??3));
            }
            var branch=work.Moving?new HashSet<Piece>(Assembly.Branch(work.car,work.focus)):null;
            car.seat.Fade(layer<0?ghost:null);
            car.pilot.skin.Fade(layer<0?ghost:null);
            samples.Clear();
            minimum=-.473f;
            wide=false;
            car.joints.Pose(test==Part.Piston?1:0,test==Part.Hinge?1:0);
            foreach(var m in car.modules)
            {
                var p=m.piece;
                bool lift=branch!=null && branch.Contains(p);
                m.skin.Fade(lift && !work.copy ? loose:p.z>layer?ghost:null);
                Art.Tint(m.skin.meshes,p==work.focus || lift?new Color(1,.68f,.18f,.49f):Color.clear);
                m.root.Show(true);
                if(shed!=null && shed.Contains(p)) continue;
                V q=car.joints.At(p);
                samples.Add((p,q)); wide|=p.z!=0 || Abs((float)q.z)>.1f;
                minimum=Min(minimum,(float)q.y-(p.Axle?.597f:.46f));
                if(test.HasValue && q.x!=p.Position.x) samples.Add((p,p.Position));
            }
            if(!test.HasValue)
            {
                if(fitting!=null)
                {
                    foreach(var p in fitting) { samples.Add((p,p.Position)); wide|=p.z!=0; }
                }
                else if(preview==null && !work.First)
                {
                    foreach(var p in work.sockets)
                    {
                        if(p.z!=work.layer) continue;
                        samples.Add((p,p.Position)); wide|=p.z!=0;
                    }
                }
            }
            Fit();
        }

        void Fit()
        {
            if(car==null || height<=0) return;
            float left=-1,right=1,back=-.84f,front=.84f,top=2.346f,low=minimum;
            foreach(var pair in samples)
            {
                var p=pair.item;
                var v=pair.point;
                float r=p.type==Part.Tread?1.48f:.61f;
                left=Min(left,(float)v.x-r); right=Max(right,(float)v.x+r);
                back=Min(back,(float)v.z-1.21f); front=Max(front,(float)v.z+1.21f);
                top=Max(top,(float)v.y+(p.type==Part.Balloon?1.644f:.529f));
                low=Min(low,(float)v.y-.47f);
            }
            center=(left+right)*.5f; depth=(back+front)*.5f;
            bottom=-low;
            float room=Clamp(1.784f+height*WorldWidth/Width*axis-WorldWidth*.307f,3.41f,5.35f);
            scale=Min(1.072f,Min(wide?Span(Home):5.25f/(right-left+.353f*(front-back)),room/(top-low+.17f*(front-back))));
            car.root.localPosition=new Vector3(-center,0,depth);
            shadows.localPosition=new Vector3(-center,low-shadeFloor,depth);
        }

        float Span(float yaw)
        {
            float c=Cos(yaw),s=Sin(yaw);
            float radius=Max(1,Abs(-center*c+depth*s)+Abs(c)*1.04f+Abs(s)*.91f);
            foreach(var pair in samples)
            {
                var p=pair.item;
                float x=(float)pair.point.x,z=(float)pair.point.z;
                float r=p.type==Part.Tread?1.46f:p.type==Part.Leg?.832f:p.type==Part.Balloon?.82f:.646f;
                radius=Max(radius,Abs((x-center)*c-(z-depth)*s)+Abs(c)*r+Abs(s)*(p.Axle?1.21f:.971f));
            }
            return 2.657f/radius;
        }

        public void Tick(float now,float dt,bool reduced)
        {
            float t=reduced?.7f:now;
            if(Wardrobe)
            {
                display.localRotation=Art.Yaw(spin);
                figure.Display(t,reduced?2:now-showAt);
                return;
            }
            angle=Lerp(angle,target,reduced?1:1-Exp(-dt*19));
            zoom=Clamp(zoom,1,3.55f);
            float size=Min(scale,Span(angle))*zoom;
            pivot.localScale=Vector3.one*size;
            float dx=(zoom-1)*Width*.556f, dy=(zoom-1)*Width*.671f;
            pan=new Vector2(Clamp(pan.x,-dx,dx),Clamp(pan.y,-dy,dy));
            pivot.localRotation=Quaternion.AngleAxis(-tilt*Art.Deg,new Vector3(Cos(Home),0,Sin(Home)))*Art.Yaw(Home-angle);
            float seat=Floor+(bottom+.011f)*size;
            var eye=camera.transform;
            var pos=Vector3.up*(seat-(zoom-1)*1.524f)+(eye.right*pan.x-eye.up*pan.y)*(WorldWidth/Width);
            float below=seat-pos.y+Abs(Sin(tilt))*3.58f;
            if(below>0) pos-=eye.forward*(below/Sin(Pitch));
            pivot.localPosition=pos;
            shadows.Show(!test.HasValue && zoom<=1.002f && Abs(tilt)<.046f);
            car.key.localRotation=Art.Pitch(1.014+.108*Sin(t*1.52f));
            float age=now-stamp;
            float glance=reduced?0:Pow(Sin(Clamp01(age/.971f)*PI),2);
            car.pilot.Pose(t,.59f,workshop:true,wave:reduced?-1:now-greet,glance:glance,toward:last?.Position??default);

            float u=reduced?1:Clamp01((now-testStart)/.469f);
            float s=u*u*(3-2*u);
            float extend=test==Part.Piston?s:0, bend=test==Part.Hinge?s:0;
            car.joints.Pose(extend,bend);
            foreach(var m in car.modules)
            {
                m.Pose(car.joints,extend,bend,t);
                m.root.localScale=m.scale;
                if(shed!=null && shed.Contains(m.piece))
                {
                    var p=m.piece.Position;
                    m.root.localPosition=(p+new V(Math.Sign(p.x)*s*.88,Sin(s*PI)*.52-s*s*3.1,Math.Sign(p.z)*s*1.25)).Vec();
                    m.root.Show(u<.79f);
                }
                if(m.piece==last && !reduced && age<.31f)
                {
                    float f=age/.31f;
                    m.root.localScale=m.scale*(1-.33f*Exp(-f*6)*Cos(f*10));
                }
            }
        }

        public Vector2 Project(V p)
        {
            Vector3 screen=camera.WorldToViewportPoint(car.root.TransformPoint(p.Vec()));
            return new Vector2(screen.x*Width,(1-screen.y)*height);
        }

        public Vector2 Project(Piece part,float front=.975f) => Project(part.Position+new V(0,0,front));

        // Use the animated local boxes. Never leave helper colliders in the
        // simulation or pick a transparent module that occludes the active layer.
        public Piece Pick(Vector2 at,out bool helmet)
        {
            var ray=camera.ViewportPointToRay(new Vector3(at.x/Width,1-at.y/height,0));
            float best=float.PositiveInfinity;
            bool pilot=false;
            Piece result=null;
            void Hit(MeshRenderer r,Piece piece,bool hat)
            {
                if(!r.gameObject.activeInHierarchy) return;
                var pose=r.transform;
                var local=new Ray(pose.InverseTransformPoint(ray.origin),pose.InverseTransformDirection(ray.direction));
                local.direction=pose.worldToLocalMatrix.MultiplyVector(ray.direction).normalized;
                var bounds=r.localBounds;
                bounds.Expand(.035f);
                if(!bounds.IntersectRay(local,out float length)) return;
                float d=(pose.TransformPoint(local.GetPoint(length))-ray.origin).sqrMagnitude;
                if(d>=best) return;
                best=d; result=piece; pilot=hat;
            }
            if(!(layer<0))
            {
                foreach(var r in car.seat.meshes) Hit(r,null,false);
                foreach(var r in car.pilot.skin.meshes) Hit(r,null,r.transform==car.pilot.head || r.transform.IsChildOf(car.pilot.head));
            }
            foreach(var m in car.modules)
            {
                if(m.piece.z>layer) continue;
                foreach(var r in m.skin.meshes) Hit(r,m.piece,false);
            }
            helmet=pilot;
            return result;
        }
    }
}
