using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CraftAndRoll
{
    // One instance per attached piece. The same mechanism and wheel transforms
    // are used on the bench, while driving and in the time scrubber.
    sealed class Module
    {
        public readonly Piece piece;
        public readonly Transform root;
        public readonly Skin skin;
        public readonly Quaternion rest;
        public readonly Vector3 scale;
        readonly Transform action,rod,jet,fan;
        readonly Transform[] blades,wheels,upper,lower,feet;
        readonly Quaternion[] bladeOrigin;
        readonly Vector3[] axles;
        readonly bool lateral;
        public bool operable;

        public Module(Transform parent,Catalog data,Piece p)
        {
            piece=p;
            root=Art.Model(parent,data[p.type].id,p.Position);
            if(p.type.IsLink() || p.type==Part.Spring || p.type==Part.Glove || p.type==Part.Balloon)
                action=root.FindJoint("act");
            if(p.type==Part.Piston) rod=root.FindJoint("rodUnit");
            lateral=p.type.IsLink() && p.dir>3;
            if(lateral)
            {
                root.localRotation=Art.Yaw(p.dir==4?-PI/2:PI/2);
                root.localScale=new Vector3(1,1,.62f);
                action.localScale=new Vector3(p.type==Part.Hinge?1.89f:1.824f,1,1);
                if(rod) rod.localScale=new Vector3(2.02f,1,1);
                Art.Model(root,"elbow");
            }
            else if(p.type.Aimable()) root.localRotation=Art.Roll(p.dir*PI*.5);
            rest=root.localRotation;
            scale=root.localScale;
            if(p.type==Part.Rocket)
            {
                jet=root.FindJoint("jet");
                jet.Show(false);
            }
            if(p.type==Part.Fan) fan=root.FindJoint("spinner");
            if(p.type==Part.Prop || p.type==Part.Rotor || p.type==Part.Screw)
            {
                blades=new[]{root.FindJoint("blade0"),root.FindJoint("blade1")};
                bladeOrigin=new[]{blades[0].localRotation,blades[1].localRotation};
            }
            if(p.Axle && p.type!=Part.Ski)
            {
                int n=p.type==Part.Tread?6:2;
                wheels=new Transform[n]; axles=new Vector3[n];
                if(p.type==Part.Leg) { upper=new Transform[2]; lower=new Transform[2]; feet=new Transform[2]; }
                for(int i=0;i<n;i++)
                {
                    wheels[i]=root.FindJoint("wheel"+i);
                    axles[i]=wheels[i].localPosition;
                    if(p.type!=Part.Leg) continue;
                    upper[i]=root.FindJoint("upper"+i); lower[i]=root.FindJoint("lower"+i); feet[i]=root.FindJoint("foot"+i);
                    Bend(i,0,0);
                }
            }
            skin=new Skin(root);
        }

        void Bend(int i,float x,float y)
        {
            var step=Walker.Solve(x,y,piece.x>=3?1:-1);
            var knee=step.knee;
            var foot=step.foot;
            upper[i].localRotation=Art.Roll(Math.Atan2(knee.y-Walker.Hip,knee.x));
            lower[i].localPosition=knee.Vec();
            lower[i].localRotation=Art.Roll(Math.Atan2(foot.y-knee.y,foot.x-knee.x));
            feet[i].localPosition=foot.Vec();
        }

        public void Pose(Articulation joints,float extend,float bend,float t,Replay.Frame frame=null,int wi=0)
        {
            var type=piece.type;
            bool live=frame!=null;
            root.localPosition=joints.At(piece).Vec();
            root.localRotation=joints.Rotation(piece).Rot()*rest;
            if(wheels!=null && live)
            {
                bool belt=type==Part.Tread;
                for(int i=0;i<wheels.Length;i++)
                {
                    int j=wi+i;
                    var contact=j>=0 && j<frame.wheels.Length && frame.wheels[j].piece==piece ? frame.wheels[j] : default;
                    var yaw=Art.Yaw(!belt && piece.steer ? -frame.steering*(type==Part.Leg?.421:.67) : 0);
                    if(type==Part.Leg)
                    {
                        Bend(i,contact.x,contact.lift);
                        wheels[i].localRotation=yaw;
                    }
                    else
                    {
                        wheels[i].localPosition=axles[i]+Vector3.up*(contact.travel*(belt?.173f:1));
                        wheels[i].localRotation=yaw*Art.Roll(frame.spin*(belt?1.56:1));
                    }
                }
            }
            if(fan) fan.localRotation=Art.Roll(t*(live?21:.702));
            if(blades!=null)
            {
                float spin=t*(!live?.837f:type==Part.Screw?(frame.immersed>0?32:0):type==Part.Prop || frame.lifting?25:6);
                for(int i=0;i<2;i++) blades[i].localRotation=bladeOrigin[i]*Art.Roll(i==0?-spin:spin);
            }
            if(jet)
            {
                jet.Show(live && frame.boost);
                jet.localScale=new Vector3(.9f+.21f*Sin(t*46),1,1);
            }
            if(!action) return;
            switch(type)
            {
                case Part.Piston:
                    float dx=operable?extend*(float)Articulation.Stroke:0;
                    action.localPosition=new Vector3(dx,0,0);
                    rod.localScale=new Vector3((lateral?2.02f:1)+dx/.302f,1,1);
                    break;
                case Part.Hinge:
                    action.localRotation=Art.Roll(operable?bend*PI*.5f*(piece.dir==1 || piece.dir==2?-1:1):0);
                    break;
                case Part.Balloon:
                    action.localRotation=Art.Roll(live?.121f*Sin(t*4.29f)+.212f:Sin(t*2.39f)*.07f);
                    break;
                case Part.Spring:
                    float open=live?Clamp01(((float)(frame.spring-frame.time)-1.084f)*3.11f):0;
                    action.localScale=new Vector3(1,1+.64f*open,1);
                    break;
                case Part.Glove:
                    float punch=live?1.282f*Sin(Clamp((float)(frame.glove-frame.time)*11.61f,0,PI)):0;
                    action.localPosition=new Vector3(punch,0,0);
                    break;
            }
        }
    }

    sealed class Vehicle
    {
        public readonly Transform root,key;
        public readonly Module[] modules;
        public readonly Skin seat;
        public readonly Pilot pilot;
        public readonly int uniform;
        public readonly Piece[] design;
        public Articulation joints {get; private set;}
        Piece[] attached;
        readonly Dictionary<Piece,int> contactIndex=new Dictionary<Piece,int>();
        readonly Dictionary<Piece,Replay.Loose> debris=new Dictionary<Piece,Replay.Loose>();

        public Vehicle(Transform parent,Catalog data,Piece[] car,int uniform)
        {
            this.uniform=uniform;
            design=car;
            root=Art.Model(parent,"seat");
            var rear=root.FindJoint("back");
            key=root.FindJoint("key");
            seat=new Skin(root);
            pilot=new Pilot(root,uniform);
            modules=new Module[car.Length];
            int x=-1;
            for(int i=0;i<car.Length;i++)
            {
                var p=car[i];
                modules[i]=new Module(root,data,p);
                if(p.z==0 && p.y==0) x=Min(x,p.x-3);
            }
            rear.localPosition=new Vector3(x-.018f,.007f,0);
            key.localPosition=new Vector3(x-.526f,.007f,0);
            foreach(var p in car)
                if(p.z==0 && p.y==0 && p.x-3==x && (p.type==Part.Prop || p.type==Part.Screw || p.type==Part.Wing || p.type==Part.Rocket))
                {
                    key.Show(false); rear.Show(false); break;
                }
            Attach(car);
        }

        void Attach(Piece[] build)
        {
            if(build==attached) return;
            attached=build;
            joints=new Articulation(build);
            contactIndex.Clear();
            int first=0;
            foreach(var p in build)
            {
                if(!p.Axle) continue;
                contactIndex[p]=first;
                first+=p.type==Part.Tread?6:2;
            }
            foreach(var m in modules)
            {
                m.operable=false;
                foreach(var link in joints.links)
                    if(!link.blocked && link.head==m.piece) { m.operable=true; break; }
            }
        }

        public void Drive(Replay.Frame frame,Transform stage,CoursePath path,V target,
                          float t,float intro,float finish,bool won,bool landed)
        {
            Attach(frame.build);
            path.Put(root,frame.position);
            root.localRotation*=frame.turn.Rot();
            key.localRotation=Art.Pitch(-frame.spin*.24);
            joints.Pose(frame.extension,frame.folded);
            debris.Clear();
            foreach(var p in frame.loose) debris[p.piece]=p;
            foreach(var m in modules)
            {
                if(debris.TryGetValue(m.piece,out var loose))
                {
                    if(m.root.parent!=stage) m.root.SetParent(stage,false);
                    path.Put(m.root,loose.position);
                    m.root.localRotation*=loose.turn.Rot()*m.rest;
                    m.root.Show(loose.position.y>-10);
                    continue;
                }
                if(m.root.parent!=root)
                {
                    m.root.SetParent(root,false);
                    m.root.Show(true);
                }
                contactIndex.TryGetValue(m.piece,out int index);
                m.Pose(joints,(float)frame.extension,(float)frame.folded,t,frame,index);
            }

            if(frame.ejected)
            {
                if(pilot.root.parent!=stage) pilot.root.SetParent(stage,false);
                var elapsed=frame.time-frame.launch+finish*.83;
                path.Put(pilot.root,target-new V(0,.654));
                var nose=frame.turn*V.X;
                double heading=path.route<0?Math.Atan2(nose.z,nose.x):0;
                pilot.root.localRotation*=Art.Yaw(-heading+1.288-2.455*Math.Min(1,elapsed*2.53))*
                    Art.Roll(Math.Min(1,elapsed/.904)*PI*2);
            }
            else if(pilot.root.parent!=root)
            {
                pilot.root.SetParent(root,false);
                pilot.root.localPosition=Pilot.Socket.Vec();
                pilot.root.localRotation=Quaternion.identity;
            }
            pilot.Pose(t,frame.ejected?.4f:1.26f-.84f*intro-Min(1,finish)*1.02f,
                       frame.ejected && !landed,(float)frame.speed,won,!landed);
        }
    }
}
