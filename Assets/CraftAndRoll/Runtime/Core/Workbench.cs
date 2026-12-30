using System;
using System.Collections.Generic;
using System.Linq;

namespace CraftAndRoll
{
    // Edits replace pieces instead of mutating the objects referenced by undo,
    // a saved blueprint, the current replay or the other two sandbox projects.
    public sealed class Workbench
    {
        public readonly Progress save;
        public Level level { get; private set; }
        public Piece[] car { get; private set; }
        public Balance Stats { get; private set; }
        public Articulation Joints { get; private set; }
        public readonly List<Piece> sockets=new List<Piece>();
        public Part? selected { get; private set; }
        public Piece focus { get; private set; }
        public bool mirror,copy;
        public int layer { get; private set; }
        public bool Moving => moves!=null;
        public bool CanUndo => undo.Count!=0;
        public bool CanRedo => redo.Count!=0;
        public int revision { get; private set; }
        public readonly int campaignIndex;
        public bool Campaign => campaignIndex>=0;
        public bool Blueprint => !Campaign && !level.IsSandbox && !level.IsLab;
        public bool First => campaignIndex==0 && save.Unlocked==0;
        readonly List<Piece[]> undo=new List<Piece[]>(),redo=new List<Piece[]>();
        Dictionary<Piece,Piece[]> moves;
        public event Action Edited;

        public Workbench(Progress progress,Level level)
        {
            this.level=level; save=progress;
            campaignIndex=Array.IndexOf(progress.data.campaign,level);
            if(Campaign) progress.d.current=campaignIndex;
            car=save.Load(level);
            Recompute();
            if(First && Assembly.Ready(car)!="") Select(Part.Wheel);
            else if(First && Available(Part.Wheel)>0) Select(Part.Wheel);
        }

        public int Available(Part t) => Assembly.Available(level.stock,car,t);
        public string Ready => First && !car.Any(p=>p.Axle && p.x>=3) ? "Прикрепи переднюю ось" : Assembly.Ready(car);
        public void RefreshStock()
        {
            if(level.IsSandbox) level=save.Sandbox(save.d.slot);
            if(selected.HasValue) Select(selected.Value);
        }
        void Recompute()
        {
            Stats=new Balance(save.data,car);
            Joints=new Articulation(car);
            revision++;
        }
        public void Clear()
        {
            sockets.Clear(); selected=null; focus=null; moves=null; copy=false;
            revision++;
        }
        public void Inspect(Piece p)
        {
            Clear();
            if(p==null || !car.Contains(p)) return;
            focus=p; layer=p.z;
        }
        public void SetLayer(int z)
        {
            layer=Math.Clamp(z,-2,2);
            if(focus!=null && !Moving) Clear();
            revision++;
        }
        void VisibleSocket()
        {
            if(!sockets.Any(p=>p.z==layer) && sockets.Count>0)
                layer=sockets.OrderBy(p=>Math.Abs(p.z-layer)).ThenByDescending(p=>p.z).First().z;
        }
        public bool Select(Part t)
        {
            Clear();
            if(Available(t)<1 || car.Length>=level.Limit) return false;
            selected=t;
            sockets.AddRange(Assembly.Slots(car,t));
            VisibleSocket();
            return sockets.Count>0;
        }
        public bool Move(bool duplicate)
        {
            if (focus==null) return false;
            var options=Assembly.Moves(car,focus,level,duplicate);
            if(options.Count==0) return false;
            sockets.Clear();
            selected=null; moves=options; copy=duplicate;
            sockets.AddRange(options.Keys);
            VisibleSocket();
            revision++;
            return true;
        }
        public Piece Twin => Moving && copy && focus.z!=0?sockets.Find(p=>p.Cell.Equals(focus.Mirror().Cell)):null;
        public bool Pair(Piece p)
        {
            if(p.z==0 || Moving || !selected.HasValue || Available(p.type)<2 || car.Length+2>level.Limit) return false;
            return Assembly.FitsTogether(car.Concat(new[]{p,p.Mirror()}).ToArray());
        }
        public bool Mount(Piece socket)
        {
            if(!sockets.Contains(socket)) return false;
            if(Moving) return Change(moves[socket],socket);
            if(!selected.HasValue || selected.Value!=socket.type) return false;
            var next=car.ToList();
            next.Add(socket);
            if(mirror && socket.z!=0)
            {
                if(!Pair(socket)) return false;
                next.Add(socket.Mirror());
            }
            Part type=socket.type;
            bool configured=type.IsLink() || type==Part.Latch;
            if(!Change(next.ToArray(),configured?socket:null)) return false;
            if (!configured && !First && Available(type)>0 && car.Length<level.Limit) Select(type);
            return true;
        }
        public bool Configure(Action<Piece> mutate)
        {
            if(focus==null || focus.locked && !focus.Axle) return false;
            var part=focus.Copy();
            mutate(part);
            var next=car.Select(p=>p==focus?part:p).ToArray();
            return Change(next,part);
        }
        public bool Remove() => focus!=null && !focus.locked && Change(Assembly.Without(car,focus));
        public bool Change(Piece[] next,Piece select=null)
        {
            if(!Assembly.Valid(next,level)) return false;
            if(undo.Count>=128) undo.RemoveAt(0);
            undo.Add(car);
            redo.Clear();
            Apply(next,select);
            return true;
        }
        void Apply(Piece[] next,Piece select)
        {
            car=next;
            Recompute();
            Clear();
            save.Store(level,car);
            if(select!=null) Inspect(select);
            else if(First && Available(Part.Wheel)>0) Select(Part.Wheel);
            Edited?.Invoke();
        }
        public void Reset(bool empty=false)
        {
            Change(empty?level.start.Where(p=>p.locked).ToArray():(Piece[])level.start.Clone());
            SetLayer(0);
        }
        public bool Undo(bool forward=false)
        {
            var from=forward?redo:undo;
            if(from.Count==0) return false;
            var next=from[from.Count-1];
            if(!Assembly.Valid(next,level)) return false;
            from.RemoveAt(from.Count-1);
            (forward?undo:redo).Add(car);
            Apply(next,null);
            return true;
        }
        public bool Import(Piece[] source,int cost)
        {
            if(!level.IsSandbox) return false;
            var model=save.PurchaseCopy(source,cost);
            if(model==null) return false;
            RefreshStock();
            return Change(model);
        }
    }
}
