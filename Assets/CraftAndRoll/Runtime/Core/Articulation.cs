using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    // One solver supplies the workbench preview, the visual pose and every contact patch.
    public sealed class Articulation
    {
        public sealed class Link
        {
            public Piece head;
            public Piece[] load;
            public bool blocked;
            public bool Hinge => head.type==Part.Hinge;
            public Q Rotation(double amount)
            {
                int d=head.dir;
                V axis=d==4 ? -V.X : d==5 ? V.X : V.Z;
                return Q.Axis(axis,amount*PI*.5*(d==1 || d==2?-1:1));
            }
        }
        public const double Stroke=2.24;
        public readonly List<Link> links=new List<Link>();
        readonly Dictionary<Piece,V> offsets=new Dictionary<Piece,V>();
        readonly Dictionary<Piece,Q> rotations=new Dictionary<Piece,Q>();
        public V At(Piece p) => offsets.TryGetValue(p,out var delta) ? p.Position+delta : p.Position;
        public Q Rotation(Piece p) => rotations.TryGetValue(p,out var q) ? q : Q.Identity;
        public V Point(Piece p,V before) => p==null ? before : At(p)+Rotation(p)*(before-p.Position);

        static bool Overlap(V a,V b) => Abs(a.x-b.x)<.768 && Abs(a.y-b.y)<.767 && Abs(a.z-b.z)<1.17;

        // Only move the component reached through the cap. A second brace back
        // to the cockpit pins the cap even if the mechanism itself is powered.
        static Link Evaluate(Piece[] car, Piece head)
        {
            var bearing=Cell.Bearings[head.dir];
            var pin=head.Cell+bearing;
            var tip=Array.Find(car,p=>p.Cell.Equals(pin));
            var rest=Assembly.Reachable(car.Where(p=>p!=head).ToArray());
            var arm=new List<Piece>();
            if (tip!=null && !rest.Contains(tip)) arm.Add(tip);
            for (int i=0;i<arm.Count;i++)
            {
                var joint=arm[i];
                if (!joint.type.Holds()) continue;
                foreach(var p in car)
                    if (p!=head && joint.Cell.NextTo(p.Cell) && (!p.Axle || p.y==joint.y-1) && !rest.Contains(p) && !arm.Contains(p))
                        arm.Add(p);
            }
            var link=new Link {head=head,load=arm.ToArray(),blocked=arm.Count==0};
            if (link.blocked) return link;
            var walls=car.Where(p=>p!=head && !arm.Contains(p)).ToList();
            for(int y=0;y<3;y++) for(int x=2;x<=3;x++) walls.Add(new Piece(Part.Block,new Cell(x,y)));
            if (!link.Hinge)
            {
                foreach(var p in arm)
                {
                    var c=p.Cell;
                    for(int i=0;i<(bearing.z==0?3:2);i++)
                    {
                        c+=bearing;
                        if(walls.Any(q=>q.Cell.Equals(c))) link.blocked=true;
                    }
                }
            }
            else
            {
                for(int i=1;i<=12 && !link.blocked;i++)
                {
                    var q=link.Rotation(i/12.0);
                    foreach(var p in arm)
                    {
                        var moved=head.Position+q*(p.Position-head.Position);
                        if (walls.Any(w=>Overlap(w.Position,moved))) link.blocked=true;
                    }
                }
            }
            return link;
        }

        public Articulation(Piece[] car)
        {
            foreach(var head in car) if (head.type.IsLink()) links.Add(Evaluate(car,head));
            links.Sort((a,b)=>a.load.Length.CompareTo(b.load.Length));
            var pivots=links.Where(l=>l.Hinge && !l.blocked).ToArray();
            if (pivots.Length<2) return;
            var conflicts=new HashSet<Link>();
            for(int step=1;step<=12;step++)
            {
                Pose(0,step/12.0);
                for(int i=0;i<pivots.Length;i++) for(int j=i+1;j<pivots.Length;j++)
                {
                    var a=pivots[i]; var b=pivots[j];
                    if(a.load.Contains(b.head) || b.load.Contains(a.head)) continue;
                    if (a.load.Any(p=>b.load.Any(q=>Overlap(At(p),At(q))))) { conflicts.Add(a); conflicts.Add(b); }
                }
            }
            foreach(var link in conflicts) link.blocked=true;
            Pose(0,0);
        }

        public void Pose(double extension,double folded)
        {
            offsets.Clear();
            rotations.Clear();
            if(extension>0)
                foreach(var link in links)
                {
                    if(link.blocked || link.Hinge) continue;
                    var motion=Cell.Bearings[link.head.dir].Vector*(extension*Stroke);
                    foreach(var p in link.load) offsets[p]=At(p)-p.Position+motion;
                }
            if(folded<=0) return;
            // Smallest branches first, so a moving child inherits its parent's pose.
            foreach(var link in links)
            {
                if(link.blocked || !link.Hinge) continue;
                var pivot=At(link.head);
                var turn=link.Rotation(folded);
                foreach(var p in link.load)
                {
                    offsets[p]=pivot+turn*(At(p)-pivot)-p.Position;
                    rotations[p]=turn*Rotation(p);
                }
            }
        }
    }

    public sealed class Balance
    {
        public const double SeatMass=5.1;
        public double mass=SeatMass, capacity=2.32, top=2.31,bottom=-.452;
        public double rear=double.PositiveInfinity,front=double.NegativeInfinity;
        public int steering, drive, axles;
        public V center;
        public double Height => top-bottom;
        public Balance(Catalog data, IList<Piece> car)
        {
            foreach(var p in car)
            {
                var v=p.Position;
                var def=data[p.type];
                mass+=def.mass; capacity+=def.volume;
                center+=v*def.mass;
                bottom=Min(bottom,v.y-(p.Axle?.598:.452));
                top=Max(top,v.y+(p.type==Part.Balloon?1.644:.452));
                if (!p.Axle) continue;
                double extra=p.type==Part.Tread?.88:0;
                rear=Min(rear,v.x-extra);
                front=Max(front,v.x+extra);
                axles++;
                if (p.drive) drive++;
                if (p.steer) steering++;
            }
            center/=mass;
        }
    }

    public static class Walker
    {
        public const double Stride=2.24, Hip=.718, Ankle=-.407, Segment=.798;
        public static (double x,double y,bool support) Step(double cycle, double amount)
        {
            const double planted=.655, span=Stride*planted;
            double u=cycle-Floor(cycle);
            if(u<planted) return ((span*.5-u*Stride)*amount,0,true);
            double f=(u-planted)/(1-planted);
            return ((f*f*(3-2*f)-.5)*span*amount, Pow(Sin(f*PI),1.37)*.897*amount,amount<.08);
        }
        public static (V knee, V foot) Solve(double x,double lift,int bend)
        {
            double y=Ankle+lift-Hip;
            double length=Max(.001,V.Hypot(x,y));
            double reach=Min(2*Segment-.0002,length);
            var ray=new V(x,y)/length;
            double height=Sqrt(Max(0,Segment*Segment-reach*reach*.25))*bend;
            var hip=new V(0,Hip);
            return (hip+ray*(reach*.5)+new V(-ray.y,ray.x)*height,hip+ray*reach);
        }
    }
}
