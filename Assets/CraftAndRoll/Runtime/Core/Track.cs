using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    [Serializable]
    public struct Segment
    {
        public string type;
        public int lane;
        public Segment(string type,int lane=0) { this.type=type; this.lane=lane; }
    }

    [Serializable]
    public sealed class Slab
    {
        public double a,b,h,k,z,width;
        public bool ice;
        public double Height(double x) => h+(x-a)*k;
    }

    [Serializable]
    public sealed class Water { public double a,b,y,flow; }

    [Serializable]
    public sealed class Obstacle
    {
        public double x,y,z,w,h,d;
        public string kind;
        public V Position => new V(x,y,z);
        public V HalfSize => new V(w,h,d)*.5;
    }

    [Serializable]
    public sealed class Cue
    {
        public Part action;
        public double x;
        public Cue() {}
        public Cue(Part action,double x) { this.action=action; this.x=x; }
    }

    [Serializable]
    public sealed class Room
    {
        public V start,goal;
        public bool air,boat;
        public string Id => air?"flightRace":boat?"boatRace":"roomRace";
        public string Title => air?"Под потолком":boat?"В бассейне":"По комнате";
        public double Distance(V p) => V.Hypot(p.x-goal.x,p.z-goal.z);
        public bool Finished(V p) => air
            ? Distance(p)<3.72 && p.y>goal.y+.23 && p.y<goal.y+2.35
            : Distance(p)<(boat?2.16:3.72) && p.y>.08 && p.y<13.75;
    }

    [Serializable]
    public sealed class Track
    {
        public const double Lane=3.12, Half=5.28, Step=16, Begin=7;
        public Room room;
        public Segment[] segments;
        public List<Slab> ground=new List<Slab>();
        public List<Water> water=new List<Water>();
        public List<Obstacle> obstacles=new List<Obstacle>();
        public List<V> stars=new List<V>();
        public List<Cue> cues=new List<Cue>();
        public double finish,finishY;

        public Slab FloorAt(double x,double z=0)
        {
            foreach(var tile in ground)
                if(x>=tile.a && x<tile.b && Abs(z-tile.z)<=tile.width*.5) return tile;
            return null;
        }
        public Water PoolAt(double x,double z=0)
        {
            if (Abs(z)<Half+.06) foreach(var pool in water) if (x>=pool.a && x<pool.b) return pool;
            return null;
        }
        public double Height(double x,double z=0) => FloorAt(x,z)?.Height(x)??-50;
        public double Surface(double x,double z=0) => Max(Height(x,z),PoolAt(x,z)?.y??-50);
        public static bool Liquid(string t) => t=="pool" || t=="current" || t=="buoys" || t=="canal" || t=="marine" || t=="aqueduct" || t=="harbor";
        public static Track For(Level level,Piece[] car)
        {
            var track=Build(level.segments);
            if(level.slug=="lab-mast" && !car.Any(p=>p.type==Part.Piston))
            {
                bool hinge=car.Any(p=>p.type==Part.Hinge);
                if(hinge || car.Any(p=>p.type==Part.Latch))
                    track.cues=new List<Cue>{new Cue(hinge?Part.Hinge:Part.Latch,track.stars[1].x+6.85)};
            }
            return track;
        }

        // Height is carried across adjacent tiles. Lane offsets and star heights
        // are authored in the same stud units as the suspension and camera path.
        public static Track Build(Segment[] segments)
        {
            var track=new Track {segments=segments};
            double h=0;
            void Deck(double a,double b,double? to=null,double width=2*Half,bool ice=false)
            {
                track.ground.Add(new Slab{a=a,b=b,h=h,k=((to??h)-h)/(b-a),width=width,ice=ice});
                h=to??h;
            }
            void Stripe(Part part,double where) => track.cues.Add(new Cue(part,where));
            if (Liquid(segments[0].type)) track.water.Add(new Water{a=-15,b=Begin,y=h+.266});
            else Deck(-15,Begin);
            for (int i=0;i<segments.Length;i++)
            {
                string t=segments[i].type;
                double a=Begin+Step*i,b=a+Step,x=a+8,initial=h;
                double sx=x,sy=1.86,sz=segments[i].lane*Lane;
                void Solid(string kind,double w,double ht,double d,double z=0,double? bottom=null,double? cx=null)
                {
                    track.obstacles.Add(new Obstacle{kind=kind,x=cx??x,y=(bottom??h)+ht*.5,z=z,w=w,h=ht,d=d});
                }
                switch(t)
                {
                    case "pool": case "current": case "buoys": case "canal": case "marine": case "aqueduct": case "harbor":
                        track.water.Add(new Water{a=a,b=b,y=h+.266,flow=t=="current"?17.4:0});
                        if (i>0 && !Liquid(segments[i-1].type)) { Deck(a,a+2.56,h-1.6); h=initial; }
                        if (i+1<segments.Length && !Liquid(segments[i+1].type)) { h-=2; Deck(b-5.24,b,initial); }
                        if (t=="canal" || t=="aqueduct")
                        {
                            Solid("roof",3.31,1.14,10.8,0,h+(t=="canal"?3.46:3.039));
                            Stripe(t=="canal"?Part.Piston:Part.Hinge,x-(t=="canal"?7.55:8.55));
                        }
                        if (t=="marine" || t=="harbor")
                        {
                            sy=t=="marine"?6.9:6.48;
                            Stripe(t=="marine"?Part.Piston:Part.Hinge,x-6.75);
                        }
                        if(t=="buoys") for(int side=-1;side<=1;side+=2)
                        {
                            double d=Half-side*sz-1.944;
                            if(d>.32) Solid("buoy",1.31,2.38,d,side*(Half-d/2),h-.82);
                        }
                        break;
                    case "hill":
                        Deck(a,a+5,h+1.65); Deck(a+5,x+1); Deck(x+1,b-2,initial); Deck(b-2,b); break;
                    case "ice": case "climb":
                        bool icy=t=="ice";
                        Deck(a,a+3,h,Half*2,icy); Deck(a+3,x+2,h+(icy?3.9:5.68),Half*2,icy); Deck(x+2,b,h,Half*2,icy);
                        sx=x+3; break;
                    case "high": Deck(a,b); sy=5.12; break;
                    case "beacon": Deck(a,b); sy=8.048; Stripe(Part.Piston,x-6.75); break;
                    case "shutter": case "drop":
                        Deck(a,b); Solid("roof",4.31,1.14,10.8,0,h+3.895);
                        Stripe(t=="shutter"?Part.Piston:Part.Latch,x-7.55); break;
                    case "underpass": Deck(a,b); Solid("roof",4.28,1.14,10.8,0,h+3.915); Stripe(Part.Hinge,x-9.83); break;
                    case "signal": Deck(a,b); sy=7.98; Stripe(Part.Hinge,x-5.73); break;
                    case "slot": case "gate":
                        Deck(a,b);
                        bool gate=t=="gate";
                        for(int side=-1;side<=1;side+=2) Solid("books",gate?3.11:3.08,gate?5.31:6.07,3.546,3.54*side);
                        Stripe(gate?Part.Latch:Part.Hinge,x-(gate?7.41:10.45)); break;
                    case "spread": Deck(a,b); Stripe(Part.Hinge,x-6.63); break;
                    case "letter": Deck(a,b); Solid("roof",5,1.14,10.8,0,h+3.077); break;
                    case "stairs": case "descent":
                        double rise=t=="stairs"?.89:-.76;
                        Deck(a,a+3.22,t=="descent"?Max(2.28,h):h);
                        for (int n=0;n<3;n++) { h+=rise; Deck(a+3.22+3.66*n,n<2?a+3.22+3.66*(n+1):b); }
                        sx=x+5.25; sy=2.55; break;
                    case "sleepers":
                        Deck(a,a+2.55);
                        for(int n=0;n<4;n++)
                        {
                            h=initial+(n%2==1?0:.755);
                            Deck(a+2.55+2.697*n,a+2.55+2.697*(n+1));
                        }
                        Deck(a+2.55+2.697*4,b); sx=x+.65; sy=2.04; break;
                    case "ridge": Deck(a,b); Solid("step",10.98,1.367,1.288); sy=3.176; break;
                    case "twins":
                        for(int side=-1;side<=1;side+=2) track.ground.Add(new Slab{a=a,b=b,h=h,width=2.86,z=2.91*side});
                        break;
                    case "chasm": Deck(a,a+1.08); Deck(b-1.08,b); sy=5.56; break;
                    case "runway": Deck(a,a+5.88,h+2.35); h=initial; Deck(a+15.733,b); sy=5.61; sx=x+2; break;
                    case "tunnel": Deck(a,b); Solid("roof",5,1.14,10.8,0,h+3.99); break;
                    case "left": case "right": Deck(a,b); Solid("books",2.52,4.16,6.52,t=="left"?2.03:-2.03); break;
                    case "slalom": Deck(a,b); Solid("books",3.08,3.8,2.88); break;
                    case "narrow": Deck(a,b,h,4.19); break;
                    case "step": Deck(a,x); h+=1.38; Deck(x,b); Stripe(Part.Spring,x-3.85); sx+=1.33; sy=2.55; break;
                    case "loft": Deck(a,x); h+=3.07; Deck(x+1.05,b); Stripe(Part.Spring,x-4.1); sx+=1.75; sy=4.4; break;
                    case "crates":
                        Deck(a,b);
                        for(int n=-2;n<=2;n++) Solid("crate",1.8,2.92,2.081,n*2.087);
                        sx+=2.4; break;
                    case "seam": case "gap": case "canyon":
                        double span=t=="seam"?2.26:t=="gap"?4.26:8.6;
                        Deck(a,x-span/2); Deck(x+span/2,b); Stripe(Part.Spring,x-span/2-1.715); sy=4.83; break;
                    case "broken": Deck(a,a+3.4); Deck(a+4.76,a+10.5); Deck(a+11.89,b); break;
                    case "ramp":
                        Deck(a,a+6,h+2.1); h=initial; Deck(a+12.8,b); Stripe(Part.Rocket,a+.55); sy=5.81; break;
                    case "tower": case "wall": case "final":
                        Deck(a,b); Solid("wall",1.05,t=="wall"?3.94:t=="tower"?6.32:5.19,Half*2,0,h,x+3.6);
                        Stripe(Part.Eject,x-1.07); sx+=4.53; sy=t=="tower"?7.86:6.01; break;
                    default: Deck(a,b); break;
                }
                double surface=track.Height(sx,sz);
                if (i==0 || i==segments.Length/2 || i==segments.Length-1)
                    track.stars.Add(new V(sx,(surface < -10?h:surface)+sy,sz));
            }
            var end=segments[segments.Length-1].type;
            double length=Begin+Step*segments.Length;
            track.finish=length+(end=="wall" || end=="tower" || end=="final"?1.31:3);
            track.finishY=h;
            if (Liquid(end)) track.water.Add(new Water{a=length,b=track.finish+9,y=h+.266});
            else Deck(length,track.finish+9);
            return track;
        }
    }
}
