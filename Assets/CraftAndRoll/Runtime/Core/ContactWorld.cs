using System;
using System.Collections.Generic;
using static System.Math;

namespace CraftAndRoll
{
    // One articulated chassis, an ejected pilot and loose pieces can only hit
    // static scenery. In that case a small single-body solver is sufficient.
    // These are also the shapes used in the offline course checks.
    public sealed class Rigid
    {
        public sealed class Shape
        {
            public V anchor,center,extent;
            public Piece part;
            public Q turn=Q.Identity;
            public double radius;
        }
        public readonly List<Shape> shapes=new List<Shape>();
        public double mass,drag=.022,angularDrag=.38;
        public V position,velocity,angular,force,torque;
        public Q turn=Q.Identity;
        V inverse;
        public Rigid(double mass) { this.mass=mass; }
        public void Add(V p,V extent,Piece part=null,double radius=0)
        {
            shapes.Add(new Shape{anchor=p,part=part,center=p,extent=extent,radius=radius});
        }
        public void Rebuild(V center,Articulation joints=null)
        {
            V low=new V(1e6,1e6,1e6),high=-low;
            foreach(var s in shapes)
            {
                s.center=(joints?.Point(s.part,s.anchor)??s.anchor)-center;
                s.turn=s.part!=null && joints!=null?joints.Rotation(s.part):Q.Identity;
                var e=s.radius>0 ? new V(s.radius,s.radius,s.radius):ContactWorld.Bounds(turn*s.turn,s.extent);
                var at=turn*s.center;
                low=V.Smaller(low,at-e);
                high=V.Larger(high,at+e);
            }
            var size=high-low;
            var square=size.Scale(size);
            double f=12/mass;
            inverse=new V(f/(square.y+square.z),f/(square.x+square.z),f/(square.x+square.y));
        }
        public V InvInertia(V world) => turn*inverse.Scale(turn.Inverse*world);
        public void Apply(V push,V arm) { force+=push; torque+=arm.Cross(push); }
        public void Impulse(V j,V arm) { velocity+=j/mass; angular+=InvInertia(arm.Cross(j)); }
        public V Speed(V arm) => velocity+angular.Cross(arm);
    }

    public sealed class ContactWorld
    {
        struct Box
        {
            public Q q;
            public V p,e,bounds,u,v,w;
            public Obstacle obstacle;

            public Box(V position,V extent,Q rotation,Obstacle obstacle=null)
            {
                q=rotation; p=position; e=extent; this.obstacle=obstacle;
                u=q*V.X; v=q*V.Up; w=q*V.Z;
                bounds=u.Positive*e.x+v.Positive*e.y+w.Positive*e.z;
            }
            public double Support(V axis) => Abs(axis.Dot(u))*e.x+Abs(axis.Dot(v))*e.y+Abs(axis.Dot(w))*e.z;
            public V Closest(V point) => p+q*(q.Inverse*(point-p)).Limited(e);
            public bool Broad(V point,V radius)
            {
                var off=(point-p).Positive;
                return off.x<bounds.x+radius.x && off.y<bounds.y+radius.y && off.z<bounds.z+radius.z;
            }
        }
        struct Contact
        {
            public V normal,arm,tangent;
            public double target,inverseMass,normalSum,slideSum,slideInverse;
            public Obstacle obstacle;
            public Piece part;
        }
        readonly List<Box> scenery=new List<Box>();
        readonly List<Contact> contacts=new List<Contact>(64);
        public readonly HashSet<Obstacle> broken=new HashSet<Obstacle>();
        public Action<Piece,Obstacle,double> hit;
        public double friction=.185;
        public const double Gravity=19.2;

        public static V Bounds(Q turn,V e) =>
            (turn*V.X).Positive*e.x + (turn*V.Up).Positive*e.y + (turn*V.Z).Positive*e.z;
        public ContactWorld(Track track)
        {
            foreach(var a in track.ground)
            {
                double halfHeight=Abs(a.k)>.001?.185:2.33;
                double length=(a.b-a.a)*V.Hypot(1,a.k);
                var turn=Q.Axis(V.Z,Atan(a.k));
                var center=new V((a.b+a.a)*.5,a.h+(a.b-a.a)*a.k*.5,a.z)+turn*new V(0,-halfHeight);
                scenery.Add(new Box(center,new V(length*.5,halfHeight,a.width*.5),turn));
            }
            foreach(var ob in track.obstacles) scenery.Add(new Box(ob.Position,ob.HalfSize,Q.Identity,ob));
        }

        static double Effective(Rigid b,V d,V arm)
        {
            var n=arm.Cross(d);
            return 1/(1/b.mass+n.Dot(b.InvInertia(n)));
        }

        void Add(Rigid body,Rigid.Shape shape,Obstacle ob,V point,V n,double overlap)
        {
            var r=point-body.position;
            var v=body.Speed(r);
            double approach=v.Dot(n);
            V tangent=(v-n*approach).Unit;
            contacts.Add(new Contact{
                normal=n,arm=r,obstacle=ob,part=shape.part,
                target=Min(6,Max(0,overlap-.001)*25)+Max(0,-approach)*.035,
                inverseMass=Effective(body,n,r),tangent=tangent,slideInverse=Effective(body,tangent,r)
            });
        }

        static bool Axis(in Box a,in Box b,V delta,V axis,ref double overlap,ref V normal)
        {
            double square=axis.Square;
            if(square<1e-10) return true;
            double offset=delta.Dot(axis);
            double penetration=a.Support(axis)+b.Support(axis)-Abs(offset);
            if(penetration<=0) return false;
            if(penetration*penetration < overlap*overlap*square)
            {
                double len=Sqrt(square);
                overlap=penetration/len; normal=axis*((offset>0?1:-1)/len);
            }
            return true;
        }

        // Test the three face normals of each box and all nine edge pairs.
        // On a broad resting face use the corners rather than a single point
        // in the middle, so a long skid cannot balance on the edge of a gap.
        void Boxes(Rigid body,Rigid.Shape shape,in Box a,in Box b)
        {
            V d=a.p-b.p,n=default;
            double pen=1e6;
            if(!Axis(a,b,d,b.u,ref pen,ref n) || !Axis(a,b,d,b.v,ref pen,ref n) || !Axis(a,b,d,b.w,ref pen,ref n) ||
               !Axis(a,b,d,a.u,ref pen,ref n) || !Axis(a,b,d,a.v,ref pen,ref n) || !Axis(a,b,d,a.w,ref pen,ref n) ||
               !Axis(a,b,d,a.u.Cross(b.u),ref pen,ref n) || !Axis(a,b,d,a.u.Cross(b.v),ref pen,ref n) ||
               !Axis(a,b,d,a.u.Cross(b.w),ref pen,ref n) || !Axis(a,b,d,a.v.Cross(b.u),ref pen,ref n) ||
               !Axis(a,b,d,a.v.Cross(b.v),ref pen,ref n) || !Axis(a,b,d,a.v.Cross(b.w),ref pen,ref n) ||
               !Axis(a,b,d,a.w.Cross(b.u),ref pen,ref n) || !Axis(a,b,d,a.w.Cross(b.v),ref pen,ref n) ||
               !Axis(a,b,d,a.w.Cross(b.w),ref pen,ref n)) return;
            int first=contacts.Count;
            double plane=b.p.Dot(n)+b.Support(n);
            for (int i=0;i<8;i++)
            {
                var v=a.p+a.u*((i&1)==0?a.e.x:-a.e.x)+a.v*((i&2)==0?a.e.y:-a.e.y)+a.w*((i&4)==0?a.e.z:-a.e.z);
                double depth=plane-v.Dot(n);
                if(depth<=0 || depth>pen+.0001 || (b.Closest(v)-v).Square>.0001) continue;
                Add(body,shape,b.obstacle,v,n,depth);
            }
            if(first==contacts.Count)
            {
                V v=a.Closest(b.Closest(a.p-n*a.Support(n)));
                Add(body,shape,b.obstacle,v,n,pen);
            }
        }

        void Detect(Rigid body)
        {
            contacts.Clear();
            foreach(var s in body.shapes)
            {
                var p=body.position+body.turn*s.center;
                var q=body.turn*s.turn;
                var a=new Box(p,s.extent,q);
                double radius=s.radius;
                var e=radius>0?new V(radius,radius,radius):a.bounds;
                foreach(var b in scenery)
                {
                    if(!b.Broad(p,e) || b.obstacle!=null && broken.Contains(b.obstacle)) continue;
                    if(radius<=0) { Boxes(body,s,a,b); continue; }
                    var closest=b.Closest(p);
                    var diff=p-closest;
                    if(diff.Square>=radius*radius) continue;
                    var normal=diff.Square>1e-14 ? diff.Unit : (p-b.p).Unit;
                    Add(body,s,b.obstacle,p-radius*normal,normal,radius-diff.Length);
                }
            }
        }

        public void Step(Rigid b,double dt,bool report=false)
        {
            b.velocity*=Pow(1-b.drag,dt);
            b.angular*=Pow(1-b.angularDrag,dt);
            b.velocity+=(b.force/b.mass-V.Up*Gravity)*dt;
            b.angular+=b.InvInertia(b.torque)*dt;
            b.force=b.torque=default;
            Detect(b);
            if(contacts.Count>0)
            {
                for(int pass=0;pass<8;pass++)
                    for(int i=0;i<contacts.Count;i++)
                    {
                        var c=contacts[i];
                        double impulse=(c.target-b.Speed(c.arm).Dot(c.normal))*c.inverseMass;
                        double before=c.normalSum;
                        c.normalSum=Max(0,before+impulse);
                        b.Impulse(c.normal*(c.normalSum-before),c.arm);
                        double cap=c.normalSum*friction;
                        double previous=c.slideSum;
                        c.slideSum=Clamp(previous-b.Speed(c.arm).Dot(c.tangent)*c.slideInverse,-cap,cap);
                        b.Impulse(c.tangent*(c.slideSum-previous),c.arm);
                        contacts[i]=c;
                    }
                if(report && hit!=null) foreach(var c in contacts)
                    if(c.obstacle!=null && c.normalSum>.1*dt) hit(c.part,c.obstacle,c.normalSum/dt);
            }
            b.position+=b.velocity*dt;
            b.turn.Integrate(b.angular,dt);
        }
    }
}
