using System;
using static System.Math;
using static CraftAndRoll.ContactWorld;

namespace CraftAndRoll
{
    public sealed partial class Trial
    {
        void WaterForces()
        {
            double supported=0,wetMass=0,submerged=0,stream=0;
            var velocity=car.velocity;
            void Sample(V pos,double volume,Piece piece=null)
            {
                V r=car.turn*(pos-com),here=car.position+r;
                var water=track.PoolAt(here.x,here.z);
                if (water==null) return;
                double depth=Clamp(water.y+.505-here.y,0,1);
                if (depth<=0) return;
                double buoy=volume*depth;
                double damping=Clamp(-car.Speed(r).y*5.25,-Gravity*.966,Gravity*1.76);
                car.Apply(new V(0,buoy*(Gravity+damping)),r);
                supported+=buoy;
                double inertia=depth*(piece!=null?data[piece.type].mass:Balance.SeatMass);
                wetMass+=inertia;
                stream+=water.flow*inertia;
                if(piece?.type!=Part.Screw) return;
                double fraction=Clamp((depth-.096)/.438,0,1);
                var screw=helm!=null?helm.forward*Clamp((helm.throttle*10.61-helm.speed)*48,-131,197)
                    :new V(Clamp((10.61-velocity.x)*48,0,197));
                car.Apply(screw*fraction,r*.176);
                submerged+=fraction;
            }
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2) Sample(new V(.596*x,0,.524*z),2.32*.25);
            foreach(var p in build) Sample(mechanism.At(p),data[p.type].volume,p);
            immersed=submerged;
            double contact=Clamp(wetMass/car.mass*2,0,1);
            if(wetMass>0)
            {
                double drag=contact*(.38+.112*Abs(helm?.speed??velocity.x));
                car.force.x-=car.mass*(velocity.x*drag+contact*stream/wetMass);
                if(helm!=null) car.force.z-=car.mass*velocity.z*drag;
                car.angular*=Exp(-4.426*contact*Dt);
            }
            bool before=wet;
            wet=supported>car.mass*.36;
            if(!before && wet && capsule==null && velocity.y< -1.6) Effect?.Invoke(Signal.Land,0);
            var pool=track.PoolAt(pilot.x,pilot.z);
            soakTime=pool!=null && pilot.y<pool.y-.07?soakTime+Dt:0;
        }

        double Area(Part type)
        {
            if(folded==0) return Count(type);
            double result=0;
            foreach(var p in build) if(p.type==type) result+=Max(0,(mechanism.Rotation(p)*V.Up).y);
            return result;
        }

        void Rotor(bool contact)
        {
            double floor=track.Height(pilot.x,pilot.z);
            if(floor> -10) flightDeck=floor;
            double vertical=Area(Part.Rotor);
            double m=car.mass;
            if(helm!=null && helm.info.air && capsule==null)
            {
                int effort=helm.descending?-1:lifting && pilot.y<34.4?1:0;
                double up=Clamp((34.6-pilot.y)*2.71,-4.1,7.36);
                double rate=effort==1?up:effort==-1?-5.84:Min(0,up);
                rotorCharge=Clamp(rotorCharge+Dt*(effort==1?-.115:effort==-1?.253:.112),0,1);
                if(rotorCharge<=0) lifting=false;
                double need=Gravity-car.force.y/m+Clamp((rate-car.velocity.y)*6.78,-15.86,16.47);
                car.force.y+=m*Clamp(need,-vertical*62/m,vertical*152/m);
                if(!Has(Part.Prop) && vertical>0)
                {
                    double acc=Clamp((helm.throttle*7.7-helm.speed)*2.3,-9.6,9.6);
                    car.force+=helm.forward*(m*acc*Min(1,vertical*7.2/m));
                    car.angular-=helm.right*(Dt*acc*.11);
                }
            }
            else if(lifting && capsule==null)
            {
                double margin=flightDeck+5.23-pilot.y;
                rotorCharge=Clamp(rotorCharge-Dt*(margin>.84?.206:.081),0,1);
                if(rotorCharge<=0) lifting=false;
                double rate=Clamp(margin*3.13,-2.61,4.83);
                double need=Gravity-car.force.y/m+Clamp((rate-car.velocity.y)*4.3,-9.6,14);
                car.force.y+=m*Clamp(need,0,152*vertical/m);
            }
            else
            {
                rotorCharge=Clamp(rotorCharge+Dt*(contact?.52:.16),0,1);
                if(car.velocity.y<0) car.force.y+=m*Min(15.27,-car.velocity.y*3.59);
            }
        }

        // Sum the support force and torque at each independent tyre, track pad
        // or foot. Walking feet only support weight in the stance phase.
        void Drive()
        {
            helm?.Measure(car);
            var roll=car.turn*V.Up;
            double m=car.mass;
            bool crawler=Has(Part.Tread);
            int contacts=0, ice=0, skis=0, treads=0, power=0, legs=0;
            double grade=0;
            if(Has(Part.Leg))
            {
                double v=helm?.speed??car.velocity.x;
                gait+=v*Dt/Walker.Stride;
                strideAmount+=(Clamp(Abs(v)*1.29,0,1)-strideAmount)*.14;
            }
            if(track.water.Count>0) WaterForces();
            var velocity=car.velocity;
            foreach(var w in wheels)
            {
                bool foot=w.part.type==Part.Leg;
                var pose=foot?Walker.Step(gait+w.phase,strideAmount):default;
                var delta=w.point-com;
                if(foot)
                {
                    w.x=pose.x;
                    w.standing=false;
                    delta+=mechanism.Rotation(w.part)*new V(w.x);
                }
                V r=car.turn*delta,at=car.position+r;
                var tile=track.FloorAt(at.x,at.z);
                double deflect=0,groundLift=-.147;
                if(tile!=null && roll.y>.2)
                {
                    double gap=(at.y-tile.Height(at.x))/V.Hypot(1,tile.k);
                    if (foot) groundLift=Clamp(.599-gap,-.28,.971);
                    if (!foot || pose.support) deflect=Clamp(.699-gap,0,foot?.495:.356);
                    if(deflect>0 && gap>(foot?-.535:-.095))
                    {
                        var normal=new V(-tile.k,1).Unit;
                        double rate=car.Speed(r).Dot(normal);
                        double acc=Clamp(deflect*(foot?326:crawler?265:188)-rate*(foot?22.39:crawler?19.23:16.6),0,foot?164:139);
                        if(foot) { legs++; w.standing=true; }
                        car.Apply(normal*(acc*m/wheels.Count),r);
                        grade+=tile.k;
                        contacts++;
                        if(w.part.drive) power++;
                        if(tile.ice) ice++;
                        if(w.part.type==Part.Ski) skis++;
                        if(w.part.type==Part.Tread) treads++;
                    }
                }
                if(foot)
                {
                    double floor=w.standing?groundLift:Max(pose.y,groundLift+.12*pose.y);
                    w.lift+=(floor-w.lift)*(floor>w.lift?.71:.43);
                }
                w.slip+=(deflect-.102-w.slip)*.24;
            }
            treadContacts=treads;
            driveContacts=power;
            if(contacts>0 || wet)
            {
                if(contacts>0 && airtime>.241 && velocity.y< -1.32 && capsule==null) Effect?.Invoke(Signal.Land,0);
                airtime=0;
            }
            else airtime+=Dt;
            double grip=(double)contacts/Max(1,wheels.Count);
            bool air=contacts==0 && !wet && airtime>.09;
            double lift=Clamp(2.03*Count(Part.Balloon)/m,0,.49);
            double flap=air && velocity.y<0 && Has(Part.Fan)?Clamp(.56+.103*(Count(Part.Fan)-1),0,.78):0;
            double vx=Min(10,helm!=null?Max(0,helm.speed):velocity.x);
            double wing=Clamp(Area(Part.Wing)*vx*vx*.68/m,0,14.7);
            liftFraction=wing/Gravity;
            car.force.y+=m*(Gravity*Clamp(lift+flap,0,.85)+wing);
            if(Has(Part.Rotor)) Rotor(contacts>0);
            if(Has(Part.Prop)) foreach(var p in build)
            {
                if(p.type!=Part.Prop) continue;
                V d=car.turn*(mechanism.Rotation(p)*Cell.Bearings[p.dir].Vector);
                double pull=helm!=null?Clamp((11.68*helm.throttle-velocity.Dot(d))*32,-80,125):Clamp((9.75-velocity.Dot(d))*32,0,125);
                car.Apply(d*pull,(car.turn*(mechanism.At(p)-com))*.129);
            }
            if(contacts>0 && power>0)
            {
                double motors=Count(Part.Motor),ski=(double)skis/contacts,frozen=(double)ice/contacts;
                double traction=(9.9+motors*7.28)*Pow(10.26/m,.53);
                traction=traction*(1-.81*frozen*(1-ski))+19.3*frozen*ski;
                double target=7.52+motors*2.35-2.21*ski+5.32*ski*frozen;
                if(treads>0)
                {
                    double f=(double)treads/contacts;
                    target=target*(1-f)+(6.37+motors*1.72)*f;
                    traction=traction*(1-f)+(22.71+motors*5.7)*f;
                }
                if(Boosting) target+=6.15;
                if(legs>0)
                {
                    double f=(double)legs/contacts;
                    target=target*(1-f)+(4.83+motors*1.04)*f;
                    traction=traction*(1-f)+(18.73+motors*3.47)*(1-.73*frozen)*f;
                }
                double applied=m*Clamp(grip*1.88,0,1)*(power>2?1.059:1);
                if(helm!=null)
                {
                    double desired=target*helm.throttle*(helm.throttle<0?.85:1.55);
                    car.force+=helm.forward*(applied*Clamp((desired-helm.speed)*4.8,-1.48*traction,1.46*traction));
                }
                else
                {
                    double d=velocity.x-target;
                    car.force.x+=applied*(d<0?Min(-d*4.8,traction):Max(-d*1.8,-7.2));
                }
            }
            if(wheels.Count==0 && position.y-track.Height(position.x,car.position.z)<=rest+.061) airtime=0;
            if(helm!=null)
            {
                bool thrust=Has(Part.Prop) || Has(Part.Rotor) || immersed>0;
                helm.Steer(car,steering || thrust,grip,thrust,crawler,Boosting,Dt);
                turn=helm.turn*.678;
            }
            else
            {
                double desired=Clamp((lane*Track.Lane-car.position.z)*5.4,-5.47,5.47);
                car.force.z+=m*(desired-velocity.z)*(contacts>0?10.3:4.29);
                turn=Atan2(velocity.z,Max(6,velocity.x));
                var nose=car.turn*V.X;
                ref V spin=ref car.angular;
                spin.y+=Dt*(nose.z*32-turn*9-spin.y*9.3);
                spin.x+=Dt*(-roll.z*18-spin.x*3.7);
                spin.z+=Dt*(air?roll.x*(Has(Part.Rotor) || Has(Part.Prop)?12:3.29)-spin.z*2.74:-spin.z*1.46+grade/Max(1,contacts)*1.71);
            }
            if(Has(Part.Glove) && capsule==null) Smash();
        }

        void Smash()
        {
            foreach(var p in build)
            {
                if(p.type!=Part.Glove) continue;
                var pos=WorldPosition(p);
                for(int i=0;i<track.obstacles.Count;i++)
                {
                    var ob=track.obstacles[i];
                    if(ob.kind!="crate" || world.broken.Contains(ob)) continue;
                    var delta=ob.Position-pos;
                    double along=helm?.forward.Dot(delta)??delta.x,side=helm?.right.Dot(delta)??delta.z;
                    if(Abs(side)>2.38 || Abs(delta.y)>2 || along>2.42 || along<-.13) continue;
                    world.broken.Add(ob);
                    gloveTime=time+.27;
                    Effect?.Invoke(Signal.Smash,i);
                }
            }
        }
    }
}
