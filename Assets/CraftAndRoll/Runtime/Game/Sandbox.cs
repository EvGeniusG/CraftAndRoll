using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        sealed class Source
        {
            public string name,category,image;
            public Piece[] car;
            public Progress.Quote quote;
        }
        readonly List<Source> library=new List<Source>();
        int stockPage,tile,source;
        Item purchase;
        Project project=>save.Current;
        Item ItemAt(int id)=>id<data.parts.Length?data.parts[id]:data.tiles[id-data.parts.Length];

        void Sources()
        {
            library.Clear();
            void Add(string name,string category,string image,Piece[] model)
            {
                if(model==null || model.Length==0) return;
                library.Add(new Source {name=name,category=category,image=image,car=model,quote=save.Price(model)});
            }
            for(int i=0;i<Progress.Slots;i++) if(i!=D.slot) Add("Проект "+(i+1),"Песочница","ic-sandbox",D.projects[i].car);
            foreach(var l in data.plans) Add(l.name,"Чертёж","plan-"+l.slug,save.Load(l));
            foreach(var l in data.lab)
            {
                Add(l.name,"Опыт","ic-bulb",save.Load(l));
                foreach(var g in l.goals) Add(g.name,l.name,g.icon,save.Record(g.id)?.pieces);
            }
            for(int i=Min(save.Unlocked,data.campaign.Length-1);i>=0;i--)
            {
                var l=data.campaign[i];
                Add(l.name,"Уровень "+(i+1),"ic-flag",save.Load(l));
            }
        }

        void SetSegments(Segment[] next)
        {
            if(!save.ValidRoute(next)) { Tell("Проверь запас участков."); return; }
            project.segments=next;
            tile=Clamp(tile,0,next.Length-1);
            work.RefreshStock(); Persist();
        }
        void ChooseTile(int id)
        {
            var item=data.tiles[id];
            if(save.Quota(item)<1) { Tell("Откроется после уровня "+item.unlock); return; }
            var parts=project.segments.ToList();
            var chosen=new Segment(item.id,tile<parts.Count?parts[tile].lane:0);
            if(tile==parts.Count) parts.Add(chosen); else parts[tile]=chosen;
            if(parts.Count(x=>x.type==item.id)>save.Quota(item))
            {
                purchase=item; Open(Sheet.StockItem); return;
            }
            SetSegments(parts.ToArray()); BackPage(); Sound("place");
        }
        bool Sand(Cmd cmd,int n)
        {
            switch(cmd)
            {
                case Cmd.Sandbox: case Cmd.Projects: Open(Sheet.Sandbox); break;
                case Cmd.Slot: D.slot=n; tile=0; Load(save.Sandbox(n)); break;
                case Cmd.ResetProject:
                    project.route=data.defaults[D.slot].route;
                    SetSegments((Segment[])data.defaults[D.slot].segments.Clone());
                    tile=0; Tell("Исходный маршрут восстановлен."); break;
                case Cmd.Stock: stockPage=n; Open(Sheet.Stock); break;
                case Cmd.Category: stockPage=n; ui.scroll=0; break;
                case Cmd.Buy: purchase=ItemAt(n); Open(Sheet.StockItem); break;
                case Cmd.ConfirmStock:
                    if(D.crystals<purchase.cost) { Open(Sheet.Store); break; }
                    if(!save.Expand(purchase)) break;
                    work.RefreshStock(); Persist(); BackPage(); Sound("star");
                    Tell("В запасе теперь "+save.Quota(purchase)+" шт."); break;
                case Cmd.Track:
                    tile=Clamp(tile,0,project.segments.Length-1);
                    Open(Sheet.Track); break;
                case Cmd.Route:
                    project.route=(project.route+n+data.routes.Length)%data.routes.Length;
                    work.RefreshStock(); Persist(); break;
                case Cmd.PieceOfTrack: tile=n; break;
                case Cmd.Lane:
                    var copy=(Segment[])project.segments.Clone();
                    copy[tile].lane=Clamp(n,-1,1);
                    SetSegments(copy); break;
                case Cmd.AddTile:
                    if(project.segments.Length>=7) break;
                    tile=project.segments.Length; Open(Sheet.Tile); break;
                case Cmd.RemoveTile:
                    if(project.segments.Length>3) SetSegments(project.segments.Where((_,i)=>i!=tile).ToArray());
                    break;
                case Cmd.Tile: tile=n; Open(Sheet.Tile); break;
                case Cmd.ChooseTile: ChooseTile(n); break;
                case Cmd.ShiftTile:
                    var next=(Segment[])project.segments.Clone();
                    int slot=Clamp(tile+n,0,next.Length-1);
                    (next[tile],next[slot])=(next[slot],next[tile]);
                    tile=slot; SetSegments(next); break;
                case Cmd.Transfer: Sources(); Open(Sheet.Transfer); break;
                case Cmd.Source: source=n; Open(Sheet.Source); break;
                case Cmd.Import:
                    var from=library[source];
                    var price=save.Price(from.car);
                    if(price.level>0 || price.overflow) break;
                    if(price.cost!=from.quote.cost) { from.quote=price; Tell("Стоимость пересчитана"); break; }
                    if(price.cost>D.crystals) { Open(Sheet.Store); break; }
                    if(work.Import(from.car,price.cost))
                    {
                        ToBench(); TrayPage=0; Sound("place"); Tell("Машина скопирована. Оригинал сохранён.");
                    }
                    break;
                default: return false;
            }
            return true;
        }
    }
}
