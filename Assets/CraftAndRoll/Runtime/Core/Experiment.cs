using System;
using System.Linq;

namespace CraftAndRoll
{
    // An experiment is stamped for what worked on the track, not merely for
    // carrying a particular part. The three solutions share identical scenery.
    public sealed class Experiment
    {
        readonly Level level;
        readonly Trial s;
        readonly bool wheels;
        readonly Piece[] afterRelease;
        bool before,after,unsupported=true,passed,jumped,caught;
        int wetTicks,screwTicks;
        Piece antenna;
        double wingShare;
        string stamp="", score="";
        public Badge Award => s.status==Result.Won && s.original.Length<=level.Limit ?
            Array.Find(level.goals,g=>g.id==score):null;
        public Experiment(Level level,Trial trial)
        {
            this.level=level; s=trial;
            wheels=s.wheels.Count>0;
            afterRelease=Assembly.Release(s.original);
        }
        public string Reading()
        {
            double x=s.pilot.x;
            if (s.capsule!=null || !s.Active) return "";
            if(level.slug=="lab-gap" && x>=7 && x<44.6)
            {
                if(score=="bounce") return "Стык пройден · прыжок";
                if(score=="crawl") return "Есть опора на гусеницах";
                if(s.Has(Part.Wing)) return $"Крылья · {(int)(100*(passed?wingShare:s.liftFraction))} % веса";
            }
            if(level.slug=="lab-bay" && x>=26 && x<52)
            {
                if(s.wet && s.immersed>.18) return "Гребной винт в воде";
                if(!s.wet && !s.Grounded) return "Над водой";
                if(s.wet && s.Has(Part.Prop) && !wheels) return "На воздушной тяге";
            }
            return antenna!=null && !passed?"Магнит взял звезду":"";
        }
        public string Feedback()
        {
            if(level.slug=="lab-gap" && s.Has(Part.Wing) && wingShare<1.0/3)
                return $"На стыке крылья держали {(int)(100*wingShare)} % веса. Ускорься, облегчи раму или добавь крылья.";
            if(level.slug=="lab-mast") return stamp==""?"Достань вторую звезду магнитом на подвижной мачте.":"Убери мачту до того, как Кубик попадёт под перекладину.";
            return "Свой способ! Какие ещё машины здесь пройдут?";
        }
        public void Sample()
        {
            if(s.capsule!=null) return;
            double x=s.pilot.x;
            if(level.slug=="lab-gap")
            {
                const double middle=Track.Begin+Track.Step*1.5;
                if(s.springTime>s.time && x>=middle-6 && x<middle) jumped=true;
                if(passed || x<middle) return;
                passed=true;
                wingShare=s.liftFraction;
                if(jumped && s.airtime>.064) score="bounce";
                else if(!jumped && !s.Has(Part.Rotor))
                {
                    if(wingShare>=1.0/3) score="glide";
                    else if(s.treadContacts>0 && !s.Has(Part.Wing)) score="crawl";
                }
            }
            else if(level.slug=="lab-bay")
            {
                const double a=Track.Begin+Track.Step,b=a+Track.Step*2;
                if(x<a && s.driveContacts>0) before=true;
                if(x>b && s.driveContacts>0) after=true;
                if(x>=a && x<=b)
                {
                    if(s.wet) { wetTicks++; if(s.immersed>.18) screwTicks++; }
                    if(x>a+5 && x<b-6 && s.Grounded) unsupported=false;
                }
                if (x<=b) return;
                if(wetTicks==0 && unsupported) score="dry";
                else if(screwTicks>=22 && before && after) score="swim";
                else if(wetTicks>=22 && s.Has(Part.Prop) && !wheels && !s.original.Any(p=>p.type==Part.Screw)) score="skiff";
            }
            else
            {
                if(s.stars[1] && !caught)
                {
                    caught=true;
                    var m=Array.Find(s.build,p=>p.type==Part.Magnet);
                    if(m==null || (s.track.stars[1]-s.WorldPosition(m)).Length>4.095) return;
                    antenna=m;
                    if(s.extension>.42 && s.mechanism.links.Any(l=>!l.Hinge && !l.blocked && l.load.Contains(m))) stamp="lift";
                    else if(s.folded<.2 && s.mechanism.links.Any(l=>l.Hinge && !l.blocked && l.load.Contains(m))) stamp="bend";
                    else if(!afterRelease.Contains(m)) stamp="release";
                }
                var gate=s.track.obstacles[0];
                if(antenna==null || passed || x<gate.x-gate.w*.5) return;
                passed=true;
                if(stamp=="lift" && s.extension<.2 && s.build.Contains(antenna) ||
                   stamp=="bend" && s.folded>.82 && s.build.Contains(antenna) ||
                   stamp=="release" && s.debris.ContainsKey(antenna)) score=stamp;
            }
        }
    }
}
