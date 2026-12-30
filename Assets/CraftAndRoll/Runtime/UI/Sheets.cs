using System;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    // All sheets use the same flow layout. Content coordinates are local to
    // the paper, so a short phone scrolls without shrinking the touch targets.
    sealed partial class Session
    {
        float line;
        Box Row(float h,float gap=12)
        {
            var b=new Box(38,line,314,h);
            line+=h+gap;
            return b;
        }

        void Paragraph(string message,int size=15,int color=Ink,bool serif=false,Align align=Align.Center,float gap=12)
        {
            if(string.IsNullOrEmpty(message)) return;
            string text=Typography.Wrap(message,310,size,serif);
            float h=Typography.Lines(text)*(size*1.27f)+3;
            ui.Text(Row(h,gap),text,size,color,serif,align);
        }
        void Subhead(string text) => Paragraph(text,18,Ink,true,Align.Left,8);
        void Primary(Cmd cmd,string label,string icon=null,int n=0,bool enabled=true,string face=Go)
            => ui.Button(Row(48,15),cmd,label,icon,face,n,16,enabled);
        void Dual(Cmd a,string titleA,Cmd b,string titleB,string iconA=null,string iconB=null,string face=Green,int value=0)
        {
            var row=Row(47,15);
            ui.Button(row.Part(0,2,10),a,titleA,iconA,Amber,size:15);
            ui.Button(row.Part(1,2,10),b,titleB,iconB,face,value,15);
        }

        Box Link(Cmd id,string title,string hint,string icon,int arg=0,bool special=false,string value=null,bool disabled=false)
        {
            float right=value==null?34:73;
            float left=icon==null?15:55;
            float w=314-left-right;
            string lines=Typography.Wrap(hint,w-2,14);
            float h=string.IsNullOrEmpty(lines)?49:Max(56,36+18*Typography.Lines(lines));
            var b=Row(h,12);
            bool pressed=ui.Down(id,arg);
            int tint=disabled?0xd4bb9f:pressed?0xffdc9e:White;
            ui.Face(b,special?Gold:Entry,tint:tint);
            if(icon!=null)
            {
                bool mono=icon.StartsWith("ic-",StringComparison.Ordinal);
                ui.Icon(b.x+28,b.MidY,icon,mono?25:38,mono?0x09656a:White,disabled?.68f:1,!mono);
            }
            ui.Text(new Box(b.x+left,b.y+(lines.Length==0?0:5),w,lines.Length==0?h:23),title,16,special?Blue:Ink,align:Align.Left);
            if(lines.Length>0) ui.Text(new Box(b.x+left,b.y+27,w,b.h-32),lines,14,Cocoa,align:Align.Left);
            if(value!=null) ui.Text(new Box(b.Right-right,b.y,46,h),value,14,Blue);
            ui.Icon(b.Right-19,b.MidY,disabled?"ic-lock":"ic-next",19,disabled?Cocoa:0x09656a);
            ui.Register(b,id,arg);
            return b;
        }

        void DrawSheet()
        {
            ui.Block();
            ui.Rect(new Box(0,0,390,ui.height),0x0b081b,.64f);
            ui.Scroll();
            line=8;
            string name;
            switch(sheet)
            {
                case Sheet.Menu: name=MenuPage(); break;
                case Sheet.Settings: name=SettingsPage(); break;
                case Sheet.Help: name=HelpPage(); break;
                case Sheet.Levels: name=LevelsPage(); break;
                case Sheet.Plans: name=PlansPage(); break;
                case Sheet.Plan: name=PlanPage(); break;
                case Sheet.Lab: name=LabPage(); break;
                case Sheet.Problem: case Sheet.Archive: name=ProblemPage(); break;
                case Sheet.Tip: case Sheet.Part: case Sheet.Edit: case Sheet.Balance:
                case Sheet.Reset: case Sheet.Remove: case Sheet.Swap: case Sheet.Drawer: case Sheet.Mounted:
                    name=EditingPage(); break;
                case Sheet.Sandbox: case Sheet.Stock: case Sheet.StockItem: case Sheet.Track:
                case Sheet.Tile: case Sheet.Transfer: case Sheet.Source:
                    name=SandboxPage(); break;
                case Sheet.Pause: case Sheet.Result: case Sheet.Debrief: case Sheet.Room: case Sheet.Map:
                    name=RacePage(); break;
                default: name=ShopPage(); break;
            }
            float w=358,h=Min(ui.usable-54,line+48);
            var b=Box.At(195,ui.top+ui.usable*.5f+11,w,h);
            ui.dialog=b;
            ui.window=new Box(26,b.y+35,338,h-48);
            ui.range=Max(0,line-ui.window.h);
            ui.scroll=Clamp(ui.scroll,0,ui.range);
            ui.Base();
            ui.Face(b,"ui-sheet");
            ui.Front();
            var title=Box.At(195,b.y+3,Clamp(Typography.Width(name,20,true)+52,202,261),47);
            ui.Face(title,Plate);
            ui.Text(title.Inset(12),name,20,Milk,true,shade:true);
            if(!AdActive) ui.Button(Box.At(b.Right-17,b.y+4,44,44),Cmd.Back,icon:"ic-close");
            if(ui.range>0)
            {
                var clip=ui.window;
                float height=Max(26,clip.h*clip.h/line);
                var thumb=new Box(clip.Right-4,clip.y+(clip.h-height)*ui.scroll/ui.range,4,height);
                ui.Rect(thumb,0xa35f38,.65f);
            }
        }

        string MenuPage()
        {
            var row=Row(49,14);
            var stars=new Box(row.x,row.y,127,row.h);
            ui.Face(stars,Paper);
            ui.Pair(stars,save.Stars+" / 192","star",16,Ink,iconSize:29);
            ui.Register(stars,Cmd.Levels);
            var gems=new Box(239,row.y,113,row.h);
            ui.Face(gems,Paper); ui.Pair(gems,D.crystals+"  +","gem",17,Ink,iconSize:26);
            ui.Register(gems,Cmd.Shop);
            Primary(Cmd.Close,"К сборке","ic-hammer");
            Link(Cmd.Levels,"Уровни","Пройдено "+save.Unlocked+" из 64","ic-levels");
            Link(Cmd.Plans,"Чертежи","Машины для опытов","ic-plans");
            Link(Cmd.Room,"По комнате","Свободная езда на этой машине","ic-move");
            Link(Cmd.Sandbox,"Песочница","Своя машина и трасса","ic-sandbox");
            Link(Cmd.Lab,"Опыты","Одна трасса, три решения","ic-bulb",special:true,value:TotalStamps()+" / 9");
            Link(Cmd.Pilot,"Форма пилота",data.uniforms[D.uniform].name+" · "+data.uniforms.Count(s=>s.stars<=save.Stars)+" из 6","style-"+D.uniform);
            Link(Cmd.Help,"Как собирать",null,"ic-bulb");
            Link(Cmd.Shop,"Магазин","Кристаллы и отключение рекламы","ic-video");
            Link(Cmd.Settings,"Настройки","Звук, музыка и графика","ic-gear");
            return "Мастерская";
        }
        string SettingsPage()
        {
            void Toggle(string name,string icon,int index,bool on)
            {
                var b=Row(56);
                ui.Face(b,Entry);
                ui.Icon(b.x+24,b.MidY,icon,25,Blue);
                ui.Text(new Box(b.x+47,b.y,186,56),name,16,Ink,align:Align.Left);
                ui.Face(Box.At(b.Right-42,b.MidY,58,32),on?Green:Paper);
                ui.Face(Box.At(b.Right-(on?29:55),b.MidY,25,25),Amber);
                if(on) ui.Icon(b.Right-29,b.MidY,"ic-check",18,Blue);
                ui.Register(b,Cmd.Option,index);
            }
            Toggle("Звуки","ic-sound",0,D.sound);
            Toggle("Музыка","ic-music",1,D.music);
            Toggle("Вибрация","ic-phone",2,D.haptics);
            Toggle("Экономия заряда","ic-gear",3,D.low);
            Paragraph("В режиме экономии ограничивается частота кадров и отключаются динамические тени.",14,Cocoa);
            Paragraph("Прогресс сохраняется на этом устройстве.",14);
            if(host.Live) Primary(Cmd.Privacy,"Настройки рекламы","ic-info",face:Green);
            return "Настройки";
        }
        string HelpPage()
        {
            Subhead("Как довезти Кубика");
            Paragraph("До флага должен добраться сам пилот. Дай ему надёжную опору и тягу. Звёзды можно собирать по дороге или вернуться за ними позже.");
            Subhead("На верстаке");
            Paragraph("Выбери деталь и коснись плюса. Можно перетащить её прямо из ящика. Удерживай значок, чтобы прочитать описание.");
            Paragraph("Поверни машину одним пальцем. Двумя пальцами увеличивай и сдвигай. Для дальних креплений меняй слой стрелками. «×2» повторяет установку на другом борту.");
            Paragraph("Коснись блока, чтобы изменить привод, повернуть механизм или снять его. Шестерёнка открывает перенос и копирование ветки. Удержи блок, чтобы найти его на схеме.");
            Subhead("В пути");
            Paragraph("На трассе машина разгоняется сама. Меняй полосу стрелками или смахиванием. У отметки нажми кнопку механизма. Чтобы подняться на роторах, удерживай «Подъём».");
            Paragraph("В комнате двигай джойстик вперёд или назад и отклоняй вбок для поворота. Коснись звёзд, чтобы выбрать цель.");
            Primary(Cmd.Back,"Понятно","ic-check",face:Green);
            return "Как собирать";
        }

        string LevelsPage()
        {
            int start=chapter*8;
            var row=Row(45,15);
            ui.Button(new Box(row.x,row.y,46,row.h),Cmd.Chapter,icon:"ic-previous",n:chapter-1,enabled:chapter>0);
            ui.Button(new Box(row.Right-46,row.y,46,row.h),Cmd.Chapter,icon:"ic-next",n:chapter+1,enabled:chapter<7);
            ui.Text(new Box(91,row.y,208,20),"Глава "+(chapter+1)+" / 8",14,Cocoa);
            ui.Text(new Box(91,row.y+19,208,27),data.campaign[start].label,17,Ink,true);
            for(int i=start;i<start+8;i++)
            {
                bool locked=i>save.Unlocked;
                var b=Row(53,10);
                ui.Face(b,i==D.current?Gold:Entry,tint:locked?0xeed4b9:White);
                ui.Face(Box.At(b.x+27,b.MidY,36,35),locked?Paper:Plate);
                if(locked) ui.Icon(b.x+27,b.MidY,"ic-lock",18,Cocoa);
                else ui.Text(Box.At(b.x+27,b.MidY,30,30),(i+1).ToString(),15,Milk);
                ui.Text(new Box(b.x+54,b.y,166,b.h),data.campaign[i].name,16,Ink,align:Align.Left);
                if(!locked) ui.Stars(b.Right-48,b.MidY,LevelStars(i),20);
                else ui.Text(new Box(b.Right-83,b.y,68,b.h),"Ур. "+(i+1),14,Cocoa,align:Align.Right);
                ui.Register(b,Cmd.Level,i);
            }
            Paragraph("Для следующего уровня достаточно доставить пилота.",14,Cocoa);
            return "Уровни";
        }
        string PlansPage()
        {
            Paragraph("Выбери машину, переделай её или сразу отправь на испытание.");
            Link(Cmd.Lab,"Опыты","Одна трасса, три решения","ic-bulb",special:true,value:TotalStamps()+" / 9");
            Box row=default;
            for(int i=0;i<data.plans.Length;i++)
            {
                if(i%2==0) row=Row(140,9);
                var b=row.Part(i%2,2);
                var level=data.plans[i];
                ui.Face(b,"ui-card",tint:ui.Down(Cmd.Plan,i)?0xd8c298:White);
                ui.Pic(new Box(b.x+5,b.y+2,b.w-10,94),"plan-"+level.slug,shade:true);
                ui.Text(new Box(b.x+7,b.y+94,b.w-14,21),level.name,16,Milk,true,shade:true);
                ui.Text(new Box(b.x+7,b.y+114,b.w-14,20),level.label,13,Honey,shade:true);
                var best=save.Record(level.slug);
                if(best!=null) ui.Stars(b.Right-29,b.y+13,best.stars,11);
                ui.Register(b,Cmd.Plan,i);
            }
            Paragraph("У каждого чертежа свой набор деталей. Переделки хранятся отдельно от уровней и песочницы.",14,Cocoa);
            return "Чертежи";
        }
        string PlanPage()
        {
            var l=data.plans[planIndex];
            var b=Row(169);
            ui.Face(b,"ui-card");
            ui.Pic(Box.At(b.MidX,b.MidY-11,226,144),"plan-"+l.slug,shade:true);
            ui.Text(new Box(b.x,b.Bottom-29,b.w,23),l.label+" · "+l.start.Length+" дет.",16,Milk,shade:true);
            Paragraph(l.hint);
            var record=save.Record(l.slug);
            if(record!=null) Paragraph("Рекорд · "+record.stars+" / 3 · "+Seconds(record.time),14,Blue);
            Primary(Cmd.UsePlan,"На верстак","ic-hammer");
            Primary(Cmd.Lesson,"Собрать по шагам","ic-plans",face:Green);
            Primary(Cmd.UsePlan,"Сразу в путь","ic-play",1,face:Amber);
            if(D.drafts.Exists(d=>d.id==l.slug)) Paragraph("На верстаке откроется твоя версия. Исходная доступна по кнопке сброса.",14,Cocoa);
            return l.name;
        }
        string LabPage()
        {
            Paragraph("Пройди каждую трассу тремя способами. На машину можно взять до 10 деталей из всех 24 видов.");
            for(int i=0;i<data.lab.Length;i++)
            {
                var l=data.lab[i];
                var b=Row(126);
                ui.Face(b,Entry);
                ui.Text(new Box(b.x+14,b.y+7,230,26),l.name,18,Ink,true,Align.Left);
                ui.Text(new Box(b.Right-62,b.y+8,49,26),Stamps(l)+" / 3",15,Blue);
                for(int j=0;j<3;j++)
                {
                    float x=b.x+39+j*65;
                    var g=l.goals[j];
                    ui.Face(Box.At(x,b.MidY,52,51),save.Record(g.id)==null?Amber:Green);
                    ui.Icon(x,b.MidY,g.icon,46,shade:true);
                    if(save.Record(g.id)!=null) ui.Icon(x+16,b.MidY+16,"ic-check",18,Milk,shade:true);
                }
                ui.Text(new Box(b.x+15,b.Bottom-31,b.w-30,23),l.label,15,Cocoa,align:Align.Left);
                ui.Icon(b.Right-24,b.MidY,"ic-next",23,Blue);
                ui.Register(b,Cmd.Problem,i);
            }
            Paragraph("У каждого решения свой рекорд и чертёж. Детали выдаются на время опыта.",14,Cocoa);
            Primary(Cmd.Plans,"Чертежи","ic-plans",face:Amber);
            return "Опыты";
        }
        string ProblemPage()
        {
            var l=data.lab[labIndex];
            Paragraph(l.label,17,Ink,true);
            Paragraph(l.hint);
            for(int i=0;i<l.goals.Length;i++)
            {
                var g=l.goals[i];
                var record=save.Record(g.id);
                var note=Typography.Wrap(g.rule,282,14);
                var b=Row(63+Typography.Lines(note)*18+(record!=null?52:0));
                ui.Face(b,record!=null?Gold:Entry);
                ui.Icon(b.x+26,b.y+26,g.icon,39,shade:true);
                ui.Text(new Box(b.x+54,b.y+9,181,31),g.name,16,Ink,align:Align.Left);
                if(record!=null) ui.Stars(b.Right-41,b.y+24,record.stars,16);
                ui.Text(new Box(b.x+13,b.y+48,288,Typography.Lines(note)*18),note,14,Cocoa,align:Align.Left);
                if(record!=null) ui.Button(new Box(b.x+11,b.Bottom-54,b.w-22,41),Cmd.RestoreBadge,
                    "Вернуть · "+record.pieces.Length+" дет. · "+Seconds(record.time),"ic-hammer",Green,i,14);
            }
            Primary(Cmd.UseLab,"На верстак","ic-hammer");
            return l.name;
        }
    }
}
