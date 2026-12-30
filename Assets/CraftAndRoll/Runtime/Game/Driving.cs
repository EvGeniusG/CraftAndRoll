using System;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        public Trial trial {get; private set;}
        public Replay tape {get; private set;}
        public Replay.Frame picture {get; private set;}
        readonly Replay.Frame live=new Replay.Frame();
        Experiment lab;
        Debrief judge;
        public float cursor,orbit;
        public bool side,overview;
        public V? target {get; private set;}
        public int aim {get; private set;}
        float intro,finish,clock;
        double accumulator,spinWheel,lastRelease,seek;
        bool playing,reported,improved;
        int speedIndex,earned;
        static readonly float[] speeds={.25f,.5f,1,2};
        float lastPrize=-10;
        int lastStar;
        public bool Free => trial?.helm!=null;
        public bool Racing => trial!=null && mode==Mode.Drive && trial.Active && !Suspended;
        public bool Engine => Racing && intro<=0 && trial.capsule==null && (!Free || Abs(trial.speed)>.178);
        public float Intro => mode==Mode.Replay?0:intro*intro*(3-2*intro);
        public float Delivery => mode==Mode.Replay || trial.status!=Result.Won?0:Min(1,finish/(trial.capsule!=null?1.18f:1));
        public float Clock => mode==Mode.Replay?(float)seek:clock;
        public float CameraStep {get; private set;}
        public void StartRide(bool room=false,bool scout=false)
        {
            if(!scout && work.Ready!="")
            {
                if(sheet!=Sheet.None) Hide();
                if(mode==Mode.Preview) ToBench();
                if(Tutorial) Select(Part.Wheel,false);
                Tell(work.Ready); return;
            }
            ToBench();
            mode=scout?Mode.Preview:Mode.Drive;
            work.Clear();
            if(scout && Tutorial) work.Select(Part.Wheel);
            var track=room?data.FreeRoom(work.car):Track.For(Level,work.car);
            trial=new Trial(data,track,work.car);
            picture=live; live.Update(trial,0);
            trial.Effect+=Effect;
            if(!scout)
            {
                // A free drive is unbounded, so only short fixed courses own tapes.
                if(!room) tape=new Replay(trial);
                if(Level.IsLab && !room) lab=new Experiment(Level,trial);
                if(!room && work.Stats.steering==0 && !trial.Has(Part.Rotor) && !trial.Has(Part.Prop) && !trial.Has(Part.Screw)
                    && Level.segments.Any(s=>s.lane!=0 || s.type=="left" || s.type=="right" || s.type=="slalom"))
                    Tell("Все оси жёсткие. Чтобы поворачивать, включи руль на оси.");
                Sound("wind");
            }
            reported=improved=false; earned=0; lastPrize=-10;
            intro=scout || D.low?0:1; finish=clock=0; orbit=cursor=0;
            side=false; overview=scout; accumulator=spinWheel=0; lastRelease=-100;
            CameraStep=1; aim=-1;
            ChooseTarget();
        }

        // Reset the pose and mechanisms after a missed landing. A return to
        // the start still belongs to this free drive, with its elapsed time.
        void Respawn()
        {
            if(!Free || trial.status==Result.Won) return;
            var previous=trial;
            StartRide(room:true);
            if(!Free) return;
            previous.stars.CopyTo(trial.stars,0);
            trial.collected=previous.collected; trial.time=previous.time;
            trial.progress=(double)trial.collected/trial.stars.Length;
            live.Update(trial,0);
            aim=-1; ChooseTarget(); intro=0;
            Tell("На старте. Звёзды сохранены");
        }

        void ChooseTarget()
        {
            target=null;
            if(!Free) return;
            if(aim>=0 && trial.stars[aim]) aim=-1;
            if(aim==-1)
            {
                double d=double.MaxValue;
                aim=-2;
                for(int i=0;i<trial.stars.Length;i++)
                {
                    if(trial.stars[i]) continue;
                    var delta=trial.pilot-trial.track.stars[i];
                    if(!trial.helm.info.air) delta.y=0;
                    if(delta.Square<d) { d=delta.Square; aim=i; }
                }
            }
            target=aim<0?trial.track.room.goal:trial.track.stars[aim];
        }

        void Effect(Signal kind,int index)
        {
            switch(kind)
            {
                case Signal.Star: Sound("star",trial.collected); Buzz(); lastStar=index; lastPrize=now; break;
                case Signal.Land: case Signal.Smash: Sound("bump"); Buzz(19); break;
                case Signal.Detach:
                    Sound("undo"); Buzz(18);
                    foreach(var c in trial.cues)
                        if(c.action==Part.Latch && c.x>=trial.pilot.x-1.17 && c.x<=trial.pilot.x+5.73)
                        { lastRelease=c.x; break; }
                    break;
                case Signal.Extend: Sound("place"); Buzz(); break;
                case Signal.Shift: Sound("tap"); break;
                case Signal.Launch: Sound("jump"); Buzz(25); break;
                case Signal.Toss: Sound("toss"); Buzz(29); break;
                case Signal.Boost: Sound("boost"); Buzz(28); break;
                case Signal.Success: Sound("win"); Buzz(35); break;
                case Signal.Fail: Sound("crash"); Buzz(46); break;
            }
        }

        Cue Near()
        {
            if(!trial.Active || trial.capsule!=null) return null;
            foreach(var c in trial.cues)
                if((c.action!=Part.Latch || c.x>lastRelease) && trial.pilot.x>=c.x-5.73 &&
                    trial.pilot.x<=c.x+1.17 && trial.Cooldown(c.action)==0 && trial.Has(c.action)) return c;
            return null;
        }
        void Step()
        {
            trial.Advance();
            lab?.Sample();
            tape?.Capture();
            spinWheel-=trial.speed*Trial.Dt/.591;
        }

        void Advance(float dt)
        {
            if(Suspended) return;
            if(mode==Mode.Replay)
            {
                if(playing)
                {
                    seek=Min(seek+dt*speeds[speedIndex],tape.End);
                    if(seek>=tape.End) playing=false;
                }
                SampleReplay(); return;
            }
            clock+=dt;
            if(mode==Mode.Preview) return;
            if(intro>0)
            {
                if(Free && (Abs(stick.x)+Abs(stick.y)>.04f || trial.lifting)) intro=Min(.2f,intro);
                intro=Max(0,intro-dt/1.26f);
            }
            else if(trial.Active)
            {
                var cue=Near();
                double speed=Free?1:cue!=null && cue.x-trial.pilot.x<3.18?.421:.854;
                accumulator+=dt*speed;
                while(accumulator+1e-10>=Trial.Dt && trial.Active) { Step(); accumulator-=Trial.Dt; }
                live.Update(trial,spinWheel);
                ChooseTarget();
                if(!trial.Active) Report();
            }
            else
            {
                finish+=dt;
                if(finish>(trial.status==Result.Lost?.72:trial.capsule!=null?2.16:1.43))
                {
                    if(!reported) Report();
                    Open(Sheet.Result);
                    if(adDue) Intermission();
                }
            }
        }

        void Report()
        {
            // Commit once on finish, even if the player leaves during the animation.
            if(reported) return;
            reported=true;
            if(trial.status==Result.Lost) { judge=new Debrief(trial); return; }
            if(Free) improved=save.Award(trial.track.room.Id,trial.collected,trial.time);
            else if(work.Campaign)
            {
                earned=save.Complete(work.campaignIndex,trial.collected);
                if(D.adCounter>=4)
                {
                    D.adCounter%=4;
                    adDue=!D.noAds;
                }
            }
            else if(work.Blueprint) improved=save.Award(Level.slug,trial.collected,trial.time);
            else if(lab?.Award!=null) improved=save.Award(lab.Award.id,trial.collected,trial.time,trial.original);
            Persist();
        }

        void SampleReplay()
        {
            if(Abs(picture.time-seek)>.15 || seek<picture.time) CameraStep=1;
            picture=tape.Read(seek);
        }
        void EndReplay()
        {
            mode=Mode.Drive; picture=live; playing=false;
            CameraStep=1; Open(Sheet.Result);
        }
        public float CameraInterval(float dt)
        {
            float step=Max(dt,CameraStep); CameraStep=0;
            return step;
        }
        void Scrub(double t)
        {
            seek=Clamp(t,0,tape.End); playing=false; SampleReplay();
        }
        void Skip(int direction)
        {
            if(direction<0)
            {
                for(int i=tape.moments.Count-1;i>=0;i--)
                    if(tape.moments[i].time<seek-.025) { Scrub(tape.moments[i].time); return; }
                Scrub(0);
            }
            else
            {
                foreach(var e in tape.moments) if(e.time>seek+.025) { Scrub(e.time); return; }
                Scrub(tape.End);
            }
        }

        bool Drive(Cmd cmd,int n)
        {
            switch(cmd)
            {
                case Cmd.Preview: StartRide(scout:true); break;
                case Cmd.Start: StartRide(); break;
                case Cmd.ToBench: ToBench(); break;
                case Cmd.Room: StartRide(room:true); break;
                case Cmd.Respawn: Respawn(); break;
                case Cmd.Map: overview=!overview; CameraStep=1; break;
                case Cmd.Scan: break;
                case Cmd.JumpPreview:
                    cursor=(float)(n<0?trial.track.finish:n>=trial.track.stars.Count?0:trial.track.stars[n].x);
                    overview=false; CameraStep=1; break;
                case Cmd.View: side=!side; if(mode==Mode.Replay || D.low) CameraStep=1; break;
                case Cmd.Pause: Pause(); break;
                case Cmd.Resume: Hide(); break;
                case Cmd.Steer: if(Racing) trial.Shift(n); break;
                case Cmd.Stick: break;
                case Cmd.Power:
                    if(!Racing) break;
                    var kind=(Part)n;
                    if(intro>0 && kind!=Part.Rotor) { intro=0; Step(); }
                    if(!trial.Fire(kind) && kind.IsLink() && trial.Cooldown(kind)==0)
                        Tell(kind==Part.Hinge?"Освободи место для поворота шарнира.":"Прикрепи деталь к жёлтому концу поршня.");
                    break;
                case Cmd.Descend: if(Free) trial.helm.descending=true; break;
                case Cmd.RoomMap: Open(Sheet.Map); break;
                case Cmd.Target: aim=n; ChooseTarget(); Hide(); break;
                case Cmd.Retry: StartRide(Free); break;
                case Cmd.Next:
                    if(Free) ToBench();
                    else if(work.Campaign)
                    {
                        if(levelNumber<data.campaign.Length) Load(data.campaign[levelNumber]);
                        else { ToBench(); chapter=7; Open(Sheet.Levels); }
                    }
                    else if(Level.IsLab) { ToBench(); Open(Sheet.Lab); }
                    else if(work.Blueprint) { ToBench(); Open(Sheet.Plans); }
                    else { ToBench(); Open(Sheet.Track); }
                    break;
                case Cmd.Result: EndReplay(); break;
                case Cmd.Debrief: Open(Sheet.Debrief); break;
                case Cmd.Locate:
                    var p=judge?.part;
                    ToBench(); if(p!=null) Reveal(p); break;
                case Cmd.Replay:
                    if(tape==null) break;
                    Hide(); mode=Mode.Replay;
                    speedIndex=1; side=trial.status==Result.Lost;
                    Scrub(side?tape.Focus:0); CameraStep=1; playing=!side;
                    break;
                case Cmd.Seek: break;
                case Cmd.Play:
                    if(seek>=tape.End-.001) seek=0;
                    playing=!playing; break;
                case Cmd.Event: Skip(n); break;
                case Cmd.Speed: speedIndex=(speedIndex+1)%speeds.Length; break;
                default: return false;
            }
            return true;
        }
    }
}
