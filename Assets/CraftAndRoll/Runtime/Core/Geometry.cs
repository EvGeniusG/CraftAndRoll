using System;
using static System.Math;

namespace CraftAndRoll
{
    // Simulation space: +X along the course, +Y up, +Z to the right of the pilot.
    // Doubles keep the 100 Hz replay independent of display resolution & frame rate.
    [Serializable]
    public struct V
    {
        public double x, y, z;
        public V(double x, double y = 0, double z = 0) { this.x = x; this.y = y; this.z = z; }
        public static readonly V X = new V(1), Up = new V(0, 1), Z = new V(0, 0, 1);
        public double Square => x * x + y * y + z * z;
        public double Length => Sqrt(Square);
        public V Unit => this / Max(1e-12, Length);
        public double Dot(V v) => x * v.x + y * v.y + z * v.z;
        public V Cross(V v) => new V(y * v.z - z * v.y, z * v.x - x * v.z, x * v.y - y * v.x);
        public V Scale(V v) => new V(x * v.x, y * v.y, z * v.z);
        public V Positive => new V(Abs(x), Abs(y), Abs(z));
        public V Limited(V e) => new V(Clamp(x, -e.x, e.x), Clamp(y, -e.y, e.y), Clamp(z, -e.z, e.z));
        public static V Smaller(V a, V b) => new V(Min(a.x,b.x), Min(a.y,b.y), Min(a.z,b.z));
        public static V Larger(V a, V b) => new V(Max(a.x,b.x), Max(a.y,b.y), Max(a.z,b.z));
        public static V operator +(V a, V b) => new V(a.x+b.x, a.y+b.y, a.z+b.z);
        public static V operator -(V a, V b) => new V(a.x-b.x, a.y-b.y, a.z-b.z);
        public static V operator -(V a) => new V(-a.x,-a.y,-a.z);
        public static V operator *(V a, double s) => new V(a.x*s, a.y*s, a.z*s);
        public static V operator *(double s, V a) => a*s;
        public static V operator /(V a, double s) => a*(1/s);
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2})";
        public static double Hypot(double a, double b) => Sqrt(a*a+b*b);
    }

    public struct Q
    {
        public double x, y, z, w;
        public static readonly Q Identity = new Q(0,0,0,1);
        public Q(double x, double y, double z, double w)
        {
            this.x=x; this.y=y; this.z=z; this.w=w;
        }
        public static Q Axis(V axis, double radians)
        {
            double sn=Sin(radians*0.5);
            return new Q(axis.x*sn, axis.y*sn, axis.z*sn,Cos(radians*0.5));
        }
        public Q Inverse => new Q(-x,-y,-z,w);
        public static Q operator *(Q a,Q b) => new Q(
            a.w*b.x + a.x*b.w + a.y*b.z - a.z*b.y,
            a.w*b.y + a.y*b.w + a.z*b.x - a.x*b.z,
            a.w*b.z + a.z*b.w + a.x*b.y - a.y*b.x,
            a.w*b.w - a.x*b.x - a.y*b.y - a.z*b.z);
        public static V operator *(Q a,V v)
        {
            var n=new V(a.x,a.y,a.z);
            var t=2*n.Cross(v);
            return v+a.w*t+n.Cross(t);
        }
        public void Integrate(V angular, double dt)
        {
            var d=new Q(angular.x,angular.y,angular.z,0)*this;
            x+=d.x*dt*0.5; y+=d.y*dt*0.5; z+=d.z*dt*0.5; w+=d.w*dt*0.5;
            double f=1/Sqrt(x*x+y*y+z*z+w*w);
            x*=f; y*=f; z*=f; w*=f;
        }
    }

    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int x,y,z;
        public Cell(int x, int y = 0, int z = 0) { this.x=x; this.y=y; this.z=z; }
        public bool Equals(Cell b) => x==b.x && y==b.y && z==b.z;
        public override bool Equals(object obj) => obj is Cell p && Equals(p);
        public override int GetHashCode() => (x*29+y)*13+z;
        public bool NextTo(Cell b) => Abs(x-b.x)+Abs(y-b.y)+Abs(z-b.z)==1;
        public static Cell operator +(Cell a, Cell b) => new Cell(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Cell operator -(Cell a, Cell b) => new Cell(a.x-b.x,a.y-b.y,a.z-b.z);
        public static readonly Cell[] Bearings = { new Cell(1), new Cell(0,1), new Cell(-1), new Cell(0,-1), new Cell(0,0,1), new Cell(0,0,-1) };
        public V Vector => new V(x,y,z);
        public V Position => new V(x-2.5,y,1.68*z);
        public bool Seat => z==0 && (x==2 || x==3) && y==0;
        public bool Cabin => z==0 && (x==2 || x==3) && y>=0 && y<3;
        public bool Inside => x>=-4 && x<=9 && y>=-4 && y<=6 && z>=-2 && z<=2;
        public override string ToString() => $"{x},{y},{z}";
    }
}
