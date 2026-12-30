using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static CraftAndRoll.ContactWorld;

namespace CraftAndRoll
{
    public enum Result { Running, Won, Lost }
    public enum Signal { Star, Smash, Land, Launch, Boost, Toss, Shift, Extend, Detach, Success, Fail }

    public sealed partial class Trial
    {
        public const double Dt=.01;
        public readonly Track track;
        public readonly Catalog data;
        public readonly Helm helm;
        public readonly ContactWorld world;
        public readonly List<Cue> cues=new List<Cue>();
        public readonly bool[] stars;
        public readonly Piece[] original;
        public Piece[] build;
        public Result status;
        public string fail="";
        public double time, progress, speed, airtime, turn, gait, strideAmount, extension, folded, soakTime, immersed, liftFraction;
        public double launchTime,landAt=-1,rotorCharge=1,springTime,rocketTime,gloveTime;
        public int lane, collected, nextRelease, driveContacts, treadContacts;
        public bool folding,extending,lifting,staged,wet;
        public Articulation mechanism;
        public V com, position, pilot;
        public Rigid car,capsule;
        public readonly Dictionary<Piece,Rigid> debris=new Dictionary<Piece,Rigid>();
        public readonly List<Wheel> wheels=new List<Wheel>();
        public readonly Part[] actions;
        readonly int[] quantities=new int[Parts.All.Length];
        public double fallen {get; private set;}
        double bestX,lastMove,flightDeck,rest,releaseTime,shutter,swingTime,wantJump;
        bool steering;
        public event Action<Signal,int> Effect;
        public bool Active => status==Result.Running;
        public bool Grounded => airtime<.109;
        public bool Boosting => rocketTime-time>1.68;
        public int Count(Part t) => quantities[(int)t];
        public bool Has(Part t) => Count(t)>0;
        public double Distance => helm==null?Max(0,track.finish-pilot.x):helm.info.Distance(pilot);
        public V WorldPosition(Piece p) => position + car.turn*mechanism.At(p);

        public sealed class Wheel
        {
            public Piece part;
            public V anchor,point;
            public int side;
            public double phase,slip,x,lift;
            public bool standing;
        }

        public sealed class Impact
        {
            public Piece part;
            public Obstacle obstacle;
            public double force,time,x;
        }
        Impact impact;
        public Impact Blocking => status==Result.Lost && impact!=null && !world.broken.Contains(impact.obstacle) &&
            (time-impact.time<1.38 || Abs(pilot.x-impact.x)<1.86) ? impact:null;

        public Trial(Catalog data, Track track,Piece[] pieces)
        {
            this.data=data;
            this.track=track;
            original=build=pieces;
            stars=new bool[track.stars.Count];
            if (track.room!=null) helm=new Helm(track.room);
            world=new ContactWorld(track);
            if (helm==null) world.hit=MeasureImpact;
            actions=Parts.Actions.Where(t=>pieces.Any(p=>p.type==t)).ToArray();
            staged=build.Any(p=>p.type==Part.Latch && p.Stage>1);
            Assemble();
            if(helm!=null)
            {
                car.position+=helm.info.start;
                helm.Measure(car);
            }
            else
            {
                var pool=track.PoolAt(0);
                if (pool!=null) car.position.y+=pool.y-.283;
            }
            // Paint action stripes also for long noses and heavy unpowered jumpers.
            double nose=1;
            foreach(var p in pieces) nose=Max(nose,p.Position.x+(p.type==Part.Tread?1.45:.61));
            // Low side hubs put the seat closer to the deck after the last stage.
            // Their lower launch point needs a little more horizontal clearance.
            double launchHeight=Has(Part.Latch)?-new Balance(data,Assembly.Release(pieces)).bottom:rest;
            double lead=Clamp(1.46-launchHeight,0,.81);
            foreach(var input in track.cues)
            {
                double x=input.x;
                int index=(int)Floor((x-Track.Begin)/Track.Step);
                string tile=index>=0 && index<track.segments.Length?track.segments[index].type:"";
                if(input.action==Part.Eject && !Has(Part.Rotor)) x-=Clamp(nose-2.283,0,2.095)+lead+(tile=="final"?.377:0);
                if(input.action==Part.Spring)
                {
                    if (tile=="gap" && !Has(Part.Motor) && car.mass>11.1) x+=1.066;
                    if (tile=="step") x-=.672;
                    if (tile=="loft") x-=.318;
                }
                cues.Add(new Cue(input.action,x));
            }
            Compute();
        }

        void Assemble()
        {
            Array.Clear(quantities,0,quantities.Length);
            nextRelease=Assembly.NextStage(build);
            mechanism=new Articulation(build);
            var stats=new Balance(data,build);
            com=stats.center;
            steering=stats.steering>0;
            rest=Max(.47,-stats.bottom);
            car=new Rigid(stats.mass){ position=new V(0,rest+.057)+com };
            var axles=build.Where(p=>p.Axle).OrderBy(p=>p.x).ToArray();
            if(axles.Length>1)
            {
                var first=axles[0]; var last=axles[axles.Length-1];
                car.turn=Q.Axis(V.Z,-Atan((last.Position.y-first.Position.y)/Max(1,last.x-first.x)));
            }
            car.Add(default,new V(1.92,.887,1.591)*.5);
            car.Add(new V(-.103,1.105),new V(1.249,1.629,1.137)*.5);
            var hips=axles.Where(p=>p.type==Part.Leg).Select(p=>p.x).Distinct().ToList();
            wheels.Clear();
            foreach(var p in build)
            {
                quantities[(int)p.type]++;
                if(p.Axle)
                {
                    bool leg=p.type==Part.Leg, belt=p.type==Part.Tread;
                    int patches=belt?1:0;
                    for(int side=-1;side<=1;side+=2)
                        for(int k=-patches;k<=patches;k++)
                        {
                            var at=p.Position+new V(k*.875,0,side);
                            var solid=leg?at+new V(0,.728):at;
                            car.Add(solid,default,p,leg?.165:belt?.146:.283);
                            double phase=leg?.071+((hips.IndexOf(p.x)+(side>0?1:0))%2)*.5:0;
                            wheels.Add(new Wheel {point=at,anchor=at,part=p,side=side,phase=phase,standing=true});
                        }
                }
                else if(p.y==-1) car.Add(new V(p.Position.x,-.712,p.Position.z),new V(.82,.64,1.27)*.5,p);
                else if(p.type!=Part.Balloon) car.Add(p.Position,new V(.955,p.type==Part.Wing?.266:.897,1.473)*.5,p);
            }
            car.Rebuild(com);
            world.friction=Has(Part.Prop) && wheels.Count==0?0:.185;
        }

        void MoveLinks()
        {
            mechanism.Pose(extension,folded);
            V next=default;
            foreach(var p in build) next+=mechanism.At(p)*data[p.type].mass;
            next/=car.mass;
            car.position+=car.turn*(next-com);
            com=next;
            car.Rebuild(com,mechanism);
            foreach(var wheel in wheels) wheel.point=mechanism.Point(wheel.part,wheel.anchor);
        }

        void Detach()
        {
            int stage=nextRelease;
            var kept=Assembly.Release(build,stage);
            releaseTime=time+.58;
            var old=car;
            foreach(var p in build)
            {
                if (Array.IndexOf(kept,p)>=0) continue;
                int side=Sign(p.z!=0?p.z:p.Position.x);
                var b=new Rigid(data[p.type].mass)
                {
                    position=WorldPosition(p), turn=old.turn*mechanism.Rotation(p),
                    velocity=old.velocity+new V(-2.87,2.1,side*3.54),angular=new V(2.94,1.82,3.55)
                };
                b.Add(default,new V(.4,.4,.62));
                b.Rebuild(default);
                debris.Add(p,b);
            }
            build=kept;
            Assemble();
            car.turn=old.turn;
            car.position=position+car.turn*com;
            car.angular=old.angular;
            car.velocity=old.velocity;
            MoveLinks(); Compute();
            helm?.Measure(car);
            Effect?.Invoke(Signal.Detach,stage);
        }

        void Compute()
        {
            position=car.position-car.turn*com;
            pilot=capsule?.position??(position+car.turn*new V(-.104,1.13));
        }

        void MeasureImpact(Piece part,Obstacle ob,double force)
        {
            if (impact!=null && ((time-impact.time<.14 && force<=impact.force) ||
                (impact.obstacle==ob && Abs(impact.x-pilot.x)<1.02 && time-impact.time>.14))) return;
            impact=new Impact{part=part,obstacle=ob,time=time,x=pilot.x,force=force};
        }

        public void Shift(int dir)
        {
            if (!Active || helm!=null) return;
            if (capsule==null && !steering && !Has(Part.Prop) && !Has(Part.Rotor) && !Has(Part.Screw)) return;
            lane=Clamp(lane+dir,-1,1);
            Effect?.Invoke(Signal.Shift,lane);
        }

        public double Cooldown(Part t)
        {
            if(capsule!=null || !Has(t)) return 1;
            return t switch
            {
                Part.Hinge => Clamp((swingTime-time)/.493,0,1),
                Part.Piston => Clamp((shutter-time)/.42,0,1),
                Part.Latch => Clamp((releaseTime-time)/.58,0,1),
                Part.Rotor => 1-rotorCharge,
                Part.Spring => Clamp((springTime-time)/1.44,0,1),
                Part.Rocket => Clamp((rocketTime-time)/2.45,0,1),
                _ => 0
            };
        }

        public bool Fire(Part t)
        {
            if (!Active || capsule!=null || !Has(t)) return false;
            if(t==Part.Rotor) return lifting=rotorCharge>.02;
            if(Cooldown(t)>0) return false;
            switch(t)
            {
                case Part.Piston: case Part.Hinge:
                    if(!mechanism.links.Any(l=>l.head.type==t && !l.blocked)) return false;
                    if(t==Part.Hinge) { folding=!folding; swingTime=time+.493; }
                    else { extending=!extending; shutter=time+.42; }
                    Effect?.Invoke(Signal.Extend,(int)t); break;
                case Part.Latch: Detach(); break;
                case Part.Rocket:
                    rocketTime=time+2.45;
                    double n=Count(t);
                    double share=(5.65+n*1.04)*Min(1.05,12/car.mass)/n;
                    foreach(var p in build)
                    {
                        if (p.type!=t) continue;
                        var d=Cell.Bearings[p.dir].Vector;
                        car.velocity+=car.turn*(mechanism.Rotation(p)*(d*share+new V(0,.35/n)));
                        car.angular.z+=(.076*(p.Position.x*d.y-p.Position.y*d.x)+.11)/n;
                    }
                    Effect?.Invoke(Signal.Boost,0); break;
                case Part.Spring:
                    if (!Grounded && position.y-track.Height(position.x,position.z)>rest+.105)
                    {
                        wantJump=time+.194; return false;
                    }
                    double offset=0;
                    V aim=default;
                    foreach(var p in build) if(p.type==t)
                    {
                        offset+=mechanism.At(p).x;
                        aim+=mechanism.Rotation(p)*Cell.Bearings[p.Bearing].Vector;
                    }
                    offset=offset/Count(t)-com.x;
                    springTime=time+1.44;
                    aim*=Clamp(10.87*Sqrt(10/car.mass)*(1+.181*(Count(t)-1)),7.9,14.4)/Count(t);
                    car.velocity.y=Max(0,car.velocity.y*.45)+aim.y;
                    car.velocity+=(helm?.forward??V.X)*aim.x;
                    car.angular+=(helm?.right??V.Z)*Clamp(offset*.53,-1.11,1.11);
                    wantJump=0;
                    Effect?.Invoke(Signal.Launch,0); break;
                case Part.Eject:
                    double boost=Clamp((helm?.speed??car.velocity.x)*.281,0,4.2);
                    var throwV=helm!=null?helm.forward*(8.94+boost):new V(8.94+boost,0,car.velocity.z);
                    throwV.y=13.9+Max(0,car.velocity.y*.45);
                    capsule=new Rigid(1) {position=pilot,velocity=throwV,drag=.048,angularDrag=.6};
                    capsule.Add(default,default,null,.493);
                    capsule.Rebuild(default);
                    lifting=false;
                    lastMove=launchTime=time;
                    car.velocity.y-=2.7;
                    Effect?.Invoke(Signal.Toss,0); break;
                default: return false;
            }
            return true;
        }

        void Collect()
        {
            for(int i=0;i<stars.Length;i++)
            {
                if(stars[i]) continue;
                var s=track.stars[i];
                bool caught=(pilot-s).Square<1.583*1.583;
                if(capsule==null && !caught)
                {
                    caught=(position-s).Square<1.399*1.399;
                    if(!caught && Has(Part.Magnet)) foreach(var p in build)
                        if (p.type==Part.Magnet && (WorldPosition(p)-s).Square<4.095*4.095) { caught=true; break; }
                }
                if (!caught) continue;
                stars[i]=true; collected++;
                Effect?.Invoke(Signal.Star,i);
            }
        }

        void Lose(string why)
        {
            status=Result.Lost; fail=why; Effect?.Invoke(Signal.Fail,0);
        }
        void Win() { status=Result.Won; Effect?.Invoke(Signal.Success,0); }

        public void Advance()
        {
            if(!Active) return;
            time+=Dt;
            if (extension!=(extending?1:0) || folded!=(folding?1:0))
            {
                extension=Clamp(extension+(extending?Dt:-Dt)/.42,0,1);
                folded=Clamp(folded+(folding?Dt:-Dt)/.493,0,1);
                MoveLinks();
            }
            Drive();
            if(time<wantJump && Grounded) Fire(Part.Spring);
            if(capsule!=null)
            {
                var b=capsule;
                if (helm!=null) b.force+=helm.right*((helm.steering*4.4-b.velocity.Dot(helm.right))*5.16);
                else b.force.z+=(Clamp((lane*Track.Lane-b.position.z)*4,-5.2,5.2)-b.velocity.z)*6.29;
                if(b.position.y-track.Height(b.position.x,b.position.z)<.571 && landAt<0)
                {
                    landAt=time; Effect?.Invoke(Signal.Land,0);
                }
            }
            world.Step(car,Dt,capsule==null);
            if(capsule!=null) world.Step(capsule,Dt,true);
            foreach(var body in debris.Values) if (body.position.y>-40) world.Step(body,Dt);
            Compute();
            speed=helm?.speed??(capsule??car).velocity.x;
            Collect();
            if(helm!=null)
            {
                progress=(double)collected/stars.Length;
                if(helm.info.Finished(pilot)) Win();
                else if(soakTime>.59) Lose("Кубик промок. Добавь поплавки");
                else if(pilot.y< -4.7 || Abs(pilot.x)>57 || Abs(pilot.z)>44) Lose("Кубик за пределами комнаты");
                else if(capsule!=null && (landAt>=0 && time-landAt>1.31 || time-launchTime>6)) Lose("Кубик приземлился в комнате");
                return;
            }
            progress=Clamp(pilot.x/track.finish,0,1);
            if(pilot.x>bestX+.26) { lastMove=time; bestX=pilot.x; }
            if(pilot.x>=track.finish && pilot.y>=track.finishY+.16 && Abs(pilot.z)<Track.Half) { Win(); return; }
            if(soakTime>.36) { Lose(capsule!=null?"Кубик приводнился раньше финиша":"Нужны поплавки или более лёгкая рама"); return; }
            if (pilot.y<track.Height(Max(-5,pilot.x))-3.5 || pilot.y< -4.7 || Abs(pilot.z)>Track.Half+2)
            { Lose("Кубик упал со стола"); return; }
            fallen=capsule==null && (car.turn*V.Up).y<.22?fallen+Dt:0;
            if(fallen>1.55) { Lose("Машинка перевернулась"); return; }
            if(time-lastMove>(capsule!=null?1.39:Has(Part.Rotor)?6.91:4.25) || time>90)
                Lose(capsule!=null?"Кубик не долетел":wet && Has(Part.Screw) && immersed<.13?"Опусти гребной винт в воду":
                    wet?"Тяги не хватает":"Машинка застряла");
        }
    }
}
