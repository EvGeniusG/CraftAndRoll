using System;
using System.Collections.Generic;
using static System.Math;

namespace CraftAndRoll
{
    // Arc-length mapping. The deck, props, suspension and camera share this frame
    // of reference. In free driving, coordinates are already in room space.
    public sealed class CoursePath
    {
        struct Leg { public double start,end,theta,rate,x,z; }
        readonly List<Leg> legs=new List<Leg>();
        public readonly int route;
        public CoursePath(int route)
        {
            this.route=route;
            if (route<0) return;
            double s=0,x=-34,z=24,yaw=0;
            void Append(double length,double turn=0)
            {
                legs.Add(new Leg {x=x,z=z,start=s,end=s+length,theta=yaw,rate=turn/length});
                s+=length;
                var p=At(new V(s)); x=p.x; z=p.z; yaw+=turn;
            }
            void Bend(double radius,int sign=1) => Append(radius*PI*.5,sign*PI*.5);
            switch(route)
            {
                case 1:
                    Append(18); Bend(16); Append(13); Bend(16,-1); Append(13); Bend(15,-1); Append(24); Bend(14,-1); break;
                case 2:
                    Append(46); Bend(16); Append(16); Bend(16); Append(45); Bend(16); break;
                default:
                    Append(22); Bend(14.5); Append(19); Bend(14.5); Append(19); Bend(14); Append(16); Bend(14); break;
            }
        }
        Leg Find(double x)
        {
            foreach(var l in legs) if (x<=l.end) return l;
            return legs[legs.Count-1];
        }
        public Q Turn(double x)
        {
            if (route<0) return Q.Identity;
            var l=Find(x);
            return Q.Axis(V.Up,l.theta+l.rate*(x-l.start));
        }
        public V At(V v)
        {
            if (route<0) return v;
            var l=Find(v.x);
            double t=v.x-l.start,yaw=l.theta+l.rate*t,c=Cos(yaw),sn=Sin(yaw);
            return new V(l.x+v.z*sn+(l.rate==0?t*c:(sn-Sin(l.theta))/l.rate),v.y,
                         l.z+v.z*c+(l.rate==0?-t*sn:(c-Cos(l.theta))/l.rate));
        }
    }

    public sealed class Helm
    {
        public readonly Room info;
        public double heading, speed, turn;
        public double throttle {get; private set;}
        public double steering {get; private set;}
        public bool descending;
        public V forward=V.X,right=V.Z;
        public Helm(Room room) { info=room; }
        static double Axis(double x) => double.IsNaN(x) || double.IsInfinity(x) ? 0 : Clamp(x,-1,1);
        public void Input(double power, double steer) { throttle=Axis(power); steering=Axis(steer); }
        public void Measure(Rigid body)
        {
            var nose=body.turn*V.X;
            if(V.Hypot(nose.x,nose.z)>.19) heading=Atan2(nose.z,nose.x);
            forward=new V(Cos(heading),0,Sin(heading));
            right=new V(-forward.z,0,forward.x);
            speed=body.velocity.Dot(forward);
        }
        public void Steer(Rigid body,bool canTurn,double grip,bool thrust,bool tracks,bool boost,double dt)
        {
            var bank=body.turn*V.Up;
            double slip=body.velocity.Dot(right),effort=canTurn?steering:0;
            double rate=tracks || thrust?1.89:Min(1.82,.38+.273*Abs(speed));
            double torque=effort*rate*(throttle<-.13?-1:1);
            turn+=(effort-turn)*(1-Exp(-dt*12.7));
            ref V spin=ref body.angular;
            spin.y+=(-torque-spin.y)*(1-Exp(-dt*(grip>0 || thrust?9.8:3.31)));
            double correction=grip>0?24:11;
            spin.x+=(-bank.z*correction-spin.x*4.68)*dt;
            spin.z+=(bank.x*correction-spin.z*4.68)*dt;
            double drag=grip>0?11.2:thrust?4.8:1.39;
            body.force-=right*(slip*drag*body.mass);
            if(!boost && Abs(throttle)<.03) body.force-=forward*(body.mass*speed*(grip>0?4.63:thrust?2.16:.51));
            if(body.velocity.Square>41*41) body.velocity=body.velocity.Unit*41;
        }
    }
}
