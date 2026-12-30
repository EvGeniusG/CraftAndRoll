using System;
using System.Collections.Generic;
using static System.Math;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        sealed class Contact
        {
            public int id;
            public float began,time;
            public Point start,at;
            public Hit hit;
            public bool moved,handled,scrolling,world;
        }
        readonly List<Contact> fingers=new List<Contact>(4);
        Point stick,keyboard;
        bool keyboardLift,keyboardDown;
        float scrollVelocity;
        Part? drag;
        Point tip;
        int hover=-1;

        Contact Finger(int id)
        {
            foreach(var p in fingers) if(p.id==id) return p;
            return null;
        }

        public void CancelTouches()
        {
            fingers.Clear();
            if(drag.HasValue) drag=null;
            ui.pressed=Cmd.None; hover=-1; scrollVelocity=0;
            stick=keyboard=default;
            keyboardLift=keyboardDown=false;
            if(trial!=null)
            {
                trial.lifting=false;
                if(Free) { trial.helm.Input(0,0); trial.helm.descending=false; }
            }
        }

        public void KeyAxes(float power,float steering,bool lift,bool lower)
        {
            keyboard=new Point(steering,power);
            keyboardLift=lift; keyboardDown=lower;
        }

        public void Down(int id,Point pt)
        {
            if(Finger(id)!=null || fingers.Count>=6 || pt.x<0 || pt.x>390 || pt.y<0 || pt.y>ui.height) return;
            Hit h=ui.HitTest(pt);
            var p=new Contact {id=id,start=pt,at=pt,hit=h,began=now,time=now};
            fingers.Add(p);
            if(Suspended)
            {
                scrollVelocity=0;
                if(h.cmd==Cmd.None && !ui.dialog.Contains(pt)) p.hit=new Hit(default,Cmd.Back,0,false);
            }
            else
            {
                p.world=(h.cmd==Cmd.None || h.cmd==Cmd.Mount) && (mode==Mode.Build || mode==Mode.Fitting || mode==Mode.Lesson);
                if(p.world && OtherWorld(p)!=null)
                {
                    p.moved=OtherWorld(p).moved=true;
                    ui.pressed=Cmd.None;
                    return;
                }
            }
            ui.pressed=p.hit.cmd; ui.pressIndex=h.n;
            switch(h.cmd)
            {
                case Cmd.Stick: case Cmd.Seek: case Cmd.Scan:
                    Adjust(p); p.handled=true; break;
                case Cmd.Power: case Cmd.Descend: case Cmd.Steer:
                    Act(h.cmd,h.n); p.handled=true; break;
            }
        }

        Contact OtherWorld(Contact p)
        {
            foreach(var other in fingers) if(other!=p && other.world) return other;
            return null;
        }
        void Adjust(Contact p)
        {
            var b=p.hit.box;
            float fraction=Clamp((p.at.x-b.x)/b.w,0,1);
            if(p.hit.cmd==Cmd.Seek) Scrub(fraction*tape.End);
            if(p.hit.cmd==Cmd.Scan) cursor=fraction*(float)trial.track.finish;
            if(p.hit.cmd==Cmd.Stick)
            {
                var off=p.at-b.Center;
                float r=Max(1,off.Length/41);
                stick=new Point(off.x/(41*r),-off.y/(41*r));
                if(off.Length<4) stick=default;
            }
        }

        public void Move(int id,Point pt)
        {
            var p=Finger(id); if(p==null) return;
            var old=p.at; var step=pt-old; var travel=pt-p.start;
            float delta=Max(.008f,now-p.time);
            p.time=now; p.at=pt;
            Cmd cmd=p.hit.cmd;
            if(cmd==Cmd.Stick || cmd==Cmd.Seek || cmd==Cmd.Scan) { Adjust(p); return; }
            if(p.handled) return;
            if(travel.Length<7 && !p.moved) return;
            if(step.Length<.001f) return;
            ui.pressed=Cmd.None;
            bool first=!p.moved; p.moved=true;
            if(Suspended)
            {
                if(ui.window.Contains(p.start) && ui.range>0)
                {
                    ui.scroll=Clamp(ui.scroll-step.y,0,ui.range);
                    scrollVelocity=Clamp(-step.y/delta,-2400,2400);
                    p.scrolling=true;
                }
                return;
            }
            if(mode==Mode.Outfit) { spin+=step.x*.0149f; return; }
            if(mode==Mode.Preview && cmd==Cmd.None)
            {
                if(overview) orbit+=step.x*.016f;
                else cursor=Clamp(cursor-step.x*.105f,0,(float)trial.track.finish);
                return;
            }
            if(mode==Mode.Drive && cmd==Cmd.None && !Free && Abs(travel.x)>39 && Abs(travel.y)<Abs(travel.x)*1.3f)
            {
                Act(Cmd.Steer,Sign(travel.x)); p.handled=true; return;
            }
            if(cmd==Cmd.Tray && mode==Mode.Build)
            {
                var kind=(Part)p.hit.n;
                if(first && Abs(travel.x)>Abs(travel.y)*2 && LastPage>0)
                {
                    if(Abs(travel.x)<24) { p.moved=false; return; }
                    Act(Cmd.Page,TrayPage-Sign(travel.x)); p.handled=true; return;
                }
                if(first)
                {
                    if(work.Available(kind)<=0) return;
                    Select(kind,false);
                    drag=work.selected;
                }
                tip=pt; hover=SocketAt(pt,true);
                return;
            }
            if(!p.world) return;
            var other=OtherWorld(p);
            if(other!=null)
            {
                float a=(old-other.at).Length,b=(pt-other.at).Length;
                if(a>16 && b>16) zoom=Clamp(zoom*b/a,1,2.75f);
                pan+=step*.5f;
                return;
            }
            angle-=step.x*.012f; tilt=Clamp(tilt+step.y*.005f,-.44f,.98f);
        }

        int SocketAt(Point pt,bool generous)
        {
            float best=Clamp(stage.Unit*(generous?.94f:.48f),generous?33:20,generous?68:34);
            int index=-1;
            for(int i=0;i<work.sockets.Count;i++)
            {
                Piece p=work.sockets[i];
                if(!ValidSocket(p)) continue;
                Point q=SocketPoint(p);
                float dist=(pt-q).Length;
                if(dist>=best) continue;
                best=dist; index=i;
            }
            return index;
        }

        public void Up(int id,Point pt,bool cancelled=false)
        {
            var p=Finger(id); if(p==null) return;
            if(!cancelled && (pt-p.at).Length>1) Move(id,pt);
            if(!fingers.Remove(p)) return;
            ui.pressed=Cmd.None;
            var hit=p.hit;
            if(hit.cmd==Cmd.Stick) stick=default;
            if(hit.cmd==Cmd.Power || hit.cmd==Cmd.Descend || hit.cmd==Cmd.Stick) Continuous();
            if(hit.cmd==Cmd.Tray && drag.HasValue)
            {
                int socket=SocketAt(pt,true);
                drag=null; hover=-1;
                if(!cancelled && socket>=0) Place(work.sockets[socket]);
                return;
            }
            if(cancelled || p.handled || p.moved) return;
            if(hit.cmd!=Cmd.None)
            {
                if(hit.cmd==Cmd.Back && hit.box.w==0) { if(!ui.dialog.Contains(pt)) Back(); return; }
                if(hit.box.Contains(pt,6))
                {
                    if(hit.cmd==Cmd.Mount)
                    {
                        int nearest=SocketAt(pt,false);
                        if(nearest>=0) Place(work.sockets[nearest]);
                    }
                    else Act(hit.cmd,hit.n);
                }
                return;
            }
            if(Suspended) return;
            if(mode==Mode.Outfit) { spin=0; stage.Greet(now); return; }
            if(mode!=Mode.Build || pt.y>toolsTop) return;
            int index=SocketAt(pt,false);
            if(index>=0) { Place(work.sockets[index]); return; }
            Piece picked=stage.Pick(pt,out bool helmet);
            if(helmet)
            {
                stage.Greet(now);
                Act(Cmd.Pilot); return;
            }
            if(picked!=null && picked==lastTap && picked==work.focus) Act(Cmd.Edit);
            else if(picked!=null) Reveal(picked);
            else Act(Cmd.Clear);
            lastTap=picked;
        }

        public void Wheel(float detents,Point at)
        {
            if(Suspended) ui.scroll=Clamp(ui.scroll-detents*46,0,ui.range);
            else if(mode==Mode.Build || mode==Mode.Lesson || mode==Mode.Fitting)
            {
                float next=Clamp(zoom+detents*.164f,1,2.75f);
                pan+=(at-new Point(195,ui.height*.479f))*(1-next/zoom);
                zoom=next;
            }
            else if(mode==Mode.Preview) cursor=Clamp(cursor+detents*2.7f,0,(float)trial.track.finish);
        }

        void Continuous()
        {
            if(!Racing) return;
            bool up=keyboardLift,down=keyboardDown;
            foreach(var p in fingers)
            {
                if(p.hit.cmd==Cmd.Power && p.hit.n==(int)Part.Rotor) up=true;
                if(p.hit.cmd==Cmd.Descend) down=true;
            }
            if(trial.Has(Part.Rotor))
            {
                if(up && !trial.lifting) trial.Fire(Part.Rotor);
                if(!up) trial.lifting=false;
            }
            if(Free)
            {
                trial.helm.Input(stick.y+keyboard.y,stick.x+keyboard.x);
                trial.helm.descending=down;
            }
        }
        void UpdateInput(float dt)
        {
            Continuous();
            if(fingers.Count==0 && Suspended && Abs(scrollVelocity)>.8f)
            {
                ui.scroll=Clamp(ui.scroll+scrollVelocity*dt,0,ui.range);
                scrollVelocity*=MathF.Exp(-8.1f*dt);
            }
            if(drag.HasValue) hover=SocketAt(tip,true);
            if(Suspended || mode!=Mode.Build || fingers.Count!=1) return;
            var p=fingers[0];
            if(p.handled || p.moved || now-p.began<.49f) return;
            if(p.hit.cmd==Cmd.Tray) { Act(Cmd.Details,p.hit.n); Buzz(); }
            else if(p.hit.cmd==Cmd.None && p.world)
            {
                var part=stage.Pick(p.at,out bool helmet);
                if(part==null || helmet) return;
                Installed(part); Buzz();
            }
        }
    }
}
