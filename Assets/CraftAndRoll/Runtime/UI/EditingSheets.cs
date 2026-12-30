using System;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        static readonly string[] groups={"Все","Ход","Рама","Тяга","Ещё"};
        static int Group(Part p)
        {
            if(p.IsAxle() || p==Part.Pontoon) return 1;
            if(p.IsLink() || p==Part.Block || p==Part.Truss || p==Part.Latch || p==Part.Ballast) return 2;
            if(p==Part.Fan || p==Part.Screw || p==Part.Prop || p==Part.Motor || p==Part.Rocket || p==Part.Rotor) return 3;
            return 4;
        }
        string EditingPage()
        {
            var p=work.focus;
            switch(sheet)
            {
                case Sheet.Drawer:
                    if(work.car.Length>0) Primary(Cmd.Mounted,"На машине · "+work.car.Length,"ic-sandbox",face:Green);
                    var tabs=Row(40,14);
                    for(int i=0;i<groups.Length;i++)
                        ui.Button(tabs.Part(i,groups.Length,5),Cmd.Section,groups[i],face:section==i?Green:Amber,n:i,size:14);
                    int shown=0; Box lineBox=default;
                    foreach(var kind in Level.order)
                    {
                        if(section>0 && Group(kind)!=section) continue;
                        if(shown%3==0) lineBox=Row(104,8);
                        var b=lineBox.Part(shown%3,3,7);
                        int left=work.Available(kind);
                        ui.Face(b,work.selected==kind?Gold:Entry);
                        ui.Icon(b.MidX,b.MidY-13,data[kind].id,64,White,left>0?1:.52f,true);
                        ui.Text(new Box(b.x+5,b.Bottom-29,b.w-10,23),data[kind].name,14);
                        ui.Face(Box.At(b.Right-16,b.y+17,25,25),left>0?"ui-count":"ui-spent");
                        ui.Text(Box.At(b.Right-16,b.y+17,23,23),left.ToString(),13,Milk);
                        ui.Register(b,left>0?Cmd.Pick:Cmd.Details,(int)kind);
                        shown++;
                    }
                    if(shown==0) Paragraph("В этом наборе таких деталей нет.");
                    if(Level.IsSandbox) Primary(Cmd.Stock,"Расширить запас","ic-plus",face:Green);
                    return "Ящик деталей";
                case Sheet.Mounted: return MountedPage();
                case Sheet.Tip:
                    Paragraph(Level.name,21,Ink,true);
                    Paragraph(Level.hint);
                    if(Level.IsLab) Primary(Cmd.LabRecord,"Идеи · "+Stamps(Level)+" / 3","ic-bulb",face:Green);
                    Primary(Cmd.Preview,"Рассмотреть маршрут","ic-track");
                    Link(Cmd.Help,"Как собирать",null,"ic-hammer");
                    return "Подсказка";
                case Sheet.Part:
                    var item=data[details];
                    var image=Row(122);
                    ui.Icon(195,image.MidY,item.id,120,shade:true);
                    Paragraph(item.note,16);
                    Paragraph("Масса "+Weight(item.mass)+" · В ящике "+work.Available(details)+" шт.",15,Cocoa);
                    if(p!=null && p.type==details)
                    {
                        if(p.type.Aimable()) Paragraph("Направление · "+Parts.DirectionNames[p.Bearing],15,Blue);
                        Primary(Cmd.Edit,"Действия с деталью","ic-gear",face:Green);
                    }
                    if(work.Available(details)>0) Primary(Cmd.Pick,"Взять из ящика","ic-plus");
                    else if(Level.IsSandbox) Primary(Cmd.Buy,"В запас","ic-sandbox",(int)details,face:Green);
                    Link(Cmd.Drawer,"Другие детали",null,"ic-drawer");
                    return item.name;
                case Sheet.Edit:
                    var title=data[p.type];
                    Paragraph(title.note);
                    var branch=Assembly.Branch(work.car,p);
                    if(!p.locked)
                    {
                        string info=branch.Length>1?"Ветка из "+branch.Length+" деталей":"Одна деталь";
                        Link(Cmd.Move,"Перенести",info,"ic-move");
                        Link(Cmd.Copy,"Копия","Повторить вместе с креплениями","ic-copy");
                        Link(Cmd.Swap,"Заменить","Примерить другие блоки","ic-swap");
                        if(p.type.IsLink())
                        {
                            var link=work.Joints.links.Find(v=>v.head==p);
                            Paragraph(link.blocked?"Пустой ход или препятствие. Проверь сторону крепления.":"Подвижная ветка · "+link.load.Length+" дет.",14,Blue);
                        }
                    }
                    else Paragraph("Деталь закреплена в основе этой машины. Её нельзя снять.",15,Cocoa);
                    Link(Cmd.Mounted,"Все детали",LayerName(p.z),"ic-inspect");
                    Link(Cmd.Balance,"Баланс",Weight(work.Stats.mass),"ic-balance");
                    if(!p.locked) Primary(Cmd.Remove,"Снять","ic-trash");
                    return title.name;
                case Sheet.Reset:
                    Paragraph("Вернуть начальную сборку? При желании её можно будет отменить.");
                    Primary(Cmd.ConfirmReset,"Начальная сборка","ic-reset");
                    Primary(Cmd.Empty,Level.start.Any(x=>x.locked)?"Оставить основу":"Только кресло","ic-trash",face:Amber);
                    Primary(Cmd.Back,"Продолжить сборку","ic-hammer",face:Green);
                    return "Начать заново";
                case Sheet.Remove:
                    Paragraph("Вместе с этой деталью снимутся все блоки, которые на ней держатся.");
                    Paragraph("Вернётся в ящик · "+Assembly.Branch(work.car,p).Length+" дет.",16,Blue);
                    Dual(Cmd.Back,"Отмена",Cmd.ConfirmRemove,"Снять",null,"ic-trash",Go);
                    return "Снять ветку?";
                case Sheet.Swap:
                    Paragraph("Выбери замену, чтобы сравнить её с исходной сборкой.");
                    for(int i=0;i<choices.Count;i++)
                    {
                        var fit=choices[i]; var option=data[fit.kind];
                        string what=fit.batch==Assembly.Batch.Single?"Одна деталь":fit.batch==Assembly.Batch.Pair?"Оба борта":"Все такие детали";
                        Link(Cmd.Refit,option.name,what+" · "+Weight(fit.stats.mass),option.id,i);
                    }
                    return "Замена";
                default: return BalancePage();
            }
        }

        string BalancePage()
        {
            var stats=work.Stats;
            void Metric(string title,string value)
            {
                var b=Row(39,7); ui.Face(b,Paper);
                ui.Text(new Box(b.x+13,b.y,167,b.h),title,14,Ink,align:Align.Left);
                ui.Text(new Box(b.Right-144,b.y,130,b.h),value,15,Blue,align:Align.Right);
            }
            Metric("С пилотом",Weight(stats.mass));
            Metric("Высота",Number(stats.Height)+" кл.");
            Metric("Запас плавучести",Weight(stats.capacity-stats.mass));
            Metric("Привод / поворот",stats.drive+" / "+stats.steering);
            Metric("Центр по ширине",Abs(stats.center.z)<.06?"По центру":Number(Abs(stats.center.z))+" "+(stats.center.z>0?"справа":"слева"));
            if(stats.axles>0)
            {
                string guide=stats.center.x<stats.rear || stats.center.x>stats.front?"Центр тяжести вне опоры. Раздвинь оси или смести груз.":
                    stats.axles==1?"Вторая ось поможет удерживать нос и корму.":"Центр тяжести между опорами.";
                Paragraph(guide,15,Blue);
            }
            if(stats.axles>0 && stats.steering==0) Paragraph("Поворот заблокирован. Выбери ось и включи руль.");
            if(stats.capacity<stats.mass) Paragraph("Для воды не хватает плавучести. Добавь поплавки или сними тяжёлые детали.");
            if(work.Joints.links.Any(l=>l.blocked)) Paragraph("Один из механизмов не может сдвинуть ветку. Проверь жёлтый конец в режиме пробы.");
            Primary(Cmd.Close,"К сборке","ic-hammer",face:Green);
            return "Баланс";
        }

        string MountedPage()
        {
            var selected=work.car[pin];
            var layerBar=Row(42,16);
            for(int j=0;j<5;j++)
            {
                int z=j-2;
                ui.Button(layerBar.Part(j,5,6),Cmd.Slice,z==0?"Центр":z<0?z.ToString():"+"+z,
                    face:z==diagramLayer?Green:Amber,n:z,size:14,enabled:work.car.Any(p=>p.z==z));
            }
            Paragraph(LayerName(diagramLayer)+" · выбран "+data[selected.type].name,15,Blue);
            var pieces=work.car.Where(p=>p.z==diagramLayer).ToArray();
            int left=Min(2,pieces.Min(p=>p.x)),right=Max(3,pieces.Max(p=>p.x));
            int low=Min(0,pieces.Min(p=>p.y)),high=Max(1,pieces.Max(p=>p.y));
            float grid=Min(49,Min(294f/(right-left+1),244f/(high-low+1)));
            var b=Row(grid*(high-low+1)+23);
            ui.Face(b,"ui-card");
            Point Spot(int x,int y)=>new Point(195+(x-(right+left)*.5f)*grid,b.MidY+((low+high)*.5f-y)*grid);
            if(diagramLayer==0)
            {
                var seat=Spot(2,0);
                ui.Icon(seat.x+grid/2,seat.y-grid/2,"pilot",grid*1.77f,White,.7f);
            }
            foreach(var p in pieces)
            {
                var center=Spot(p.x,p.y);
                ui.Face(Box.At(center,grid-3,grid-3),selected==p?"ui-picked":"ui-well");
                ui.Icon(center.x,center.y,data[p.type].id,grid*.87f);
                ui.Register(Box.At(center,grid,grid),Cmd.Pin,Array.IndexOf(work.car,p));
            }
            var control=Row(45,16);
            ui.Button(new Box(38,control.y,50,45),Cmd.PinStep,icon:"ic-previous",n:-1);
            ui.Button(new Box(97,control.y,196,45),Cmd.Inspect,"Показать","ic-inspect",Green,pin);
            ui.Button(new Box(302,control.y,50,45),Cmd.PinStep,icon:"ic-next",n:1);
            foreach(var p in pieces)
                Link(Cmd.Inspect,data[p.type].name,"Ряд "+p.y+" · место "+p.x,data[p.type].id,Array.IndexOf(work.car,p),p==selected);
            return "На машине";
        }
    }
}
