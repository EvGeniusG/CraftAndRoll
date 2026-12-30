using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace CraftAndRoll
{
    sealed partial class Session
    {
        sealed class Fitting
        {
            public Piece[] model;
            public Part kind;
            public Assembly.Batch batch;
            public Balance stats;
        }
        readonly List<Fitting> choices=new List<Fitting>();
        int fitting,lessonStep,section,pin,diagramLayer;
        bool before;
        Part details;
        Piece lastTap;
        Piece[] teaching;
        public Piece[] Pending => mode==Mode.Lesson && lessonStep<Level.lessons.Length ? Level.lessons[lessonStep].parts : Array.Empty<Piece>();
        int LastPage => Max(0,(Level.order.Length-1)/4);

        void PageTo(Part type)
        {
            TrayPage=Max(0,Array.IndexOf(Level.order,type))/4;
        }
        void Select(Part type,bool toggle)
        {
            test=null; showingBalance=false;
            if(toggle && work.selected==type && !Tutorial) { work.Clear(); return; }
            PageTo(type);
            if(work.Available(type)<1)
            {
                details=type; Open(Sheet.Part); return;
            }
            if(work.car.Length>=Level.Limit)
            {
                Tell("Достигнут предел деталей. Сними один из блоков."); return;
            }
            if(!work.Select(type)) Tell(type.IsAxle()?"Освободи место снизу или удлини раму.":"Для этой детали пока нет креплений.");
        }
        void Reveal(Piece p)
        {
            test=null; showingBalance=false;
            work.Inspect(p);
            if(p!=null) PageTo(p.type);
        }
        void Place(Piece p)
        {
            if(p==null || !ValidSocket(p)) return;
            if(work.mirror && !work.Moving && p.z!=0 && !work.Pair(p))
            {
                Tell("Не хватает пары или места на другом борту. Отключи «×2»."); return;
            }
            if(!work.Mount(p)) { Tell("Для этого крепления не хватает места."); return; }
            stage.Place(p,now); Buzz(); Sound("place");
            if(work.First && work.Ready=="") Tell("Передняя ось на месте!");
        }

        void LessonStep()
        {
            teaching=Level.lessons.Take(lessonStep).SelectMany(s=>s.parts).ToArray();
            preview=teaching.Concat(Pending).ToArray();
        }
        void Installed(Piece p=null)
        {
            if(work.car.Length==0) { Tell("На машине пока нет деталей"); return; }
            pin=Max(0,Array.IndexOf(work.car,p??work.focus));
            diagramLayer=work.car[pin].z;
            Open(Sheet.Mounted);
        }
        void StepPin(int delta)
        {
            var pieces=work.car.Where(p=>p.z==diagramLayer).OrderBy(p=>p.x).ThenByDescending(p=>p.y).ToList();
            if(pieces.Count==0) return;
            int index=pieces.IndexOf(work.car[pin]);
            pin=Array.IndexOf(work.car,pieces[(index+delta+pieces.Count)%pieces.Count]);
            ui.scroll=0;
        }
        void FindFits()
        {
            choices.Clear();
            if(work.focus==null || work.focus.locked) return;
            foreach(var kind in Level.order)
            {
                foreach(var batch in new[]{Assembly.Batch.Single,Assembly.Batch.Pair,Assembly.Batch.All})
                {
                    var design=Assembly.Refit(work.car,Level,work.focus,kind,batch);
                    if(design==null) continue;
                    bool duplicate=choices.Any(c=>c.kind==kind && c.model.Count(p=>p.type==kind)==design.Count(p=>p.type==kind));
                    if(!duplicate) choices.Add(new Fitting {kind=kind,batch=batch,model=design,stats=new Balance(data,design)});
                }
            }
        }

        bool Edit(Cmd cmd,int n)
        {
            var focus=work.focus;
            switch(cmd)
            {
                case Cmd.Tray: Select((Part)n,true); break;
                case Cmd.Page: TrayPage=(n+LastPage+1)%(LastPage+1); break;
                case Cmd.Drawer: section=0; Open(Sheet.Drawer); break;
                case Cmd.Section: section=n; ui.scroll=0; break;
                case Cmd.Pick: Hide(); Select((Part)n,false); break;
                case Cmd.Mount: if(n>=0 && n<work.sockets.Count) Place(work.sockets[n]); break;
                case Cmd.Clear:
                    work.Clear(); test=null; showingBalance=false;
                    if(Tutorial) Select(Part.Wheel,false);
                    break;
                case Cmd.Layer: work.SetLayer(n); break;
                case Cmd.Mirror: work.mirror=!work.mirror; break;
                case Cmd.Undo: case Cmd.Redo:
                    if(work.Undo(cmd==Cmd.Redo)) Sound("undo");
                    break;
                case Cmd.Reset: Open(Sheet.Reset); break;
                case Cmd.Empty: case Cmd.ConfirmReset:
                    Hide(); work.Reset(cmd==Cmd.Empty); Home(); Sound("undo"); break;
                case Cmd.Inspect: Hide(); Home(); Reveal(work.car[n]); break;
                case Cmd.Mounted: Installed(); break;
                case Cmd.Slice:
                    int index=Array.FindIndex(work.car,p=>p.z==n);
                    if(index>=0) { diagramLayer=n; pin=index; ui.scroll=0; }
                    break;
                case Cmd.Pin: pin=n; break;
                case Cmd.PinStep: StepPin(n); break;
                case Cmd.Details: details=(Part)n; Open(Sheet.Part); break;
                case Cmd.Tip:
                    if(focus!=null || work.selected.HasValue)
                    {
                        details=focus?.type??work.selected.Value; Open(Sheet.Part);
                    }
                    else Open(Sheet.Tip);
                    break;
                case Cmd.ToggleDrive: work.Configure(p=>p.drive=!p.drive); Sound("place"); break;
                case Cmd.ToggleSteer: work.Configure(p=>p.steer=!p.steer); Sound("place"); break;
                case Cmd.Rotate: work.Configure(p=>p.dir=(p.dir+1)%p.type.Directions()); break;
                case Cmd.Stage: work.Configure(p=>p.stage=1+p.Stage%3); break;
                case Cmd.Probe:
                    if(focus==null) break;
                    if(focus.type.IsLink() && work.Joints.links.Exists(q=>q.head==focus && q.blocked))
                        Tell("Подвижная часть пуста или упирается в другую ветку.");
                    test=test==focus.type?(Part?)null:focus.type;
                    break;
                case Cmd.Edit: Open(Sheet.Edit); break;
                case Cmd.Move: case Cmd.Copy:
                    Hide(); test=null;
                    if(!work.Move(cmd==Cmd.Copy)) Tell(cmd==Cmd.Copy?"Для копии нужны свободные детали и крепление.":"Ветку сюда не перенести. Проверь соседние крепления.");
                    break;
                case Cmd.Twin:
                    var twin=work.Twin;
                    if(twin!=null) { work.SetLayer(twin.z); Place(twin); }
                    break;
                case Cmd.Remove:
                    if(focus==null || focus.locked) break;
                    if(Assembly.Branch(work.car,focus).Length>1) Open(Sheet.Remove);
                    else { Hide(); work.Remove(); Sound("undo"); }
                    break;
                case Cmd.ConfirmRemove: Hide(); work.Remove(); Sound("undo"); break;
                case Cmd.Swap:
                    FindFits();
                    if(choices.Count==0) Tell("Нет совместимых деталей в запасе.");
                    else Open(Sheet.Swap);
                    break;
                case Cmd.Refit:
                    fitting=n; before=false; Hide(); test=null;
                    mode=Mode.Fitting; preview=choices[fitting].model;
                    break;
                case Cmd.Before:
                    before=!before; preview=before?work.car:choices[fitting].model;
                    break;
                case Cmd.Apply:
                    var model=choices[fitting].model;
                    var part=model[Array.IndexOf(work.car,focus)];
                    if(work.Change(model,part))
                    {
                        ToBench(); stage.Place(part,now); Sound("place"); PageTo(part.type);
                    }
                    break;
                case Cmd.Scale:
                    showingBalance=!showingBalance; test=null;
                    if(showingBalance) work.Clear();
                    break;
                case Cmd.Balance: Open(Sheet.Balance); break;
                case Cmd.Home: Home(); break;
                case Cmd.Lesson:
                    Load(data.plans[planIndex]); lessonStep=0; mode=Mode.Lesson;
                    LessonStep(); break;
                case Cmd.TeachBack: lessonStep=Max(0,lessonStep-1); LessonStep(); break;
                case Cmd.TeachExit: ToBench(); break;
                case Cmd.Teach:
                    if(Pending.Length>0)
                    {
                        stage.Place(Pending[0],now); Buzz(); Sound("place"); lessonStep++; LessonStep();
                    }
                    else { work.Change(teaching); ToBench(); Tell("Машина на верстаке. Изменение можно отменить."); }
                    break;
                default: return false;
            }
            return true;
        }
    }
}
