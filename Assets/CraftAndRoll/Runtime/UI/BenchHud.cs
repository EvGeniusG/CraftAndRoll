using System;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        static string Number(double n) => n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',');
        static string Weight(double n) => Number(n)+" г";
        static string Seconds(double n) => n.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" с";
        static string LayerName(int layer) => layer==0?"Центр":(layer<0?"Дальше ":"Ближе ")+Abs(layer);
        int LevelStars(int index) => index>=0 && index<save.Unlocked?D.records[index]:0;
        int Stamps(Level l)=>l.goals.Count(g=>save.Record(g.id)!=null);
        int TotalStamps()=>data.lab.Sum(Stamps);

        void Title(string text,Cmd cmd,int stars=-1,string line=null,float width=144)
        {
            float y=ui.top;
            float w=Min(182,Max(width,Typography.Width(text,18,true)+36));
            var b=Box.At(195,y+30,w,60);
            ui.Face(b,Plate);
            ui.Register(b,cmd);
            ui.Face(Box.At(b.x+11,b.MidY,5,5),"ui-pin");
            ui.Face(Box.At(b.Right-11,b.MidY,5,5),"ui-pin");
            ui.Text(new Box(b.x+14,y+3,w-28,stars>=0?43:line==null?53:28),text,18,Milk,true,shade:true);
            if(stars>=0) ui.Stars(195,y+50,stars,23,3,true);
            if(line!=null) ui.Text(new Box(b.x+14,y+30,w-28,24),line,14,Honey);
        }

        void Wallet()
        {
            var b=new Box(291,ui.top+5,85,39);
            ui.Face(b,Plate);
            ui.Icon(297,b.MidY,"gem",32,shade:true);
            ui.Text(new Box(311,b.y,35,b.h),D.crystals.ToString(),17,Milk,shade:true);
            ui.Face(Box.At(359,b.MidY,26,26),"ui-green");
            ui.Icon(359,b.MidY,"ic-plus",18,Milk);
            ui.Register(b.Pad(5),Cmd.Shop);
        }

        Box Message(string text,Cmd cmd,string icon="ic-bulb",float offset=86)
        {
            int font=ui.usable<665?14:15;
            string lines=Typography.Wrap(text,281,font);
            var b=new Box(0,0,Min(340,Max(164,Typography.Width(lines,font)+61)),Max(40,Typography.Lines(lines)*(font+3)+12));
            b=new Box(195-b.w/2,ui.top+(ui.usable<670?offset-14:offset),b.w,b.h);
            ui.Face(b,Note,turn:1.04f);
            if(icon!=null) ui.Icon(b.x+25,b.MidY+2,icon,20,icon.StartsWith("ic-",StringComparison.Ordinal)?Cocoa:White);
            ui.Text(new Box(b.x+37,b.y,b.w-52,b.h),lines,font,Ink,turn:1.04f);
            ui.Register(b,cmd);
            return b;
        }

        string BenchHint()
        {
            var p=work.focus;
            if(test.HasValue) return test==Part.Latch?"После сброса · этап "+p.Stage:"Проба механизма";
            if(work.Moving) return work.copy?"Коснись крепления для копии":"Выбери новое крепление";
            if(p!=null)
            {
                var info=data[p.type];
                return (p.locked?"Закреплено · ":"")+info.name+" · "+Weight(info.mass);
            }
            if(Tutorial && work.selected==Part.Wheel) return "Прикрепи передние колёса";
            if(work.selected.HasValue)
            {
                var info=data[work.selected.Value];
                return info.name+" · "+Weight(info.mass)+(work.sockets.Count==0?" · нет места":"");
            }
            if(showingBalance) return "Масса "+Weight(work.Stats.mass)+" · центр тяжести";
            if(work.First && work.Ready=="") return "Готово! Можно ехать";
            return (Level.IsLab?work.car.Length+" / 10 дет. · ":"")+Level.tip;
        }

        void DrawBench()
        {
            var p=work.focus;
            float y=ui.top;
            ui.Button(new Box(13,y,48,48),Cmd.Menu,icon:"ic-menu");
            var title=work.Campaign?"Уровень "+levelNumber:Level.name;
            var open=work.Campaign?Cmd.Levels:work.Blueprint?Cmd.Plans:Level.IsLab?Cmd.Lab:Cmd.Projects;
            int record=work.Campaign?LevelStars(work.campaignIndex):save.Record(Level.slug)?.stars??0;
            Title(title,open,record);
            Wallet();
            var hint=Message(BenchHint(),showingBalance?Cmd.Balance:Cmd.Tip);
            bool browsing=work.Moving || work.selected.HasValue && !Tutorial || p!=null;
            if(Level.IsLab && !browsing && !showingBalance)
                ui.Button(Box.At(195,hint.Bottom+28,138,39),Cmd.LabRecord,"Идеи · "+Stamps(Level)+" / 3","ic-bulb",Plate,size:14);
            if(zoom>1.01f || Abs(angle-.374f)>.25f || Abs(tilt)>.05f)
                ui.Button(new Box(13,y+59,41,40),Cmd.Home,icon:"ic-camera",face:Slim);

            if(!test.HasValue)
            {
                if(work.selected.HasValue || work.Moving) Sockets(hint.Bottom);
                else if(p!=null)
                {
                    var q=SocketPoint(p);
                    float d=Clamp(stage.Unit*.8f,37,67);
                    ui.Face(Box.At(q,d,d),"ui-ring-square");
                    if(p.Axle)
                    {
                        var badge=Box.At(q.x+5,q.y+d*.43f,43,23);
                        ui.Face(badge,Plate);
                        ui.Icon(badge.x+14,badge.MidY,"ic-fast",15,p.drive?Honey:0x97aaa2);
                        ui.Icon(badge.x+30,badge.MidY,"ic-turn",14,p.steer?Honey:0x97aaa2);
                    }
                }
                else if(showingBalance) CenterOfGravity();
            }
            Tools();
            Tray();
            BottomRow();
            if(drag.HasValue) ui.Icon(tip.x,tip.y-37,data[drag.Value].id,68,White,.88f,true);
        }

        Point SocketPoint(Piece p)=>stage.Project(p.Position+new V(0,0,p.Axle?1.21:.917));
        void Sockets(float hintBottom)
        {
            float size=Clamp(stage.Unit*.821f,26,59);
            if(Tutorial) size=50;
            bool any=false;
            for(int i=0;i<work.sockets.Count;i++)
            {
                var p=work.sockets[i];
                if(!ValidSocket(p)) continue;
                Point q=SocketPoint(p);
                if(q.y<hintBottom+9 || q.y>toolsTop+4 || q.x<0 || q.x>390) continue;
                bool bright=Tutorial && p.type==Part.Wheel || work.sockets.Count==1;
                float r=size*(bright && !D.low?1+.045f*MathF.Sin(now*4.06f):1);
                var b=Box.At(q,r,r);
                bool hit=i==hover;
                string prefix=hit?"ui-hit-":bright?"ui-tutor-":"ui-mount-";
                ui.Face(b,prefix+(p.Axle?"round":"square"));
                ui.Icon(q.x,q.y,hit?"ic-check":"ic-plus",r*.49f,hit?0x005940:Milk,shade:true);
                float touch=Max(40,r);
                float left=Max(0,q.x-touch/2);
                ui.Register(new Box(left,q.y-touch/2,Min(390,q.x+touch/2)-left,touch),Cmd.Mount,i);
                any=true;
            }
            if(!any && work.sockets.Count>0 && zoom>1.01f)
                ui.Button(Box.At(195,toolsTop-30,163,40),Cmd.Home,"Вся машина","ic-camera",Slim,size:14);
        }
        void CenterOfGravity()
        {
            var stats=work.Stats;
            Point center=stage.Project(stats.center);
            var bottom=stage.Project(new V(stats.center.x,stats.bottom,stats.center.z));
            for(float y=center.y;y<bottom.y;y+=8) ui.Rect(new Box(center.x-1,y,2,4),Milk,.82f);
            ui.Face(Box.At(center,28,28),"ui-count");
            ui.Icon(center.x,center.y,"ic-balance",19,Honey);
            ui.Register(Box.At(center,46,46),Cmd.Balance);
            var detail=Box.At(195,toolsTop-35,260,41);
            ui.Button(detail,Cmd.Balance,"Тяга "+stats.drive+" · поворот "+stats.steering+" · опоры "+stats.axles,"ic-info",Plate,size:14);
        }

        void Tools()
        {
            var row=new Box(12,toolsTop+5,366,43);
            var p=work.focus;
            if(test.HasValue)
            {
                ui.Button(row.Part(0,2),Cmd.Probe,"К деталям","ic-previous");
                ui.Button(row.Part(1,2),Cmd.Tip,"Как работает","ic-info",Green);
                return;
            }
            if(work.Moving || work.selected.HasValue && !Tutorial)
            {
                ui.Button(new Box(11,row.y,42,43),Cmd.Clear,icon:"ic-close");
                int layer=work.layer;
                ui.Button(new Box(61,row.y,47,43),Cmd.Layer,icon:"ic-previous",face:Slim,n:layer-1,enabled:layer> -2);
                ui.Face(new Box(113,row.y+1,114,41),Plate);
                ui.Text(new Box(119,row.y+2,102,39),LayerName(layer),15,Milk,shade:true);
                ui.Register(new Box(113,row.y,114,43),Cmd.Layer,0);
                ui.Button(new Box(232,row.y,47,43),Cmd.Layer,icon:"ic-next",face:Slim,n:layer+1,enabled:layer<2);
                var end=new Box(286,row.y,93,43);
                if(work.Moving && work.copy) ui.Button(end,Cmd.Twin,"На борт","ic-mirror",Green,size:13,enabled:work.Twin!=null);
                else if(work.Moving) ui.Button(end,Cmd.Mounted,"Детали","ic-drawer",size:13);
                else ui.Button(end,Cmd.Mirror,"×2","ic-mirror",work.mirror?Green:Amber,size:17,enabled:work.mirror || work.Available(work.selected.Value)>1);
                return;
            }
            if(p!=null)
            {
                ui.Button(new Box(11,row.y,43,43),Cmd.Clear,icon:"ic-close");
                var middle=new Box(62,row.y,207,43);
                if(p.Axle)
                {
                    ui.Button(middle.Part(0,2),Cmd.ToggleDrive,p.drive?"Привод":"Накат","ic-fast",p.drive?Green:Amber,size:14);
                    ui.Button(middle.Part(1,2),Cmd.ToggleSteer,p.steer?"Рулит":"Жёстко","ic-turn",p.steer?Green:Amber,size:14);
                }
                else if(p.locked) ui.Button(middle,Cmd.Details,"В основе","ic-lock",Slim,(int)p.type,14);
                else if(p.type.IsLink() || p.type==Part.Latch)
                {
                    if(p.type==Part.Latch) ui.Button(middle.Part(0,2),Cmd.Stage,"Этап "+p.Stage,"ic-drawer",size:14);
                    else ui.Button(middle.Part(0,2),Cmd.Rotate,Parts.DirectionNames[p.dir],"ic-reset",size:14);
                    ui.Button(middle.Part(1,2),Cmd.Probe,"Проба","ic-play",Green,size:14);
                }
                else if(p.type.Aimable()) ui.Button(middle,Cmd.Rotate,"Тяга "+Parts.DirectionNames[p.Bearing],"ic-reset",size:15);
                else
                {
                    ui.Button(middle.Part(0,2),Cmd.Move,"Сдвиг","ic-move",size:14);
                    ui.Button(middle.Part(1,2),Cmd.Copy,"Копия","ic-copy",size:14);
                }
                ui.Button(new Box(278,row.y,46,43),Cmd.Edit,icon:"ic-gear");
                ui.Button(new Box(333,row.y,46,43),Cmd.Remove,icon:"ic-trash",face:Go,enabled:!p.locked);
                return;
            }
            if(work.First)
            {
                ui.Button(new Box(12,row.y,129,43),Cmd.Sandbox,"Песочница","ic-sandbox",Slim,size:14);
                ui.Button(new Box(145,row.y,113,43),Cmd.Plans,"Чертежи","ic-plans",Slim,size:14);
                ui.Button(new Box(262,row.y,116,43),Cmd.Preview,"Маршрут","ic-track",Slim,size:14);
            }
            else
            {
                bool sand=Level.IsSandbox;
                ui.Button(new Box(12,row.y,102,43),sand?Cmd.Transfer:Cmd.Plans,sand?"Машины":"Чертежи","ic-plans",Slim,size:14);
                ui.Button(new Box(121,row.y,98,43),sand?Cmd.Stock:Cmd.Levels,sand?"Запас":"Уровни",sand?"ic-sandbox":"ic-levels",Slim,size:14);
                ui.Button(new Box(226,row.y,44,43),Cmd.Scale,icon:"ic-balance",face:showingBalance?Green:Amber);
                ui.Button(new Box(277,row.y,101,43),sand?Cmd.Track:Cmd.Preview,sand?"Трасса":"Маршрут","ic-track",Slim,size:14);
            }
        }
        Box DropZone=>new Box(6,ui.bottom-166,378,99);
        void Tray()
        {
            float y=ui.bottom-166;
            ui.Face(DropZone,"ui-tray");
            if(grab?.source!=null)
            {
                var drop=DropZone.Inset(15,14);
                bool hit=DropZone.Contains(tip);
                ui.Face(drop,hit?Go:Plate);
                ui.Pair(drop,hit?"Отпусти, чтобы снять":"Сюда, чтобы снять","ic-trash",17,Milk,false,true,iconSize:29);
                return;
            }
            bool pages=LastPage>0;
            if(pages)
            {
                foreach(int dir in new[]{-1,1})
                {
                    float x=dir<0?23:367;
                    ui.Icon(x,y+47,dir<0?"ic-previous":"ic-next",25,Milk,shade:true);
                    ui.Register(Box.At(x,y+48,40,78),Cmd.Page,TrayPage+dir);
                }
                for(int i=0;i<=LastPage;i++)
                {
                    float x=195+(i-LastPage*.5f)*12;
                    ui.Face(Box.At(x,y+91,6,6),"ui-disc",tint:i==TrayPage?0xffdf8c:0x432115);
                }
            }
            int count=Min(4,Level.order.Length-4*TrayPage);
            float w=pages?69:80,gap=pages?6:8;
            for(int i=0;i<count;i++)
            {
                Part kind=Level.order[4*TrayPage+i];
                bool picked=work.selected==kind;
                int left=work.Available(kind);
                float x=195+(i-(count-1)*.5f)*(w+gap);
                float cy=y+(pages?47:49);
                var tileBox=Box.At(x,cy,w,pages?71:75);
                ui.Face(tileBox,picked?"ui-picked":"ui-well");
                ui.Icon(x,cy-(picked?4:2),data[kind].id,w*(picked?.91f:.826f),White,left>0?1:.45f,true);
                var badge=Box.At(tileBox.Right-9,tileBox.Bottom-9,24,24);
                ui.Face(badge,left==0?"ui-spent":"ui-count");
                ui.Text(badge,left.ToString(),14,Milk,shade:true);
                ui.Register(tileBox,Cmd.Tray,(int)kind);
            }
        }

        void BottomRow()
        {
            bool drawer=LastPage>0;
            float y=ui.bottom-50;
            var tools=new Box(15,y,drawer?199:171,49);
            int n=drawer?4:3;
            ui.Button(tools.Part(0,n,drawer?6:11),Cmd.Undo,icon:"ic-undo",enabled:work.CanUndo);
            ui.Button(tools.Part(1,n,drawer?6:11),Cmd.Redo,icon:"ic-redo",enabled:work.CanRedo);
            ui.Button(tools.Part(2,n,drawer?6:11),Cmd.Reset,icon:"ic-reset");
            if(drawer) ui.Button(tools.Part(3,n,6),Cmd.Drawer,icon:"ic-drawer",face:Green);
            float x=drawer?223:198;
            var start=new Box(x,y-3,374-x,54);
            ui.Button(start,Cmd.Start,"Поехали!","flag",Go,size:drawer?19:21,iconSize:40);
        }

        void DrawLooks()
        {
            var style=data.uniforms[outfit];
            ui.Button(new Box(13,ui.top,48,48),Cmd.Back,icon:"ic-previous");
            Title("Форма пилота",Cmd.Back,width:173);
            var total=Box.At(333,ui.top+24,82,41);
            ui.Face(total,Plate); ui.Pair(total,save.Stars.ToString(),"star",16,Milk,shade:true);
            Message("Поверни фигурку пальцем",Cmd.Home,"ic-inspect");
            float y=toolsTop;
            ui.Button(new Box(21,y,46,43),Cmd.Style,icon:"ic-previous",n:outfit-1);
            ui.Button(new Box(323,y,46,43),Cmd.Style,icon:"ic-next",n:outfit+1);
            ui.Button(new Box(79,y,232,44),Cmd.Home,style.name,face:Plate,size:19,serif:true);
            ui.Face(new Box(6,y+56,378,93),"ui-tray");
            for(int i=0;i<data.uniforms.Length;i++)
            {
                var cell=Box.At(48+58.8f*i,y+102,54,63);
                ui.Face(cell,i==outfit?"ui-picked":"ui-well");
                ui.Icon(cell.MidX,cell.MidY-3,"style-"+i,51,White,save.CanWear(i)?1:.68f,true);
                if(!save.CanWear(i)) ui.Icon(cell.MidX+13,cell.Bottom-10,"ic-lock",19,Milk,shade:true);
                else if(D.uniform==i) ui.Icon(cell.MidX+13,cell.Bottom-10,"ic-check",18,0xa9ff95,shade:true);
                ui.Register(cell,Cmd.Style,i);
            }
            ui.Button(new Box(14,ui.bottom-51,153,50),Cmd.Back,"К сборке","ic-hammer");
            int left=style.stars-save.Stars;
            ui.Button(new Box(176,ui.bottom-51,200,50),Cmd.Wear,left>0?"Ещё "+left+" зв.":outfit==D.uniform?"Надето":"Надеть",
                left>0?"star":"ic-check",left>0?Slim:Go,size:17,enabled:left<=0);
        }

        void DrawLesson()
        {
            bool done=lessonStep>=Level.lessons.Length;
            ui.Button(new Box(13,ui.top,47,47),Cmd.TeachBack,icon:"ic-undo",enabled:lessonStep>0);
            Title(Level.name,Cmd.None,line:done?"Готово!":"Шаг "+(lessonStep+1)+" из "+Level.lessons.Length);
            ui.Button(new Box(330,ui.top,47,47),Cmd.TeachExit,icon:"ic-close");
            ui.Bar(new Box(61,ui.top+76,268,9),(double)lessonStep/Level.lessons.Length);
            var next=Pending;
            foreach(var p in next)
            {
                Point spot=SocketPoint(p);
                if(spot.x<24 || spot.x>366 || spot.y<ui.top+110 || spot.y>toolsTop-23) continue;
                var cell=Box.At(spot,48,48);
                ui.Face(cell,p.Axle?"ui-tutor-round":"ui-tutor-square");
                ui.Icon(spot.x,spot.y,"ic-plus",23,Milk,shade:true);
                ui.Register(cell,Cmd.Teach);
            }
            var b=new Box(14,ui.bottom-185,362,116);
            ui.Face(b,Note);
            ui.Icon(b.x+50,b.MidY,done?"flag":data[next[0].type].id,75,shade:true);
            var line=new Box(108,b.y+9,253,26);
            string label=done?Level.name:data[next[0].type].name+(next.Length>1?" ×"+next.Length:"");
            ui.Text(line,label,18,Ink,true,Align.Left);
            string note=done?"Забери машину на верстак, чтобы испытать её. Это действие можно отменить.":Level.lessons[lessonStep].note;
            ui.Text(new Box(108,b.y+34,250,75),Typography.Wrap(note,248,14),14,Ink,align:Align.Left);
            ui.Button(new Box(14,ui.bottom-51,139,50),Cmd.TeachExit,"Моя версия");
            ui.Button(new Box(163,ui.bottom-51,213,50),Cmd.Teach,done?"На верстак":next.Length>1?"Поставить пару":"Поставить",
                done?"ic-hammer":"ic-plus",Go,size:17);
        }

        void DrawFitting()
        {
            ui.Button(new Box(13,ui.top,47,47),Cmd.Back,icon:"ic-close");
            var option=choices[fitting];
            var p=work.focus;
            Title("Примерка",Cmd.Back,line:before?"Было":"Станет");
            Message(before?data[p.type].name:data[option.kind].name,Cmd.Before,"ic-swap");
            var box=new Box(14,ui.bottom-186,362,113);
            ui.Face(box,Note);
            ui.Icon(71,box.MidY,data[p.type].id,67,shade:true);
            ui.Icon(319,box.MidY,data[option.kind].id,67,shade:true);
            ui.Text(new Box(109,box.y+13,172,26),Weight(work.Stats.mass)+"  /  "+Weight(option.stats.mass),16);
            ui.Button(new Box(129,box.y+47,132,44),Cmd.Before,before?"Станет":"Было","ic-swap",Green);
            ui.Button(new Box(14,ui.bottom-51,151,50),Cmd.Back,"Отмена","ic-close");
            ui.Button(new Box(175,ui.bottom-51,202,50),Cmd.Apply,"Заменить","ic-check",Go);
        }
    }
}
