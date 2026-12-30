using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    // Connectivity is directed. Only load-bearing heads accept another block.
    // The two seat cells are implicit and the pilot keeps the row above them free.
    public static class Assembly
    {
        public static readonly Cell[] Seat={new Cell(2), new Cell(3)};
        static readonly int[] Order={3,0,2,1,4,5};
        public static HashSet<Piece> Reachable(IList<Piece> car)
        {
            var found=new HashSet<Piece>();
            var queue=new List<Cell>(Seat);
            for (int i=0;i<queue.Count;i++)
            {
                var cell=queue[i];
                for(int j=0;j<car.Count;j++)
                {
                    var q=car[j];
                    if (!cell.NextTo(q.Cell) || q.Axle && q.y!=cell.y-1 || !found.Add(q)) continue;
                    if (q.type.Holds()) queue.Add(q.Cell);
                }
            }
            return found;
        }

        public static Piece[] Without(IList<Piece> car, Piece root)
        {
            var kept=Reachable(car.Where(p=>p!=root || p.locked).ToArray());
            return car.Where(kept.Contains).ToArray();
        }

        public static Piece[] Branch(IList<Piece> car, Piece root)
        {
            if (root==null || root.locked || !car.Contains(root)) return Array.Empty<Piece>();
            var kept=Reachable(car.Where(p=>p!=root).ToArray());
            var branch=car.Where(p=>!kept.Contains(p)).ToArray();
            return branch.Any(p=>p.locked)?Array.Empty<Piece>():branch;
        }

        public static int Available(int[] stock, IList<Piece> car, Part t)
        {
            int n=stock[(int)t];
            for(int i=0;i<car.Count;i++) if (car[i].type==t && !car[i].locked) n--;
            return n;
        }

        static bool Clearance(IList<Piece> car, Piece p)
        {
            Part t=p.type;
            if ((int)t<0 || (int)t>=Parts.All.Length || !p.Cell.Inside || p.Cell.Cabin) return false;
            if (p.dir<0 || p.dir>=t.Directions() || p.stage<0 || p.stage>(t==Part.Latch?3:0)) return false;
            if (t==Part.Balloon && p.y<0 || t==Part.Glove && p.x<3) return false;
            bool support=new Cell(p.x,p.y+1,p.z).Seat;
            for(int i=0;i<car.Count;i++)
            {
                var q=car[i];
                if (q==p) continue;
                int dx=Abs(p.x-q.x), dz=Abs(p.z-q.z), dy=p.y-q.y;
                if (dx==0 && dz==0 && dy==0) return false;
                if (p.Axle && q.Axle)
                {
                    double min=t==Part.Tread && q.type==Part.Tread?3:t==Part.Tread || q.type==Part.Tread?2.15:2;
                    if (dz<2 && dx<min && Abs(p.Position.y-q.Position.y)<1.17) return false;
                }
                else if (p.Axle || q.Axle)
                {
                    if ((t==Part.Tread || q.type==Part.Tread) && dy==0 && dz==0 && dx==1) return false;
                    if (dx==0 && dz==1 && (t==Part.Hub && dy==-1 || q.type==Part.Hub && dy==1)) return false;
                    if (dx==0 && dz==0 && dy==-1 && q.type.Holds()) support=true;
                }
                else if (dz==0)
                {
                    if (dy==0 && (t==Part.Glove && q.x>p.x || q.type==Part.Glove && p.x>q.x)) return false;
                    if (dx==0 && (t==Part.Balloon && dy<0 || q.type==Part.Balloon && dy>0)) return false;
                }
            }
            return !p.Axle || support;
        }

        public static bool FitsTogether(IList<Piece> car)
        {
            if (car==null || car.Count>70) return false;
            var cells=new HashSet<Cell>();
            foreach (var p in car) if (p==null || !p.Cell.Inside || !cells.Add(p.Cell)) return false;
            foreach (var p in car) if (!Clearance(car,p)) return false;
            return Reachable(car).Count==car.Count;
        }

        static bool Matches(Piece a, Piece b) => a.type==b.type && a.Cell.Equals(b.Cell) && a.locked==b.locked;
        public static bool Valid(IList<Piece> car, Level level)
        {
            if (!FitsTogether(car) || car.Count>level.Limit) return false;
            foreach (var p in level.start)
                if (p.locked && !car.Any(q=>Matches(p,q))) return false;
            foreach (var q in car)
                if (q.locked && !level.start.Any(p=>Matches(p,q))) return false;
            foreach (var t in Parts.All) if (Available(level.stock,car,t)<0) return false;
            return true;
        }

        // All callers pass an already connected frame. Enumerating its sockets
        // once is cheaper than traversing the entire graph per finger move.
        public static List<Piece> Slots(IList<Piece> car, Part type)
        {
            var result=new List<Piece>();
            if (car.Count>=70) return result;
            var visited=new HashSet<Cell>();
            for(int i=-2;i<car.Count;i++)
            {
                if (i>=0 && !car[i].type.Holds()) continue;
                var cell=i<0 ? Seat[i+2] : car[i].Cell;
                foreach(int dir in Order)
                {
                    if (type.IsAxle() && dir!=3) break;
                    var dest=cell+Cell.Bearings[dir];
                    if (!visited.Add(dest) || !dest.Inside || dest.Cabin) continue;
                    var p=new Piece(type,dest);
                    if (type.IsLink()) p.dir=dir;
                    if (Clearance(car,p)) result.Add(p);
                }
            }
            return result;
        }

        public static string Ready(IList<Piece> car)
        {
            if (car.Count==0) return "Присоедини детали к креслу";
            if (car.Any(p=>p.Axle && p.drive || p.type==Part.Prop || p.type==Part.Rocket || p.type==Part.Rotor ||
                p.type==Part.Eject || p.type==Part.Spring || p.type==Part.Screw)) return "";
            return car.Any(p=>p.Axle)?"Нажми на ось и включи привод":"Добавь движитель или катапульту";
        }

        public static int NextStage(IList<Piece> car)
        {
            int n=4;
            foreach(var p in car) if (p.type==Part.Latch) n=Min(n,p.Stage);
            return n;
        }
        public static Piece[] Release(IList<Piece> car,int through=3)
        {
            var keep=Reachable(car.Where(p=>p.type!=Part.Latch || p.Stage>through).ToArray());
            return car.Where(keep.Contains).ToArray();
        }

        public static Dictionary<Piece,Piece[]> Moves(Piece[] car, Piece source, Level level, bool copy)
        {
            var result=new Dictionary<Piece,Piece[]>();
            var branch=Branch(car,source);
            if (branch.Length==0 || copy && car.Length+branch.Length>level.Limit) return result;
            var keep=copy?car:car.Except(branch).ToArray();
            if(copy)
                foreach(var kind in branch.GroupBy(p=>p.type))
                    if (kind.Count()>Available(level.stock,car,kind.Key)) return result;
            int idx=Array.IndexOf(branch,source);
            bool Permit(Piece[] group)
            {
                Piece[] combined=keep.Concat(group).ToArray();
                if (group.Length>1 && (!group.All(p=>Clearance(combined,p)) || Reachable(combined).Count!=combined.Length)) return false;
                if (!copy)
                {
                    combined=(Piece[])car.Clone();
                    for(int i=0;i<group.Length;i++) combined[Array.IndexOf(car,branch[i])]=group[i];
                }
                result.Add(group[idx],combined);
                return true;
            }
            foreach(var dest in Slots(keep,source.type))
            {
                if(dest.Cell.Equals(source.Cell)) continue;
                if(copy && source.z!=0 && dest.Cell.Equals(source.Mirror().Cell) && Permit(branch.Select(p=>p.Mirror()).ToArray())) continue;
                var delta=dest.Cell-source.Cell;
                Permit(branch.Select(p=>p.Shift(delta)).ToArray());
            }
            return result;
        }

        public enum Batch { Single, Pair, All }
        public static Piece[] Refit(Piece[] car, Level level, Piece source, Part kind, Batch batch)
        {
            if(source.locked || source.type==kind || source.Axle!=kind.IsAxle() || !car.Contains(source)) return null;
            var group=car.Where(p=>!p.locked && p.type==source.type &&
                (p==source || batch==Batch.All || batch==Batch.Pair && p.Cell.Equals(source.Mirror().Cell))).ToList();
            if (batch!=Batch.Single && group.Count<2 || group.Count>Available(level.stock,car,kind)) return null;
            var next=(Piece[])car.Clone();
            var orient=new List<Piece>();
            foreach(var p in group)
            {
                var q=new Piece(kind,p.Cell);
                if (p.Axle) { q.drive=p.drive; q.steer=p.steer; }
                if (kind.Aimable() && p.type.Aimable() && p.Bearing<kind.Directions())
                    q.dir=(p.Bearing+(kind==Part.Spring?3:0))%kind.Directions();
                else if(kind.IsLink()) orient.Add(q);
                next[Array.IndexOf(car,p)]=q;
            }
            if (!FitsTogether(next)) return null;
            foreach(var q in orient)
            {
                foreach(int d in new[]{1,0,2,4,5,3})
                {
                    q.dir=d;
                    if (!new Articulation(next).links.Find(link=>link.head==q).blocked) break;
                    q.dir=0;
                }
            }
            return next;
        }
    }
}
