using System;
using System.Collections.Generic;
using static System.Math;

namespace CraftAndRoll.Tests
{
    // One driver for the portable and Unity Edit Mode tests. Only actuates
    // normal player inputs. It cannot change a mission, a pose or a score.
    [Serializable] public sealed class Example { public Piece[] pieces; }
    [Serializable] public sealed class Solutions { public Example[] campaign,lab; }

    internal sealed class TestPilot
    {
        readonly HashSet<Cue> fired=new HashSet<Cue>();

        public void Input(Trial sim,Level level,Part? adjusted=null,double offset=0)
        {
            double x=sim.pilot.x;
            int ix=(int)Floor((x-Track.Begin+4.3)/Track.Step);
            if(sim.Has(Part.Rotor))
            {
                double target=level.slug=="level-32" && x>57?2.95:level.IsLab?4.96:5;
                bool hold=sim.pilot.y<target && sim.car.velocity.y<=1 && !(level.slug=="level-39" && x>41 && x<68);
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
        }
    }
}
