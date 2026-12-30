using System;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        void DrawDrive()
        {
            float y=ui.top;
            ui.Button(new Box(13,y,48,48),Cmd.ToBench,icon:"ic-hammer");
            ui.Button(new Box(329,y,48,48),Cmd.Pause,icon:"ic-pause");
            if(Free) FreeControls();
            else
            {
                var plate=Box.At(195,y+24,134,48);
                ui.Face(plate,Plate);
                for(int i=0;i<3;i++) ui.Icon(195+(i-1)*35,y+24,"star",29,trial.stars[i]?White:0x322c34,shade:true);
                ui.Bar(new Box(27,y+61,336,9),trial.progress);
                ui.Icon(356,y+61,"flag",29,shade:true);
                ui.Button(new Box(332,y+85,43,41),Cmd.View,icon:"ic-camera");
                var cue=Near();
                Callout(Guide(cue),y+105);
                float bottom=ui.bottom-6;
                ui.Button(new Box(17,bottom-64,112,64),Cmd.Steer,icon:"ic-left",face:Green,n:-1,iconSize:48);
                ui.Button(new Box(261,bottom-64,112,64),Cmd.Steer,icon:"ic-right",face:Green,n:1,iconSize:48);
                ui.Face(Box.At(195,bottom-32,81,28),"ui-rail");
                for(int k=-1;k<=1;k++) ui.Face(Box.At(195+k*22,bottom-32,14,14),"ui-disc",tint:k==trial.lane?0xffea65:0x9d8165);
                Actions(new Box(13,bottom-155,364,78),cue);
            }
            if(trial.status==Result.Won && !D.low) Confetti();
            if(!D.low && now-lastPrize<.75f) CollectEffect();
        }

        string Guide(Cue cue)
        {
            var s=trial;
            if(intro>.09f) return Level.name;
            if(!s.Active) return s.status==Result.Won?"Финиш!":"";
            if(s.capsule!=null) return "";
            double x=s.pilot.x;
            if(s.lifting && s.pilot.y>s.track.Surface(x)+2.52)
                foreach(var o in s.track.obstacles)
                    if(o.kind=="roof" && o.x>x && o.x-x<20.5) return "Отпусти подъём!";
            if(cue!=null)
            {
                if(cue.x-x>1.43) return "Приготовься…";
                return cue.action switch
                {
                    Part.Eject=>"Запускай!", Part.Spring=>"Прыгай!", Part.Rocket=>"Ускоряйся!", Part.Rotor=>"Вверх!",
                    Part.Piston=>s.extending?"Втяни!":"Выдвини!", Part.Hinge=>s.folding?"Разверни!":"Сложи!",
                    Part.Latch=>s.staged?"Сброс "+s.nextRelease+"!":"Сбрасывай!", _=>""
                };
            }
            if(s.wet && s.immersed<.03 && s.Has(Part.Screw) && s.speed<.24 && s.time>.9) return "Погрузи гребной винт";
            if(s.time>1.7 && Abs(s.speed)<.16) return "Попробуй другую сборку";
            if(s.Has(Part.Rotor) && s.time<3.8) return "Удерживай кнопку подъёма";
            var segments=s.track.segments;
            int k=Clamp((int)Floor((x-Track.Begin+6.84)/Track.Step),0,segments.Length-1);
            var seg=segments[k];
            double d=k*Track.Step+Track.Begin+8-x;
            if(d>1.8 && d<14.76)
            {
                if(seg.type=="left" && s.lane!=-1) return "Держись слева";
                if(seg.type=="right" && s.lane!=1) return "Держись справа";
                if(seg.type=="slalom" && s.lane==0) return "Объедь стопку книг";
                if(seg.type=="narrow" && s.lane!=0) return "По центру";
                if(seg.type=="buoys" && s.lane!=seg.lane) return seg.lane==0?"Буйки по бокам":seg.lane<0?"К левому буйку":"К правому буйку";
            }
            if(lab!=null) return lab.Reading();
            if(work.campaignIndex==0 && s.time<3.26) return "Стрелки меняют полосу";
            return "";
        }

        void Callout(string text,float y)
        {
            if(string.IsNullOrEmpty(text)) return;
            bool accent=text.EndsWith("!",StringComparison.Ordinal);
            var b=Box.At(195,y,Min(261,Typography.Width(text,16)+36),38);
            ui.Face(b,accent?Go:Toast);
            ui.Text(b.Inset(10),text,16,Milk,shade:true);
        }

        void FreeControls()
        {
            var s=trial;
            float y=ui.top;
            var count=Box.At(195,y+25,142,49);
            ui.Face(count,Plate);
            ui.Icon(153,count.MidY,"ic-track",24,Milk);
            ui.Icon(185,count.MidY,"star",33,shade:true);
            ui.Text(new Box(205,y,50,50),s.collected+" / "+s.stars.Length,17,Milk);
            ui.Register(count,Cmd.RoomMap);
            ui.Button(new Box(13,y+72,43,42),Cmd.Respawn,icon:"ic-reset");
            ui.Button(new Box(334,y+72,43,42),Cmd.View,icon:"ic-camera");
            bool air=trial.helm.info.air;
            if(target.HasValue)
            {
                var v=target.Value-s.pilot;
                double direction=Atan2(v.z,v.x)-s.helm.heading;
                double distance=V.Hypot(v.x,v.z);
                var b=Box.At(195,y+93,226,43);
                ui.Face(b,Toast);
                ui.Pic(Box.At(b.x+24,b.MidY,27,27),"ic-up",Honey,turn:(float)(-direction*180/PI));
                string altitude=air && Abs(v.y)>1.4?(v.y>0?" · выше ":" · ниже ")+Ceiling(Abs(v.y)):"";
                ui.Text(new Box(b.x+41,b.y,174,b.h),(aim<0?"Финиш":"Звезда")+" · "+Ceiling(distance)+" кл."+altitude,15,Milk);
                ui.Register(b,Cmd.Target,aim<0?-1:-2);
                string info=intro>.09f?trial.helm.info.Title:!s.Active?s.status==Result.Won?"Финиш!":"":
                    air && Abs(v.y)>3.4?(v.y>0?"Поднимись на ":"Снизься на ")+Ceiling(Abs(v.y))+" кл.":
                    s.time<3.1?"Тяни джойстик для движения":s.wet && Abs(s.speed)<.2 && s.immersed<.05?"Попробуй гребной винт":"";
                Callout(info,y+148);
            }
            float bottom=ui.bottom-14;
            var baseBox=Box.At(86,bottom-69,137,137);
            ui.Face(baseBox,"ui-round");
            ui.Register(baseBox.Pad(10),Cmd.Stick);
            ui.Icon(86,baseBox.y+18,"ic-up",21,Milk);
            ui.Icon(86,baseBox.Bottom-18,"ic-down",21,Milk);
            ui.Icon(36,baseBox.MidY,"ic-left",22,Milk);
            ui.Icon(136,baseBox.MidY,"ic-right",22,Milk);
            var knob=baseBox.Center+new Point(stick.x,-stick.y)*41;
            ui.Face(Box.At(knob,45,45),"ui-green");
            ui.Face(Box.At(knob,38,38),"ui-fill");
            var metric=new Box(211,bottom-36,162,36);
            ui.Face(metric,Toast);
            string measure=air?"Высота · "+Number(Round(s.pilot.y,1))+" кл.":
                (s.speed<-.5?"Назад · ":"")+Abs(Round(s.speed))+" кл/с";
            ui.Text(metric.Inset(8),measure,15,Milk);
            Actions(new Box(182,bottom-130,193,78),null);
        }

        public string ActionName(Part type)=>type switch
        {
            Part.Spring=>"Прыжок", Part.Eject=>"Пуск", Part.Rocket=>"Разгон", Part.Rotor=>"Подъём",
            Part.Piston=>trial.extending?"Втянуть":"Выдвинуть", Part.Hinge=>trial.folding?"Развернуть":"Сложить",
            Part.Latch=>trial.staged?"Сброс "+trial.nextRelease:"Сброс", _=>""
        };

        void Actions(Box row,Cue cue)
        {
            if(trial.capsule!=null) return;
            bool descend=Free && trial.Has(Part.Rotor);
            int total=descend?1:0;
            foreach(var p in trial.actions) if(trial.Has(p)) total++;
            if(total==0) return;
            int columns=Free?3:5;
            if(total==6 && !Free) columns=3;
            if(total==7 && !Free) columns=4;
            int rows=(total+columns-1)/columns;
            int index=0;
            void ActionPad(Part action,bool down)
            {
                int r=index/columns;
                int count=Min(total-r*columns,columns);
                float width=Min(86,(row.w-(count-1)*6)/count);
                float x=(Free?row.Right-(width+6)*count/2+3:row.MidX)+(index%columns-(count-1)*.5f)*(width+6);
                float height=rows==1?77:62;
                var b=Box.At(x,row.Bottom-height/2-(rows-r-1)*(height+7),width,height);
                int n=(int)action;
                bool hot=!down && cue?.action==action && cue.x-trial.pilot.x<=1.43;
                bool on=action==Part.Rotor && (down?trial.helm.descending:trial.lifting);
                ui.Face(b,hot?Go:on?Green:Plate);
                ui.Icon(x,b.MidY-9,down?"ic-down":data[action].id,Min(width*.78f,height*.62f),down?Honey:White,shade:true);
                ui.Text(new Box(b.x+3,b.Bottom-26,b.w-6,21),down?"Снижение":ActionName(action),13,Milk,shade:true);
                if(!down && trial.Cooldown(action)>0)
                    ui.Bar(new Box(b.x+9,b.Bottom-9,b.w-18,5),1-trial.Cooldown(action));
                ui.Register(b,down?Cmd.Descend:Cmd.Power,n);
                index++;
            }
            foreach(var action in trial.actions) if(trial.Has(action)) ActionPad(action,false);
            if(descend) ActionPad(Part.Rotor,true);
        }
        void CollectEffect()
        {
            float u=(now-lastPrize)/.75f;
            Point start=stage.World(trial.track.stars[lastStar],out bool ahead);
            if(!ahead) start=new Point(195,ui.height*.46f);
            var end=new Point(Free?181:160+35*lastStar,ui.top+24);
            Point at=start+(end-start)*(1-(1-u)*(1-u));
            ui.Pic(Box.At(at,34,34),"star",opacity:1-u*u,turn:u*235,shade:true);
            for(int i=0;i<8;i++)
            {
                float a=i*.7854f+u;
                var spot=start+new Point(MathF.Cos(a),MathF.Sin(a))*u*94;
                ui.Pic(Box.At(spot,14,14),"star",opacity:1-u,turn:i*74+u*130);
            }
        }

        void Confetti()
        {
            if(finish>2.15f) return;
            for(int i=0;i<39;i++)
            {
                float t=finish-i*.013f;
                if(t<0) continue;
                float x=(i%2==0?0:390)+(i%2==0?1:-1)*t*(63+(i*137)%260);
                float y=ui.height*(.79f-t*(1.9f+(i*177%88)*.007f)+1.85f*t*t);
                ui.Pic(Box.At(x,y,7,12),"ui-disc",i%3==0?0x33dbc5:i%3==1?Honey:0xfa5830,turn:t*536+i*34);
            }
        }

        void Slider(float y,Cmd id,double value)
        {
            var b=new Box(21,y-20,348,40);
            ui.Bar(new Box(21,y-4,348,8),value);
            ui.Register(b,id);
            if(id==Cmd.Seek)
            {
                foreach(var e in tape.moments)
                {
                    float x=21+348*(float)(e.time/tape.End);
                    if(e.signal==Signal.Star) ui.Icon(x,y,"star",17,shade:true);
                    else ui.Face(Box.At(x,y,5,5),"ui-disc",tint:Honey);
                }
            }
            ui.Face(Box.At(21+(float)value*348,y,26,26),"ui-amber");
        }

        string TileName(double distance)
        {
            var segments=trial.track.segments;
            int k=Clamp((int)Floor((distance-Track.Begin)/Track.Step),0,segments.Length-1);
            return (k+1)+" / "+segments.Length+" · "+data.items[segments[k].type].name;
        }

        void DrawPreview()
        {
            float y=ui.top;
            ui.Button(new Box(13,y,48,48),Cmd.ToBench,icon:"ic-previous");
            ui.Button(new Box(329,y,48,48),Cmd.Map,icon:overview?"ic-camera":"ic-track");
            Title("Маршрут",Cmd.Map,line:overview?"Вся трасса":"Вблизи");
            Message(overview?"Вращай комнату пальцем":"Веди по шкале вдоль трассы",Cmd.Map,"ic-inspect");
            float bottom=ui.bottom;
            if(overview)
            {
                double h=Max(0,trial.track.Surface(cursor));
                Point pt=stage.World(new V(cursor,h+1),out bool visible);
                if(visible)
                {
                    ui.Face(Box.At(pt,24,24),"ui-count");
                    ui.Icon(pt.x,pt.y,"ic-down",17,Honey);
                }
            }
            var b=new Box(15,bottom-173,204,41);
            ui.Button(b,Cmd.Map,TileName(cursor),overview?"ic-camera":"ic-track",Toast,size:14);
            ui.Button(new Box(226,b.y,149,41),Cmd.Room,"По комнате","ic-move",Green,size:14);
            var jumps=new Box(41,bottom-123,308,34);
            for(int i=0;i<5;i++)
            {
                var cell=jumps.Part(i,5,9);
                ui.Button(cell,Cmd.JumpPreview,i>0 && i<4?i.ToString():null,i==0?"ic-hammer":i==4?"flag":"star",
                    Slim,i==0?3:i-1==3?-1:i-1,14,iconSize:23);
            }
            Slider(bottom-70,Cmd.Scan,cursor/trial.track.finish);
            ui.Button(new Box(14,bottom-46,168,45),Cmd.ToBench,"К сборке","ic-hammer",Green);
            ui.Button(new Box(192,bottom-46,184,45),Cmd.Start,"В путь","ic-play",Go);
        }

        static string EventName(Signal signal,int value)=>signal switch
        {
            Signal.Star=>"Звезда", Signal.Land=>"Касание", Signal.Boost=>"Ракета", Signal.Launch=>"Прыжок",
            Signal.Toss=>"Катапульта", Signal.Detach=>"Сброс", Signal.Smash=>"Удар", Signal.Extend=>(Part)value==Part.Hinge?"Шарнир":"Поршень",
            _=>""
        };
        void DrawReplay()
        {
            float y=ui.top;
            ui.Button(new Box(13,y,48,48),Cmd.Result,icon:"ic-left");
            ui.Button(new Box(329,y,48,48),Cmd.View,icon:"ic-camera");
            Title("Разбор заезда",Cmd.Result,line:Number(Round(seek,1))+" / "+Number(Round(tape.End,1))+" с",width:173);
            string label="";
            foreach(var e in tape.moments) if(e.time<=seek+.01 && seek-e.time<.72) label=EventName(e.signal,e.index);
            if(judge?.part!=null && Abs(seek-tape.Focus)<.24) label=judge.title;
            if(label!="") Callout(label,y+98);
            float bottom=ui.bottom;
            ui.Text(new Box(16,bottom-157,358,26),TileName(picture.pilot.x),18,Milk,true,shade:true);
            ui.Text(new Box(16,bottom-132,358,24),Number(Round(picture.speed,1))+" кл/с · Высота пилота "+Number(Round(picture.pilot.y,1))+" кл.",14,Milk,shade:true);
            Slider(bottom-83,Cmd.Seek,seek/Max(.01,tape.End));
            float row=bottom-53;
            ui.Button(new Box(14,row,53,49),Cmd.Event,icon:"ic-previous",n:-1);
            ui.Button(new Box(79,row,72,49),Cmd.Play,icon:playing?"ic-pause":"ic-play",face:Go);
            ui.Button(new Box(164,row,53,49),Cmd.Event,icon:"ic-next",n:1);
            ui.Button(new Box(229,row,81,49),Cmd.Speed,Number(speeds[speedIndex])+"×",face:Green,size:19);
            ui.Button(new Box(322,row,54,49),Cmd.ToBench,icon:"ic-hammer");
        }
    }
}
