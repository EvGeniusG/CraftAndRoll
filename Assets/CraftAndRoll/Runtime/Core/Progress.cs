using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    [Serializable]
    public sealed class Draft
    {
        public string id;
        public Piece[] pieces;
    }

    [Serializable]
    public sealed class Medal
    {
        public string id;
        public int stars;
        public double time;
        public Piece[] pieces;
    }

    [Serializable]
    public sealed class Extra
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class Profile
    {
        public int version=1,uniform,crystals=12,current,slot,adCounter;
        public bool sound=true,music=true,haptics=true,low,noAds;
        public long rewardAt;
        public List<int> records=new List<int>();
        public List<string> grants=new List<string>();
        public List<Extra> extra=new List<Extra>();
        public List<Draft> drafts=new List<Draft>();
        public List<Medal> medals=new List<Medal>();
        public Project[] projects;
    }

    public sealed class Progress
    {
        public const int Slots=3;
        public readonly Profile d;
        public readonly Catalog data;
        public int Unlocked => d.records.Count;
        public int Stars => d.records.Sum();
        public bool CanWear(int i) => i>=0 && i<data.uniforms.Length && data.uniforms[i].stars<=Stars;
        public Project Current => d.projects[d.slot];
        public int Extra(string id) => d.extra.Find(e=>e.id==id)?.count??0;
        public int Quota(Item item) => item.unlock>Unlocked?0:item.initial+Extra(item.id);
        public Medal Record(string id) => d.medals.Find(m=>m.id==id);

        public Progress(Catalog data,Profile saved=null)
        {
            this.data=data;
            d=saved!=null && saved.version==1 && saved.records!=null && saved.records.Count<=data.campaign.Length &&
              saved.records.All(v=>v>=0 && v<=3) ? saved:new Profile();
            if(d.crystals<0) d.crystals=12;
            d.current=Clamp(d.current,0,Min(Unlocked,data.campaign.Length-1));
            if(!CanWear(d.uniform)) d.uniform=0;
            d.slot=Clamp(d.slot,0,Slots-1);
            d.extra??=new List<Extra>(); d.drafts??=new List<Draft>();
            d.medals??=new List<Medal>(); d.grants??=new List<string>();
            var seen=new HashSet<string>();
            d.extra.RemoveAll(e=>e==null || string.IsNullOrEmpty(e.id) || !data.items.TryGetValue(e.id,out var item) ||
                item.unlock>Unlocked || e.count<1 || e.count>item.limit-item.initial || !seen.Add(e.id));
            d.drafts.RemoveAll(q=>q==null || string.IsNullOrEmpty(q.id) || !data.entries.TryGetValue(q.id,out var l) ||
                !Assembly.Valid(q.pieces,l));
            d.medals.RemoveAll(m=>!ValidRecord(m));
            if(d.projects==null || d.projects.Length!=Slots) d.projects=new Project[Slots];
            for(int i=0;i<Slots;i++)
            {
                var p=d.projects[i];
                if(p==null || p.route<0 || p.route>=data.routes.Length || !ValidRoute(p.segments))
                    d.projects[i]=data.defaults[i].Reset();
                else if(!Assembly.Valid(p.car,Sandbox(i))) p.car=Array.Empty<Piece>();
            }
        }

        bool ValidRecord(Medal m)
        {
            if(m==null || string.IsNullOrEmpty(m.id) || !(m.time>0) || double.IsInfinity(m.time) || m.stars<0 || m.stars>8) return false;
            if(m.id=="flightRace" || m.id=="roomRace") return true;
            if(m.stars>3) return false;
            if(m.id=="boatRace" || data.plans.Any(p=>p.slug==m.id)) return true;
            var lab=data.lab.FirstOrDefault(l=>l.goals.Any(g=>g.id==m.id));
            return lab!=null && m.pieces?.Length>0 && Assembly.Valid(m.pieces,lab);
        }

        public bool ValidRoute(Segment[] segments)
        {
            if(segments==null || segments.Length<3 || segments.Length>7) return false;
            foreach(var s in segments)
                if (s.lane< -1 || s.lane>1 || string.IsNullOrEmpty(s.type) || !data.tiles.Any(t=>t.id==s.type) ||
                    segments.Count(k=>k.type==s.type)>Quota(data.items[s.type])) return false;
            return true;
        }

        public Level Sandbox(int slot)
        {
            var p=d.projects[slot];
            return new Level {slug="sand-"+slot,name="Трасса "+(slot+1),label="Песочница",route=p.route,
                segments=p.segments,start=Array.Empty<Piece>(),order=Parts.All.Where(t=>Quota(data[t])>0).ToArray(),
                stock=data.parts.Select(Quota).ToArray(),tip="Добавь бруски по бокам кабины",
                hint="Меняй машину и маршрут. Детали не расходуются. Дополнительные копии остаются во всех трёх проектах."};
        }
        public Piece[] Load(Level level)
        {
            if(level.IsSandbox) return (Piece[])Current.car.Clone();
            return (Piece[])(d.drafts.Find(q=>q.id==level.slug)?.pieces??level.start).Clone();
        }
        public void Store(Level level,Piece[] pieces)
        {
            if(!Assembly.Valid(pieces,level)) throw new ArgumentException("Invalid design");
            if(level.IsSandbox) { Current.car=(Piece[])pieces.Clone(); return; }
            var draft=d.drafts.Find(q=>q.id==level.slug);
            if(draft==null) d.drafts.Add(draft=new Draft {id=level.slug});
            draft.pieces=(Piece[])pieces.Clone();
        }

        public int Complete(int i,int stars)
        {
            if(i<0 || i>=data.campaign.Length || i>Unlocked || stars<0 || stars>3) throw new ArgumentOutOfRangeException();
            bool first=i==Unlocked;
            if(first) { d.records.Add(0); d.adCounter++; }
            int earned=(first?3:0)+2*Max(0,stars-d.records[i]);
            d.records[i]=Max(d.records[i],stars);
            d.crystals+=earned;
            return earned;
        }
        public bool Award(string id,int stars,double time,Piece[] pieces=null)
        {
            var next=new Medal {id=id,stars=stars,time=time,pieces=pieces?.Select(p=>p.Copy()).ToArray()};
            if(!ValidRecord(next)) return false;
            var old=Record(id);
            if(old!=null)
            {
                if(old.stars>stars) return false;
                if(old.stars==stars)
                {
                    int oldSize=old.pieces?.Length??0, size=pieces?.Length??0;
                    if(oldSize<size || oldSize==size && old.time<=time) return false;
                }
                d.medals.Remove(old);
            }
            d.medals.Add(next);
            return true;
        }

        public bool Grant(string key,string sku)
        {
            if(string.IsNullOrEmpty(key) || d.grants.Contains(key)) return false;
            switch(sku)
            {
                case "no_ads": d.noAds=true; break;
                case "gems_50": d.crystals+=50; break;
                case "gems_150": d.crystals+=150; break;
                default: return false;
            }
            d.grants.Add(key);
            return true;
        }
        public bool Reward(long unixSeconds)
        {
            if(unixSeconds<d.rewardAt) return false;
            d.crystals+=5; d.rewardAt=unixSeconds+60; return true;
        }

        public bool Expand(Item item)
        {
            if(d.crystals<item.cost || Unlocked<item.unlock || Quota(item)>=item.limit) return false;
            var extra=d.extra.Find(e=>e.id==item.id);
            if(extra==null) d.extra.Add(extra=new Extra{id=item.id});
            extra.count++;
            d.crystals-=item.cost;
            return true;
        }
        public sealed class Quote
        {
            public int cost,level;
            public bool overflow;
            public List<Extra> needs=new List<Extra>();
        }
        public Quote Price(Piece[] pieces)
        {
            var q=new Quote();
            foreach(var t in Parts.All)
            {
                var item=data[t];
                int n=pieces.Count(p=>p.type==t);
                if(n>item.limit) q.overflow=true;
                n-=Quota(item);
                if(n<=0) continue;
                if(item.unlock>Unlocked) q.level=Max(q.level,item.unlock);
                q.needs.Add(new Extra{id=item.id,count=n});
                q.cost+=item.cost*n;
            }
            return q;
        }

        // All shortages are priced again on confirmation. The inventory and
        // wallet change together only after the entire imported model fits.
        public Piece[] PurchaseCopy(Piece[] source,int accepted)
        {
            if(source==null || source.Length==0 || !Assembly.FitsTogether(source)) return null;
            var q=Price(source);
            if(q.cost!=accepted || q.cost>d.crystals || q.overflow || q.level!=0) return null;
            var model=source.Select(p=>{var clone=p.Copy(); clone.locked=false; return clone;}).ToArray();
            var options=Sandbox(d.slot);
            foreach(var need in q.needs) options.stock[data.items[need.id].index]+=need.count;
            if(!Assembly.Valid(model,options)) return null;
            foreach(var need in q.needs)
            {
                var extra=d.extra.Find(e=>e.id==need.id);
                if(extra==null) d.extra.Add(need); else extra.count+=need.count;
            }
            d.crystals-=q.cost;
            return model;
        }
    }
}
