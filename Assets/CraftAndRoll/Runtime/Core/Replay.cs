using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    // One short-lived tape per attempt. It contains transforms, never inputs:
    // rewinding cannot re-award a star, play a sound or commit another purchase.
    public sealed class Replay
    {
        public struct WheelPose
        {
            public Piece piece;
            public int side;
            public float travel,x,lift;
        }
        public struct Loose
        {
            public Piece piece;
            public V position;
            public Q turn;
        }
        public readonly struct Moment
        {
            public readonly double time;
            public readonly Signal signal;
            public readonly int index;
            public Moment(double time, Signal signal, int index) { this.time=time; this.signal=signal; this.index=index; }
        }
        public sealed class Frame
        {
            public double time, spin, steering, speed, extension, folded, launch, land, glove, spring, immersed;
            public V position,pilot;
            public Q turn;
            public int stars;
            public ulong broken;
            public bool ejected,wet,boost,lifting,grounded;
            public Piece[] build;
            public WheelPose[] wheels=Array.Empty<WheelPose>();
            public Loose[] loose=Array.Empty<Loose>();

            public void Update(Trial s,double spin)
            {
                time=s.time; position=s.position; pilot=s.pilot; turn=s.car.turn;
                this.spin=spin; steering=s.turn; speed=s.speed; extension=s.extension; folded=s.folded;
                launch=s.launchTime; land=s.landAt; glove=s.gloveTime; spring=s.springTime; immersed=s.immersed;
                ejected=s.capsule!=null; wet=s.wet; boost=s.Boosting; lifting=s.lifting; grounded=s.Grounded;
                build=s.build;
                stars=0; broken=0;
                for(int i=0;i<s.stars.Length;i++) if(s.stars[i]) stars|=1<<i;
                if(s.world.broken.Count>0) for(int i=0;i<s.track.obstacles.Count;i++)
                    if(s.world.broken.Contains(s.track.obstacles[i])) broken|=1UL<<i;
                if(wheels.Length!=s.wheels.Count) wheels=new WheelPose[s.wheels.Count];
                for(int i=0;i<wheels.Length;i++)
                {
                    var w=s.wheels[i];
                    wheels[i]=new WheelPose {piece=w.part,side=w.side,travel=(float)w.slip,x=(float)w.x,lift=(float)w.lift};
                }
                if(loose.Length!=s.debris.Count) loose=new Loose[s.debris.Count];
                int n=0;
                foreach(var pair in s.debris) loose[n++]=new Loose {piece=pair.Key,position=pair.Value.position,turn=pair.Value.turn};
            }

            static Q Blend(Q a,Q b,double t)
            {
                double d=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w;
                double f=1-t, g=d<0?-t:t;
                double s=1/Sqrt(Max(1e-14,f*f+g*g+2*f*g*d));
                return new Q((a.x*f+b.x*g)*s,(a.y*f+b.y*g)*s,(a.z*f+b.z*g)*s,(a.w*f+b.w*g)*s);
            }

            public void Blend(Frame a, Frame b, double t)
            {
                double f=1-t;
                time=a.time*f+b.time*t;
                position=a.position*f+b.position*t;
                pilot=a.pilot*f+b.pilot*t;
                turn=Blend(a.turn,b.turn,t);
                spin=a.spin*f+b.spin*t;
                steering=a.steering*f+b.steering*t;
                speed=a.speed*f+b.speed*t;
                extension=a.extension*f+b.extension*t;
                folded=a.folded*f+b.folded*t;
                launch=a.launch; land=a.land; spring=a.spring; glove=a.glove; immersed=a.immersed;
                stars=a.stars; broken=a.broken;
                ejected=a.ejected; wet=a.wet; boost=a.boost; grounded=a.grounded; lifting=a.lifting;
                build=a.build;
                wheels=a.wheels;
                if(loose.Length!=a.loose.Length) loose=new Loose[a.loose.Length];
                for(int i=0;i<loose.Length;i++)
                {
                    var p=a.loose[i];
                    if(i<b.loose.Length && p.piece==b.loose[i].piece)
                    {
                        p.position=p.position*f+b.loose[i].position*t;
                        p.turn=Blend(p.turn,b.loose[i].turn,t);
                    }
                    loose[i]=p;
                }
            }
        }

        public readonly List<Moment> moments=new List<Moment>();
        readonly List<Frame> frames=new List<Frame>();
        readonly Frame sample=new Frame();
        readonly Trial source;
        bool dirty;
        double last;
        public double Spin {get; private set;}
        public double End => frames.Count==0?0:frames[frames.Count-1].time;
        public int Count => frames.Count;
        public Trial.Impact Culprit => source.Blocking;
        public double Focus
        {
            get
            {
                if(Culprit!=null) return Culprit.time;
                if(source.status!=Result.Lost) return End;
                double t=End;
                for(int i=frames.Count-1;i>=0;i--)
                {
                    V delta=frames[i].pilot-source.pilot;
                    if(Abs(delta.x)>.487 || Abs(delta.y)>.67) break;
                    t=frames[i].time;
                }
                return t;
            }
        }
        public Replay(Trial trial)
        {
            source=trial;
            source.Effect+=Mark;
            Capture();
        }
        void Mark(Signal signal,int index)
        {
            if(!source.Active || signal==Signal.Shift) return;
            moments.Add(new Moment(source.time,signal,index)); dirty=true;
        }
        public void Capture()
        {
            Spin-=source.speed*(source.time-last)/.591;
            last=source.time;
            if(frames.Count>0 && source.Active && !dirty && source.time-End<.039) return;
            var frame=new Frame();
            frame.Update(source,Spin); frames.Add(frame);
            dirty=false;
        }
        public Frame Read(double t)
        {
            int l=0,r=frames.Count;
            t=Clamp(t,0,End);
            while(l+1<r)
            {
                int i=(l+r)/2;
                if(frames[i].time>t) r=i; else l=i;
            }
            var a=frames[l];
            var b=r==frames.Count?a:frames[r];
            sample.Blend(a,b,b==a?0:(t-a.time)/(b.time-a.time));
            return sample;
        }
    }

    public sealed class Debrief
    {
        public readonly string title,note;
        public readonly Piece part;
        public Debrief(Trial t)
        {
            title=t.fail;
            var hit=t.Blocking;
            part=hit?.part;
            var type=hit?.obstacle.kind;
            if(type=="roof")
            {
                title="Задета перекладина";
                note="Сложи высокую часть до полосы. Если рама всё ещё высока, попробуй боковые колёса.";
            }
            else if(type=="wall")
            {
                title="Путь преградила стена";
                note=t.capsule==null?"За финишной чертой должен оказаться только Кубик.":"Запусти Кубика раньше, чтобы он успел набрать высоту.";
            }
            else if(type=="crate") { title="Упёрлись в ящики"; note="Закрепи перчатку на носу перед другими блоками."; }
            else if(type=="books" && t.wheels.Count>0 && !t.build.Any(p=>p.Axle && p.steer))
            {
                title="Руль зафиксирован";
                part=Array.Find(t.build,p=>p.Axle);
                note="Включи поворот хотя бы на одной оси.";
            }
            else if(type=="books" || type=="buoy")
            {
                title="Задели край прохода"; note="Смени полосу раньше или убери выступающие по бокам детали.";
            }
            else if(t.soakTime>.36 || t.wet)
            {
                title=t.soakTime>.36?"Не хватает плавучести":t.fail;
                note=t.soakTime>.36?"Поставь поплавки по обе стороны кабины и проверь вес.":"Убедись, что гребной винт погружён в воду.";
            }
            else if(t.capsule!=null) note="Попробуй изменить момент запуска кресла и скорость машины.";
            else if(t.fallen>1) note="Опусти центр тяжести и расставь опоры шире.";
            else if(t.Has(Part.Spring)) note="В разборе посмотри, где передняя ось теряет опору. Нажми пружину чуть раньше.";
            else note="Сравни колёсную базу, массу и тягу. В разборе можно замедлить движение.";
        }
    }
}
