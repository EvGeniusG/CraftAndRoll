using System;
using System.Linq;
using CraftAndRoll;
using static System.Math;

internal static partial class Program
{
    static Trial Free(Piece[] car)=>new Trial(data,data.FreeRoom(car),car);
    static void RoomCourses()
    {
        Navigate(Free(data.plans[9].start),new(double x,double z)[]{
            (-3,14),(2,14),(11,14),(22.5,14),(32,14),(41,19),(41,27),(47,26),(47,8),(47,-.5),
            (39,0),(31,0),(12,0),(3,0),(2,-9),(6,-22),(12,-24),(26,-23),(25,-32),(20,-32),
            (3,-29),(-4,-27),(-7,-23),(-22,-22),(-33,-22),(-43,-22),(-44,-8),(-44,5),(-40,15),
            (-35,25),(-25,25),(-9,24),(-6,10),(-6,-14)});
        Navigate(Free(data.plans[8].start),new(double x,double z)[]{ (17,0),(25,2.36),(33,-1.84),(39,0) });
        var bee=data.plans[0].start;
        double fast=Fly(Free(bee));
        double slow=Fly(Free(bee.Where(p=>p.type!=Part.Prop && p.type!=Part.Magnet).ToArray()));
        Check(fast<slow,"propeller helps drone");
        var flight=Free(bee);
        flight.Fire(Part.Rotor);
        for(int i=0;i<681;i++) flight.Advance();
        Check(flight.pilot.y>33 && flight.pilot.y<36,"ceiling");
        flight.lifting=false;
        for(int i=0;i<200;i++) flight.Advance();
        Check(Abs(flight.car.velocity.y)<.04,"hover");
        flight.helm.descending=true;
        for(int i=0;i<140;i++) flight.Advance();
        Check(flight.pilot.y<29 && flight.pilot.y>24,"descend");
        var land=Free(data.plans[2].start);
        land.helm.Input(1,0);
        for(int n=0;n<120;n++) land.Advance();
        Check(land.helm.speed>8,"room acceleration");
        land.helm.Input(0,0);
        for(int n=0;n<95;n++) land.Advance();
        Check(Abs(land.helm.speed)<.26,"braking");
        land.helm.Input(-.85,0);
        for(int n=0;n<150;n++) land.Advance();
        Check(land.helm.speed< -4 && land.position.x<0,"reversing");
    }

    static void Navigate(Trial t,(double x,double z)[] path)
    {
        var helm=t.helm;
        int i=0; bool wet=false;
        for(int n=0;n<7500 && t.Active;n++)
        {
            var p=t.pilot;
            var (x,z)=path[i];
            double dx=x-p.x,dz=z-p.z,d=V.Hypot(dx,dz);
            double a=Atan2(dz,dx)-helm.heading,angle=Atan2(Sin(a),Cos(a));
            bool target=t.track.stars.Any(v=>v.x==x && v.z==z);
            if(d<(target?1.273:2.386) && i+1<path.Length) i++;
            double power=Abs(angle)>1.24?.13:Abs(angle)>.59?.31:d>3?.726:.45;
            helm.Input(power,angle*1.72);
            t.Advance();
            wet|=t.wet;
        }
        Console.WriteLine($"{helm.info.Title} {t.status}, stars {t.collected}/{t.stars.Length}, t={t.time:F2}, {t.pilot} {t.fail}");
        Check(wet && t.status==Result.Won && t.collected==t.stars.Length,"water navigation at "+i);
    }

    static double Fly(Trial t)
    {
        var h=t.helm;
        int k=0;
        double altitude=0;
        for(int i=0;i<5700 && t.Active;i++)
        {
            var p=t.pilot;
            var target=k==t.stars.Length?h.info.goal+new V(0,1.6):t.track.stars[k];
            var r=target-p;
            double d=V.Hypot(r.x,r.z),a=Atan2(r.z,r.x)-h.heading,theta=Atan2(Sin(a),Cos(a));
            if(d<1.6 && k<t.stars.Length && t.stars[k]) { k++; continue; }
            double rate=Abs(theta)>1.24?.03:Abs(theta)>.59?.27:d>4?.767:Min(.33,d*.125);
            h.Input(d<.59?0:rate*(Abs(r.y)>4.5 && d<5?.155:1),theta*1.72);
            double delta=(k==t.stars.Length && d>5?13-p.y:r.y)-t.car.velocity.y*.15;
            h.descending=delta<-.39;
            if(delta>.39 && !t.lifting) t.Fire(Part.Rotor);
            else if(delta<=.39) t.lifting=false;
            t.Advance();
            altitude=Max(altitude,p.y);
        }
        Console.WriteLine($"Flight {t.status}, stars {t.collected}/{t.stars.Length}, t={t.time:F2}, {t.pilot} {t.fail}");
        Check(t.status==Result.Won && t.collected==8 && altitude>30 && t.pilot.y<10.1,"landing");
        return t.time;
    }
}
