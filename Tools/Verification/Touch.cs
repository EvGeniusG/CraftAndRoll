using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using CraftAndRoll;

internal static partial class Program
{
    // A small deterministic projection for the input driver. Actual Unity mesh,
    // camera and resource imports are separately checked by the Editor suite.
    sealed class TouchStage:IStage
    {
        public Piece pick;
        public bool helmet;
        public float Unit=>60;
        public void Present(Session game,float dt) {}
        public Point Project(V p) => new Point(195+(float)(p.x*54-p.z*17),340-(float)(p.y*47-p.z*12));
        public Point World(V p,out bool ahead) { ahead=true; return new Point(195,300); }
        public Piece Pick(Point tap,out bool hat) { hat=helmet; return pick; }
        public void Place(Piece p,float now) {}
        public void Greet(float now) {}
    }

    static void CheckPad(Session g)
    {
        foreach(var m in g.ui.marks)
        {
            if(m.sprite!=null && !sprites.Contains(m.sprite)) throw new Exception("Missing sprite "+m.sprite);
            var b=m.box;
            if(!(b.w>=0 && b.h>=0 && float.IsFinite(b.x+b.y+b.h+b.w))) throw new Exception("Bad mark dimensions");
            if(m.text!=null && Typography.Width(m.text,m.size,m.serif)>b.w+3)
                throw new Exception("Text overflow "+g.mode+"/"+g.sheet+": "+m.text+" ("+b.w+" px)");
        }
        foreach(var h in g.ui.hits)
        {
            Box b=h.box;
            if(b.x< -1 || b.Right>391 || !h.scroll && (b.y<0 || b.Bottom>g.ui.height))
                throw new Exception($"Off-screen {g.mode}/{g.sheet} {h.cmd} {b.x} {b.y} {b.Right} {b.Bottom}");
        }
        Check(g.ui.hits.Count>0,"empty screen");
    }

    static Point Button(Session g,Cmd cmd,int? arg=null)
    {
        g.Frame(.001f);
        CheckPad(g);
        var ui=g.ui;
        foreach(var h in ui.hits.ToArray().Reverse())
        {
            if(h.cmd!=cmd || arg!=null && h.n!=arg) continue;
            Point p=h.box.Center;
            if(h.scroll)
            {
                if(p.y<ui.scroll+6 || p.y>ui.scroll+ui.window.h-6)
                {
                    ui.scroll=Math.Clamp(p.y-ui.window.h*.5f,0,ui.range);
                    g.Frame(.001f);
                }
                p=new Point(p.x,p.y+ui.window.y-ui.scroll);
            }
            var hit=ui.HitTest(p);
            if(hit.cmd==cmd && hit.n==h.n) return p;
        }
        throw new Exception($"Unreachable {cmd} {arg} on {g.mode}/{g.sheet}. Controls: "+
            string.Join(", ",ui.hits.Select(h=>h.cmd+"("+h.n+")")));
    }

    static void Tap(Session g,Cmd cmd,int? arg=null)
    {
        Point p=Button(g,cmd,arg);
        g.Down(0,p); g.Up(0,p);
        g.Frame(.016f);
        CheckPad(g);
    }

    static void Mobile()
    {
        DragTests();
        var scene=new TouchStage();
        var state=new Progress(data);
        int writes=0,feedback=0;
        var svc=new Services {persist=()=>{ writes++; return true; },vibrate=_=>feedback++,time=()=>1700000000};
        var g=new Session(state,svc,scene);
        void Click(Cmd id,int? v=null) => Tap(g,id,v);
        void Back() { g.Back(); g.Frame(.016f); CheckPad(g); }
        void For(float t) { for(int i=0;i<t*60;i++) g.Frame(1/60f); }
        g.Resize(844,0,0); g.Frame(0);
        Check(g.work.First && g.ui.hits.Count(h=>h.cmd==Cmd.Mount)==1,"one first-run wheel");
        Click(Cmd.Start); Check(g.trial==null,"cannot run before adding the axle");
        Click(Cmd.Mount);
        Check(g.work.Ready=="" && g.work.car.Length==4,"wheel attached by touch");
        Click(Cmd.Undo); Check(g.work.car.Length==3,"undo tap");
        var tray=Button(g,Cmd.Tray,(int)Part.Wheel);
        var socket=Button(g,Cmd.Mount);
        g.Down(50,tray); g.Move(50,socket); g.Frame(.02f); g.Up(50,socket);
        Check(g.work.car.Length==4 && writes>=3 && feedback>=2,"drag wheel from tray");
        scene.pick=g.work.car.Last();
        Point vehicle=new Point(222,357);
        g.Down(7,vehicle); g.Up(7,vehicle); g.Frame(.02f);
        Check(g.work.focus==scene.pick,"object picking");
        Click(Cmd.ToggleSteer); Check(!g.work.focus.steer,"lock steering");
        Click(Cmd.ToggleDrive); Check(g.work.focus.drive,"motor toggle");
        Click(Cmd.Undo); Click(Cmd.Undo);
        Check(!g.work.car.Last().drive && g.work.car.Last().steer,"wheel control undo");
        scene.pick=g.work.car.Last();
        g.Down(22,vehicle); For(.56f); g.Up(22,vehicle);
        Check(g.sheet==Sheet.Mounted,"long press opens mounted parts");
        Click(Cmd.PinStep,1); Click(Cmd.Inspect); Check(g.work.focus!=null,"select obscured part");
        Click(Cmd.Clear);
        scene.pick=null; scene.helmet=true;
        g.Down(7,vehicle); g.Up(7,vehicle); g.Frame(.016f);
        Check(g.mode==Mode.Outfit,"tap helmet"); scene.helmet=false;
        Click(Cmd.Style,1); Click(Cmd.Wear); Check(g.D.uniform==1,"wear unlocked uniform");
        g.Down(4,new Point(125,217));g.Down(5,new Point(225,217));g.Move(5,new Point(300,234));
        g.Up(4,new Point(125,217));g.Up(5,new Point(300,234));
        Check(g.zoom>1.7 && g.mode==Mode.Build,"pinch, no stray tap");
        Click(Cmd.Home);
        Click(Cmd.Preview);
        Check(g.mode==Mode.Preview && g.overview,"inspect track");
        Click(Cmd.Map); Click(Cmd.JumpPreview,1);
        Check(g.cursor==g.trial.track.stars[1].x,"preview at second star");
        Click(Cmd.Start); For(2);
        Click(Cmd.Pause); double at=g.trial.time; For(.5f); Check(g.trial.time==at,"pause");
        Click(Cmd.Resume);
        For(28);
        Check(g.sheet==Sheet.Result && state.Unlocked==1 && state.Stars==3 && g.D.crystals==21,"campaign touch finish");
        Click(Cmd.Replay); For(.6f); Click(Cmd.View); Click(Cmd.Event,1); Click(Cmd.Speed);
        var time=Button(g,Cmd.Seek); g.Down(33,time); g.Move(33,time+new Point(140,0)); g.Up(33,time+new Point(140,0));
        Check(g.picture.time>=g.tape.End*.88,"scrub");
        Click(Cmd.Result); Click(Cmd.Next);
        Check(g.work.campaignIndex==1 && g.D.crystals==21 && g.D.current==1,"playback is read-only");
        Click(Cmd.Menu); Click(Cmd.Settings);
        Click(Cmd.Option,3); Check(g.D.low,"low power");
        Back(); Click(Cmd.Help); Back(); Click(Cmd.Levels); for(int i=1;i<=7;i++) Click(Cmd.Chapter,i);
        Click(Cmd.Level,63); Check(g.sheet==Sheet.Levels && g.work.campaignIndex==1,"locked campaign level");
        Back(); Click(Cmd.Plans);
        int lessons=0;
        for(int i=0;i<data.plans.Length;i++)
        {
            if(g.sheet==Sheet.None) Click(Cmd.Plans);
            Click(Cmd.Plan,i); Click(Cmd.Lesson);
            Check(g.mode==Mode.Lesson && g.Pending.Length>0,"start lesson");
            Click(Cmd.Teach); Click(Cmd.TeachBack);
            foreach(var step in g.Level.lessons)
            {
                Check(g.Pending.SequenceEqual(step.parts),"guided pieces");
                Click(Cmd.Teach); lessons++;
            }
            Click(Cmd.Teach);
            Check(g.mode==Mode.Build && g.work.car.Length==data.plans[i].start.Length && g.work.CanUndo,"finished build");
            Click(Cmd.Undo);
        }
        Click(Cmd.Plans); Click(Cmd.Lab); Click(Cmd.Problem,1); Click(Cmd.UseLab);
        Click(Cmd.LabRecord); Back(); Click(Cmd.Drawer);
        Click(Cmd.Section,2); Click(Cmd.Pick,(int)Part.Truss);
        Check(g.work.selected==Part.Truss,"part drawer");
        Click(Cmd.Layer,1); Click(Cmd.Mirror); Click(Cmd.Mount);
        Check(g.work.car.Count(p=>p.z!=0)==2 && g.work.car.Sum(p=>p.z)==0,"paired lateral mount");
        if(g.work.selected.HasValue) Click(Cmd.Clear);
        Click(Cmd.Scale); Click(Cmd.Balance); Back(); Click(Cmd.Scale);
        Click(Cmd.Menu); Click(Cmd.Sandbox); Click(Cmd.Slot,1);
        Check(g.Level.IsSandbox && g.D.slot==1,"sandbox slots");
        Click(Cmd.Track); Click(Cmd.Route,1); Click(Cmd.Lane,-1); Click(Cmd.AddTile); Back();
        Check(g.sheet==Sheet.Track,"cancel append");
        Click(Cmd.AddTile); Click(Cmd.ChooseTile,0); Click(Cmd.Lane,1);
        Check(state.Current.segments.Length==4 && state.Current.segments[3].lane==1,"add star on right");
        Click(Cmd.ShiftTile,-1); Click(Cmd.RemoveTile);
        Check(state.Current.segments.Length==3 && state.Current.route==2,"edit and reorder route");
        Click(Cmd.Close); Click(Cmd.Stock); Click(Cmd.Buy,0); Click(Cmd.ConfirmStock);
        Check(state.Quota(data[Part.Wheel])==3 && g.D.crystals==15,"buy stock");
        Click(Cmd.Category,1); Back(); Click(Cmd.Transfer); Click(Cmd.Source,0);
        Back(); Back();
        Click(Cmd.Shop); Click(Cmd.Offer,1); Click(Cmd.ConfirmOffer);
        Check(g.D.crystals==65 && !g.host.Live,"offline shop");
        Click(Cmd.Reward); For(4); Check(g.sheet==Sheet.Store && g.D.crystals==70,"demo reward");
        g.Act(Cmd.Reward); Check(g.sheet==Sheet.Store,"reward cooldown");
        Click(Cmd.Offer,0); Click(Cmd.ConfirmOffer);
        Check(g.D.noAds,"no ads"); Back();
        Click(Cmd.Menu); Click(Cmd.Plans); Click(Cmd.Plan,0); Click(Cmd.UsePlan,0);
        Click(Cmd.Menu); Click(Cmd.Room);
        Check(g.Free && g.trial.track.room.air,"free flight mode");
        var joy=Button(g,Cmd.Stick); var up=Button(g,Cmd.Power,(int)Part.Rotor);
        g.Down(1,joy); g.Down(2,up); g.Move(1,joy+new Point(23,-36)); For(.15f);
        Check(g.trial.helm.throttle>.5 && g.trial.helm.steering>.4 && g.trial.lifting,"multi-touch steering and lift");
        g.Up(2,up); g.Up(1,joy); For(.2f); Check(!g.trial.lifting && g.trial.helm.throttle==0,"finger release");
        Click(Cmd.RoomMap); Click(Cmd.Target,-2); Check(g.aim==-2,"compass");
        var aircraft=g.trial; aircraft.stars[2]=true; aircraft.collected=1;
        Click(Cmd.Respawn);
        Check(g.trial!=aircraft && g.Free && g.trial.stars[2] && g.trial.collected==1 && g.trial.time>=aircraft.time &&
            g.aim!=2 && g.picture.stars==4,"return to start keeps room stars and clock");
        Click(Cmd.Pause); Click(Cmd.Retry);
        Check(g.Free && g.trial.collected==0 && g.trial.time<.06,"restart clears free ride");
        Click(Cmd.Pause); Click(Cmd.ToBench);
        Check(g.mode==Mode.Build && g.trial==null && g.Level.slug=="bee","return to original drawing");
        Console.WriteLine($"Touch: gameplay, replay, garage, commerce, free flight, {lessons} blueprint steps.");
    }

    static void DragTests()
    {
        var scene=new TouchStage();
        var g=new Session(new Progress(data),new Services(),scene);
        g.Resize(844);
        g.Frame(.016f);
        Tap(g,Cmd.Mount);
        scene.pick=g.work.car.Single(p=>p.Axle && p.locked);
        var axle=new Point(86,390);
        g.Down(6,axle); g.Up(6,axle);
        Tap(g,Cmd.ToggleSteer);
        Check(g.work.focus.locked && g.work.focus.steer,"tune a starter axle");
        Tap(g,Cmd.ToggleDrive);
        Check(g.work.focus.locked && !g.work.focus.drive && !g.work.Remove(),"lock secures position only");
        g.Act(Cmd.Lab); g.Act(Cmd.Problem,0); g.Act(Cmd.UseLab);
        Piece[] original={new Piece(Part.Truss,new Cell(1)),new Piece(Part.Truss,new Cell(1,1))};
        Check(g.work.Change(original),"two-block branch");
        var origin=new Point(104,357);
        var trash=new Point(186,720);
        void PickUp()
        {
            scene.pick=original[0]; g.Frame(.016f);
            g.Down(6,origin);
            g.Move(6,origin+new Point(10,4)); g.Frame(.016f);
            Check(g.work.Moving && g.work.car.SequenceEqual(original),"pickup is provisional");
        }
        PickUp();
        var socket=g.work.sockets.FindIndex(p=>p.x==4 && p.y==0 && p.z==0);
        var at=Button(g,Cmd.Mount,socket);
        g.Move(6,at); g.Up(6,at); g.Frame(.016f);
        Check(!g.work.Moving && g.work.car.All(p=>p.x==4) && g.work.focus==g.work.car[0],"direct branch drop");
        Tap(g,Cmd.Undo);
        Check(g.work.car.SequenceEqual(original),"relocation is one history entry");
        PickUp(); g.Up(6,trash,true);
        Check(g.work.car.SequenceEqual(original) && !g.work.Moving,"cancelled removal");
        PickUp();
        var rightHand=origin+new Point(110,0);
        g.Down(9,rightHand); g.Move(9,rightHand+new Point(69,0));
        g.Up(9,rightHand+new Point(69,0)); g.Up(6,origin);
        Check(g.zoom>1.5 && g.work.car.SequenceEqual(original) && !g.work.Moving,"pinch cancels a carried branch");
        g.Home(); PickUp(); g.Move(6,trash); g.Up(6,trash);
        Check(g.sheet==Sheet.Remove && !g.work.Moving,"confirm a branch before removal");
        Tap(g,Cmd.ConfirmRemove); Check(g.work.car.Length==0,"drag to parts tray");
        Tap(g,Cmd.Undo); Check(g.work.car.SequenceEqual(original),"undo subtree removal");
    }

    static void Persistence()
    {
        string dir=Directory.CreateTempSubdirectory("craft-test").FullName;
        try
        {
            var book=new Notebook(dir,false);
            string Encode(int amount)=>JsonSerializer.Serialize(new Profile {crystals=amount},Json);
            Check(book.Write(Encode(57)) && book.Write(Encode(99)),"write two generations");
            Check(new Notebook(dir,false).Load(Read<Profile>).crystals==99,"load newest");
            Check(new Notebook(dir,true).Load(Read<Profile>)==null,"separate channels");
            using(var file=File.OpenWrite(Path.Combine(dir,"workshop-offline-0.sav"))) file.SetLength(15);
            Check(new Notebook(dir,false).Load(Read<Profile>).crystals==57,"recover interrupted write");
        }
        finally { Directory.Delete(dir,true); }
    }
}
