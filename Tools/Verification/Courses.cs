using System;
using System.Collections.Generic;
using System.Linq;
using CraftAndRoll;
using static System.Math;

internal static partial class Program
{
    static int runs,failed;
    static Trial Drive(Level level,Piece[] car,Part? adjusted=null,double offset=0,bool verbose=false)
    {
        Check(Assembly.Valid(car,level),level.slug+" allowed build");
        var sim=new Trial(data,Track.For(level,car),car);
        var tape=adjusted==null && offset==0?new Replay(sim):null;
        var fired=new HashSet<Cue>();
        var lab=level.IsLab?new Experiment(level,sim):null;
        int ticks=0;
        while(sim.Active && ticks<9100)
        {
            double x=sim.pilot.x;
            int ix=(int)Floor((x-Track.Begin+4.3)/Track.Step);
            if(sim.Has(Part.Rotor))
            {
                double target=level.name=="Авиапочта" && x>57?2.95:level.IsLab?4.96:5;
                bool hold=sim.pilot.y<target && sim.car.velocity.y<=1 && !(level.name=="Под потолком" && x>41 && x<68);
                if(hold && !sim.lifting) sim.Fire(Part.Rotor);
                if(!hold) sim.lifting=false;
            }
            if(ix>=0 && ix<level.segments.Length)
            {
                int lane=level.segments[ix].lane;
                for(int j=0;j<2 && sim.lane!=lane;j++) sim.Shift(Sign(lane-sim.lane));
            }
            foreach(var cue in sim.cues)
            {
                if(!sim.Has(cue.action) || x<cue.x+(adjusted==null || adjusted==cue.action?offset:0) || !fired.Add(cue)) continue;
                sim.Fire(cue.action);
            }
            sim.Advance();
            lab?.Sample();
            tape?.Capture();
            ticks++;
            if(verbose && ticks%15==0) Console.WriteLine($"{sim.time:F2} {sim.pilot} v {sim.car.velocity} zrot {sim.car.turn.z:F3} touches {sim.driveContacts} water {sim.wet}");
        }
        if (lab!=null)
        {
            int id=Array.FindIndex(examples.lab,ex=>ex.pieces==car);
            Check(lab.Award?.id==level.goals[id%3].id,"Lab stamp "+level.name+" "+id);
        }
        if(tape!=null)
        {
            Check(tape.Read(-10).stars==0 && !tape.Read(0).ejected,"clean start");
            Check(tape.Read(1000).stars==7 && tape.Read(1000).ejected==(sim.capsule!=null) && tape.Read(1000).loose.Length==sim.debris.Count,"terminal replay "+level.name);
            Check(tape.Count<sim.time*26+30,"capture budget "+level.name);
            for(int i=40;i>=0;i--)
            {
                double time=sim.time*i/40;
                var pose=tape.Read(time);
                Check(double.IsFinite(pose.pilot.Length) && Abs(pose.time-time)<1e-6,"scrub");
            }
        }
        runs++;
        if(sim.status!=Result.Won || sim.collected!=3)
        {
            failed++;
            Console.WriteLine($"FAIL {level.slug} {level.name} {sim.status} {string.Concat(sim.stars.Select(v=>v?'*':'_'))} {sim.fail} at {sim.pilot}, {sim.time:F2} {adjusted} {offset:F2}");
        }
        if(verbose) Console.WriteLine($"{level.name} {sim.status} {sim.collected} {sim.time:F2}");
        return sim;
    }

    static void Simulations(string[] args)
    {
        bool quick=args.Contains("--quick");
        foreach(var s in args.Where(a=>data.entries.ContainsKey(a) && !data.entries[a].IsLab))
        {
            var l=data.entries[s];
            int i=Array.IndexOf(data.campaign,l);
            Drive(l,i>=0?examples.campaign[i].pieces:l.start,null,args.Contains("--late")?1.2:0,true);
            return;
        }
        for(int i=0;i<data.campaign.Length;i++)
        {
            var level=data.campaign[i];
            var car=examples.campaign[i].pieces;
            var sim=Drive(level,car);
            if (!quick)
                foreach(var action in sim.actions.Where(a=>sim.cues.Any(c=>c.action==a)))
                    foreach(double offset in new[]{-.9,-.6,-.3,0,.3,.6,.9,1.2}) Drive(level,car,action,offset);
        }
        foreach(var p in data.plans) Drive(p,p.start);
        for(int i=0;i<examples.lab.Length;i++)
            foreach(double offset in quick?new[]{0.0}:new[]{-.47,0,.47})
                Drive(data.lab[i/3],examples.lab[i].pieces,null,offset);
        Console.WriteLine($"Three-star routes {runs-failed} / {runs}");
        Check(failed==0,"course regression");
        RoomCourses();
        var mast=data.plans[10];
        var stall=new Trial(data,Track.For(mast,mast.start),mast.start);
        var stuck=new Replay(stall);
        while(stall.Active) { stall.Advance(); stuck.Capture(); }
        Check(stall.status==Result.Lost && stuck.Culprit?.part?.type==Part.Magnet && new Debrief(stall).title=="Задета перекладина","impact");
        Check(stuck.End-stuck.Focus>3.7,"first contact");
        var relay=data.plans[14];
        var staged=new Trial(data,Track.For(relay,relay.start),relay.start);
        var movie=new Replay(staged);
        Check(staged.Fire(Part.Latch) && staged.nextRelease==2 && !staged.Fire(Part.Latch),"latch cooldown");
        for(int i=0;i<60;i++) {staged.Advance(); movie.Capture();}
        Check(staged.Fire(Part.Latch) && staged.nextRelease==4,"second stage");
        staged.Advance(); movie.Capture();
        Check(movie.Read(0).loose.Length==0 && movie.Read(.3).loose.Length==4 && movie.Read(1).loose.Length==8,"rewind stages");
    }
}
