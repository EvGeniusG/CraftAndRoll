using System;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        string RacePage()
        {
            switch(sheet)
            {
                case Sheet.Pause:
                    Paragraph(Free?trial.track.room.Title:Level.name,19,Ink,true);
                    Primary(Cmd.Resume,"Продолжить","ic-play");
                    Primary(Cmd.Retry,"Заново","ic-reset",face:Green);
                    Primary(Cmd.ToBench,"К сборке","ic-hammer",face:Amber);
                    if(Free)
                    {
                        Link(Cmd.RoomMap,"Карта комнаты","Выбрать цель","ic-track");
                        Link(Cmd.Respawn,"Вернуться на старт","Сохранить звёзды и время","ic-reset");
                    }
                    Link(Cmd.Settings,"Настройки",null,"ic-gear");
                    return "Пауза";
                case Sheet.Map: return MapPage();
                case Sheet.Debrief:
                    if(judge!=null)
                    {
                        if(judge.part!=null) ui.Icon(195,Row(84).MidY,data[judge.part.type].id,82,shade:true);
                        Paragraph(judge.title,18,Ink,true);
                        Paragraph(judge.note);
                        if(judge.part!=null) Primary(Cmd.Locate,"Показать на машине","ic-inspect");
                    }
                    Paragraph(Level.hint,15,Cocoa);
                    if(tape!=null) Primary(Cmd.Replay,"Посмотреть момент","ic-video",face:Green);
                    Primary(Cmd.ToBench,"К сборке","ic-hammer",face:Amber);
                    return "Что случилось";
                default: return ResultPage();
            }
        }

        string ResultPage()
        {
            bool won=trial.status==Result.Won;
            int total=trial.stars.Length;
            var header=Row(won?86:74);
            if(won) ui.Stars(195,header.MidY-5,trial.collected,total>4?31:65,total,true);
            else ui.Icon(195,header.MidY,"style-"+D.uniform,76,shade:true);
            Paragraph(won?(Free?trial.track.room.Title:Level.name):judge?.title??trial.fail,19,Ink,true);
            if(won)
            {
                Paragraph(Seconds(trial.time)+"  ·  "+trial.original.Length+" дет.  ·  "+trial.collected+" / "+total,15,Blue);
                if(improved) Paragraph("Новый рекорд!",18,Blue,true);
                if(earned>0)
                {
                    var b=Row(49);
                    ui.Face(b,Gold);
                    ui.Pair(b,"+"+earned+"  ·  Всего "+D.crystals,"gem",17,Ink,iconSize:29);
                }
                if(!Free && work.Campaign)
                {
                    int n=save.Unlocked;
                    if(n==levelNumber && earned>0)
                    {
                        var unlocked=data.parts.Where(p=>p.unlock==n).Select(p=>p.name)
                                     .Concat(data.tiles.Where(p=>p.unlock==n).Select(p=>p.name)).ToArray();
                        if(unlocked.Length>0) Paragraph("В песочнице теперь доступны «"+string.Join("», «",unlocked)+"».",14,Cocoa);
                    }
                    if(levelNumber==data.campaign.Length) Paragraph("Все 64 уровня пройдены! В мастерской ещё ждут опыты и свободные маршруты.");
                }
                if(lab!=null)
                {
                    if(lab.Award!=null) Link(Cmd.LabRecord,lab.Award.name,"Решения · "+Stamps(Level)+" / 3",lab.Award.icon,special:true);
                    else Paragraph(lab.Feedback());
                }
                string title=Free?"К сборке":work.Campaign?levelNumber<data.campaign.Length?"Следующий уровень":"Все уровни":
                    work.Blueprint?"Другие чертежи":Level.IsLab?"Все опыты":"Изменить трассу";
                Primary(Cmd.Next,title,Free?"ic-hammer":"ic-next");
            }
            else
            {
                Paragraph(judge?.note??trial.fail,15,Cocoa);
                if(Free) Primary(Cmd.Respawn,"Вернуться со звёздами","ic-reset");
                else Link(Cmd.Debrief,"Что случилось",judge?.part!=null?data[judge.part.type].name:"Подсказка к трассе","ic-bulb");
            }
            if(tape!=null) Primary(Cmd.Replay,"Разбор заезда","ic-video",face:Green);
            if(won && Free) Primary(Cmd.Retry,"Ещё раз","ic-reset",face:Green);
            else Dual(Cmd.ToBench,"К сборке",Cmd.Retry,"Ещё раз","ic-hammer","ic-reset",won?Amber:Go);
            return won?"Кубик у флага!":"Ещё попытка";
        }

        string MapPage()
        {
            var room=trial.track.room;
            Paragraph(room.Title,18,Ink,true);
            Paragraph("Стрелка показывает твой курс. Коснись звезды или флага, чтобы настроить компас.");
            var board=Row(room.boat?161:254);
            ui.Face(board,"ui-card");
            // Frame the actual pool for a boat. At the scale of the whole
            // room the three targets would overlap each other's hit areas.
            float scale=room.boat?7.53f:2.66f;
            Point Spot(double x,double z)=>new Point(195+(float)(x-(room.boat?25:0))*scale,board.MidY+(float)z*scale);
            void Shape(double x,double z,double w,double d,int tint,float alpha=1)
                => ui.Rect(Box.At(Spot(x,z),(float)w*scale,(float)d*scale),tint,alpha);
            if(!room.boat)
            {
                Shape(-35,26,34,26,0xa66634);
                Shape(-35,26,32,24,0xe89c4d);
                Shape(-33,26,18,16,0x067579);
                Shape(-47,26,4,19,0x6a3540);
                Shape(-25,0,24,17,0xaa6437);
                Shape(-25,0,22,15,0x36538a);
                Shape(-34,-3.6,3,6,0xffdb9c);
                Shape(-34,3.6,3,6,0xffdb9c);
                foreach(var o in trial.track.obstacles)
                    if(o.kind!="room") Shape(o.x,o.z,o.w,o.d,0xd18c52,.9f);
            }
            Shape(25,0,36.8,11.36,0xf6d1a3);
            Shape(25,0,36,10.56,0x148db1);
            if(room.boat)
                for(int x=8;x<43;x+=2) for(int i=-1;i<=1;i+=2)
                    Shape(x,i*1.56,1,.11,0x77edff,.79f);
            void Marker(V v,int id)
            {
                var p=Spot(v.x,v.z);
                if(aim==id) ui.Face(Box.At(p,36,36),"ui-ring-round");
                ui.Icon(p.x,p.y,id<0?"flag":"star",id<0?34:27,shade:true);
                ui.Register(Box.At(p,40,40),Cmd.Target,id);
            }
            for(int i=0;i<trial.stars.Length;i++) if(!trial.stars[i]) Marker(trial.track.stars[i],i);
            Marker(room.goal,-2);
            var you=Spot(trial.pilot.x,trial.pilot.z);
            you=new Point(Clamp(you.x,board.x+16,board.Right-16),Clamp(you.y,board.y+16,board.Bottom-16));
            float turn=-(float)(trial.helm.heading*180/PI);
            ui.Face(Box.At(you,25,25),"ui-disc",tint:0x042733);
            ui.Pic(Box.At(you,21,21),"ic-right",0x99faff,turn:turn);
            var best=save.Record(room.Id);
            string record=best!=null?"   ·   Рекорд "+best.stars+" / "+trial.stars.Length:"";
            Paragraph("Собрано "+trial.collected+" / "+trial.stars.Length+"   ·   "+Seconds(trial.time)+record,15,Blue);
            var controls=Row(47,15);
            ui.Button(controls.Part(0,2,10),Cmd.Target,"К звезде","star",Amber,-1,15);
            ui.Button(controls.Part(1,2,10),Cmd.Target,"К флагу","flag",Green,-2,15);
            Primary(Cmd.Resume,"Продолжить","ic-play");
            for(int i=0;i<trial.stars.Length;i++)
            {
                if(trial.stars[i]) continue;
                V v=trial.track.stars[i];
                string description="До цели "+Round(V.Hypot(trial.pilot.x-v.x,trial.pilot.z-v.z))+" кл.";
                if(room.air) description+=" · высота "+Number(v.y);
                Link(Cmd.Target,"Звезда "+(i+1),description,"star",i,aim==i);
            }
            return "Карта комнаты";
        }
    }
}
