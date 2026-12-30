using System;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        void StockCounter()
        {
            var b=Row(49);
            ui.Face(b,Paper);
            ui.Text(new Box(52,b.y,149,b.h),"Кристаллы",16,Ink,true,Align.Left);
            ui.Pair(new Box(216,b.y,121,b.h),D.crystals+"  +","gem",17,Blue,iconSize:29);
            ui.Register(b,Cmd.Shop);
        }

        string SandboxPage()
        {
            switch(sheet)
            {
                case Sheet.Sandbox:
                    Paragraph("Выбери проект. У каждой машины своя трасса, а запас деталей общий.");
                    for(int i=0;i<Progress.Slots;i++)
                    {
                        var s=D.projects[i];
                        Link(Cmd.Slot,"Проект "+(i+1),data.routes[s.route]+" · "+s.car.Length+" дет. · "+s.segments.Length+" уч.","ic-sandbox",i,Level.IsSandbox && D.slot==i);
                    }
                    Paragraph("Открывай новые блоки и препятствия на уровнях. За кристаллы можно увеличить запас.",14,Cocoa);
                    Link(Cmd.Stock,"Запас","Детали и участки","gem");
                    Link(Cmd.Levels,"Уровни","Открыто "+data.parts.Count(p=>save.Quota(p)>0)+" из 24 деталей","ic-levels");
                    return "Песочница";
                case Sheet.Stock:
                    StockCounter();
                    var row=Row(44,14);
                    ui.Button(row.Part(0,2),Cmd.Category,"Детали","ic-drawer",stockPage==0?Green:Amber);
                    ui.Button(row.Part(1,2),Cmd.Category,"Участки","ic-track",stockPage==1?Green:Amber,1);
                    var items=stockPage==0?data.parts:data.tiles;
                    bool available=true;
                    foreach(var item in items.OrderBy(i=>i.unlock))
                    {
                        int n=save.Quota(item);
                        bool locked=n<=0;
                        if(locked && available)
                        {
                            available=false;
                            Subhead("Дальше по кампании");
                        }
                        int id=stockPage==0?item.index:data.parts.Length+Array.IndexOf(items,item);
                        string guide=locked?"После уровня "+item.unlock:n>=item.limit?"Полный запас":"Ещё одна копия · "+item.cost+" кр.";
                        Link(Cmd.Buy,item.name,guide,item.icon,id,value:locked?null:n+" / "+item.limit,disabled:locked);
                    }
                    return "Запас";
                case Sheet.StockItem:
                    int have=save.Quota(purchase);
                    var info=Row(101);
                    ui.Icon(195,info.MidY,purchase.icon,100,shade:true);
                    Paragraph(purchase.note);
                    if(have==0)
                    {
                        Paragraph("Откроется после уровня "+purchase.unlock+".");
                        Primary(Cmd.Levels,"К уровням","ic-levels");
                    }
                    else
                    {
                        StockCounter();
                        Paragraph("В каждом проекте доступно "+have+" из "+purchase.limit+" шт.");
                        if(have<purchase.limit)
                            Primary(Cmd.ConfirmStock,D.crystals<purchase.cost?"Пополнить кристаллы":"Купить ещё 1 за "+purchase.cost,"gem");
                        else Paragraph("Запас полный.",15,Blue);
                    }
                    return purchase.name;
                case Sheet.Track: return TrackPage();
                case Sheet.Tile:
                    Paragraph("Коснись участка, чтобы поставить его на трассу. Число справа показывает свободный запас.",14,Cocoa);
                    for(int i=0;i<data.tiles.Length;i++)
                    {
                        var t=data.tiles[i];
                        if(save.Quota(t)<1) continue;
                        int left=save.Quota(t);
                        for(int j=0;j<project.segments.Length;j++) if(j!=tile && project.segments[j].type==t.id) left--;
                        Link(Cmd.ChooseTile,t.name,t.note,t.icon,i,value:left>0?left.ToString():"+");
                    }
                    Link(Cmd.Stock,"Все участки","Узнать, когда откроются следующие","ic-lock",1);
                    return "Участок "+(tile+1);
                case Sheet.Transfer:
                    Paragraph("Выбери машину, чтобы скопировать её в проект "+(D.slot+1)+". Исходная сборка останется на месте.");
                    for(int i=0;i<library.Count;i++)
                    {
                        var s=library[i]; var price=s.quote;
                        string hint=s.category+" · "+s.car.Length+" дет.";
                        if(price.level>0) hint+=" · после ур. "+price.level;
                        Link(Cmd.Source,s.name,hint,s.image,i,value:price.level>0 || price.overflow?null:price.cost>0?price.cost+" кр.":"Готово",disabled:price.overflow || price.level>0);
                    }
                    return "Машины";
                default:
                    var from=library[source]; var q=from.quote;
                    var pic=Row(117);
                    if(from.image.StartsWith("plan-",StringComparison.Ordinal))
                        ui.Pic(Box.At(195,pic.MidY,182,117),from.image,shade:true);
                    else ui.Icon(195,pic.MidY,from.image,89,from.image.StartsWith("ic-",StringComparison.Ordinal)?Blue:White);
                    Paragraph(from.category+" · "+from.car.Length+" дет.",16,Blue);
                    if(q.overflow) Paragraph("Для этой сборки нужно больше копий, чем помещается в ящик.");
                    else if(q.level>0)
                    {
                        Paragraph("Сначала открой все нужные детали. Последняя появится после уровня "+q.level+".");
                        Primary(Cmd.Levels,"К уровням","ic-levels");
                    }
                    else
                    {
                        if(q.needs.Count>0)
                        {
                            StockCounter();
                            Subhead("Не хватает в ящике");
                            foreach(var x in q.needs)
                            {
                                var t=data.items[x.id];
                                Paragraph(t.name+" ×"+x.count+" · "+(x.count*t.cost)+" кр.",15,Ink,align:Align.Left);
                            }
                        }
                        Paragraph("Машина заменит текущую сборку в проекте "+(D.slot+1)+". Замену можно отменить. Купленные детали останутся в ящике.",14,Cocoa);
                        Primary(Cmd.Import,q.cost==0?"Скопировать":q.cost>D.crystals?"Пополнить кристаллы":"Купить за "+q.cost+" и собрать",q.cost>0?"gem":"ic-copy");
                    }
                    return from.name;
            }
        }

        string TrackPage()
        {
            var list=project.segments;
            tile=Clamp(tile,0,list.Length-1);
            var active=list[tile];
            var nav=Row(44,16);
            ui.Button(new Box(nav.x,nav.y,46,44),Cmd.Route,icon:"ic-previous",n:-1);
            ui.Button(new Box(nav.Right-46,nav.y,46,44),Cmd.Route,icon:"ic-next",n:1);
            ui.Text(new Box(nav.x+50,nav.y,214,44),data.routes[project.route],17,Ink,true);
            Paragraph("Выбери участок. Нажми на его название, чтобы заменить. Звезду можно сдвинуть в другую полосу.",14,Cocoa);
            var pathRow=Row(62,11);
            for(int i=0;i<list.Length;i++)
            {
                var cell=pathRow.Part(i,list.Length,4);
                var thumb=data.items[list[i].type];
                ui.Face(cell,i==tile?Green:Entry);
                ui.Icon(cell.MidX,cell.y+21,thumb.icon,Min(35,cell.w-3),shade:true);
                ui.Text(new Box(cell.x,cell.Bottom-24,cell.w,22),(i+1).ToString(),14,i==tile?Milk:Ink);
                ui.Register(cell,Cmd.PieceOfTrack,i);
            }
            var item=data.items[active.type];
            Link(Cmd.Tile,(tile+1)+". "+item.name,item.note,item.icon,tile,true);
            var lane=Row(50,14);
            for(int i=-1;i<=1;i++)
            {
                string text=i==0?"Центр":i<0?"Слева":"Справа";
                ui.Button(lane.Part(i+1,3),Cmd.Lane,text,active.lane==i?"star":null,active.lane==i?Green:Amber,i,14);
            }
            var move=Row(44,14);
            ui.Button(move.Part(0,2),Cmd.ShiftTile,"Раньше","ic-left",n:-1,enabled:tile>0);
            ui.Button(move.Part(1,2),Cmd.ShiftTile,"Позже","ic-right",n:1,enabled:tile<list.Length-1);
            var edit=Row(44,15);
            ui.Button(edit.Part(0,2),Cmd.AddTile,"Добавить","ic-plus",Green,enabled:list.Length<7);
            ui.Button(edit.Part(1,2),Cmd.RemoveTile,"Убрать","ic-trash",Amber,enabled:list.Length>3);
            Primary(Cmd.Preview,"Рассмотреть трассу","ic-track");
            Primary(Cmd.Close,"К сборке","ic-hammer",face:Green);
            Link(Cmd.Stock,"Запас участков",null,"ic-sandbox",1);
            return "Трасса "+(D.slot+1);
        }

        string ShopPage()
        {
            if(AdActive)
            {
                var scene=Row(141);
                ui.Face(scene,"ui-card");
                ui.Icon(scene.MidX,scene.MidY,"rocket",100,shade:true);
                for(int i=0;i<3;i++) ui.Icon(scene.x+26+38*i,scene.y+42-i*10,"star",26);
                if(host.Live) Paragraph("Загрузка ролика…");
                else
                {
                    Paragraph("До самой Луны",19,Ink,true);
                    Paragraph("Попробуй собрать ракету в песочнице.");
                    ui.Bar(Row(11),Clamp((now-adStart)/Duration,0,1));
                    Paragraph("Демо без рекламной сети",14,Cocoa);
                }
                Primary(Cmd.AdNext,rewardAd?"Пропустить без бонуса":"Пропустить",face:Amber);
                return host.Live?"Реклама":"Тест рекламы";
            }
            string Price(int i) => !host.Live?"Демо":prices.TryGetValue(skus[i],out var tag) && !string.IsNullOrEmpty(tag)?tag:"Нет цены";
            if(sheet==Sheet.Offer)
            {
                ui.Icon(195,Row(96).MidY,offer==0?"ic-video":"gem",83,offer==0?Blue:White);
                Paragraph(descriptions[offer]);
                Paragraph(host.Live?"Подтверждение оплаты откроется в Google Play.":"Демонстрационная покупка. Реальные деньги не списываются.",15,Cocoa);
                Primary(Cmd.ConfirmOffer,host.Live?"Купить · "+Price(offer):"Получить в демо","ic-check");
                Primary(Cmd.Back,"Отмена",face:Amber);
                return products[offer];
            }
            var gems=Row(58,14);
            ui.Face(gems,Plate);
            ui.Pair(gems,"Кристаллы · "+D.crystals,"gem",19,Milk,true,true,iconSize:39);
            if(!host.Live) Paragraph("Демонстрационный магазин. Покупки бесплатны, реклама тестовая.",14,Cocoa);
            for(int i=0;i<skus.Length;i++)
            {
                bool removed=i==0 && D.noAds;
                string detail=removed?"Реклама отключена":descriptions[i]+" · "+Price(i);
                Link(Cmd.Offer,products[i],detail,i==0?"ic-video":"gem",i,i==0);
            }
            long wait=Max(0,D.rewardAt-host.time());
            string label=wait>0?"Бонус через "+wait+" с":D.noAds?"Забрать бонус · +5":host.Live?"Смотреть ролик · +5":"Демо ролика · +5";
            Primary(Cmd.Reward,label,D.noAds?"gem":"ic-video",enabled:wait==0);
            if(host.Live)
            {
                Link(Cmd.Restore,"Восстановить покупки",null,"ic-reset");
                Link(Cmd.Privacy,"Настройки рекламы",null,"ic-info");
            }
            return "Магазин";
        }
    }
}
