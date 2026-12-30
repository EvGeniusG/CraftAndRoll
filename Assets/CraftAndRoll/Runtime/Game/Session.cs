using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static CraftAndRoll.Pad;

namespace CraftAndRoll
{
    enum Mode { Build, Outfit, Lesson, Fitting, Preview, Drive, Replay }
    enum Sheet
    {
        None,Menu,Levels,Plans,Plan,Lab,Problem,Archive,Settings,Help,Tip,Sandbox,Stock,StockItem,
        Track,Tile,Transfer,Source,Store,Offer,Ad,Drawer,Mounted,Part,Edit,Reset,Remove,Swap,Balance,
        Pause,Result,Debrief,Map
    }

    interface IStage
    {
        void Present(Session game,float dt);
        Point Project(V local);
        Point World(V trackPosition,out bool ahead);
        Piece Pick(Point tap,out bool helmet);
        float Unit { get; }
        void Place(Piece p,float now);
        void Greet(float now);
    }

    // The host supplies persistence, native services and audio. No view or
    // platform callback is needed to advance the fixed-rate game simulation.
    sealed class Services
    {
        public Func<bool> persist=()=>true;
        public Action<string,int> sound=(name,i)=>{};
        public Action<int> vibrate=ms=>{};
        public Func<long> time=()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public Action<string,string,string> store=null;
        public bool Live => store!=null;
    }

    sealed partial class Session
    {
        public readonly Pad ui=new Pad();
        public readonly Progress save;
        public readonly Catalog data;
        public readonly Services host;
        readonly IStage stage;
        public Profile D=>save.d;
        public Mode mode {get; private set;}
        public Workbench work {get; private set;}
        public Level Level=>work.level;
        public Sheet sheet {get; private set;}
        readonly Stack<(Sheet page,float scroll)> sheets=new Stack<(Sheet,float)>();
        public float now {get; private set;}
        public float toolsTop=>ui.bottom-(mode==Mode.Outfit?217:mode==Mode.Lesson?185:mode==Mode.Fitting?202:224);
        public float zoom=1,angle=.374f,tilt,spin;
        public Point pan;
        public int outfit;
        public int? Slice => mode==Mode.Build && !test.HasValue && (work.focus!=null || work.Moving || work.selected.HasValue) ? work.layer : (int?)null;
        public bool Tutorial=>work.First && !work.car.Any(p=>p.Axle && p.x>=3);
        public bool FirstWheel(Piece p)=>p.x==4 && p.y==-1 && p.z==0;
        public bool ValidSocket(Piece p)=>p.z==work.layer && (!Tutorial || FirstWheel(p)==(work.selected==Part.Wheel));
        public Part? test {get; private set;}
        public Piece[] preview {get; private set;}
        public Piece[] FitGuide=>mode==Mode.Lesson?Level.start:null;
        public bool Suspended=>sheet!=Sheet.None;
        public bool AdActive=>sheet==Sheet.Ad;
        public int TrayPage {get; private set;}
        public string toast {get; private set;}
        float toastUntil;
        int chapter,planIndex,labIndex;
        int levelNumber=>work.campaignIndex+1;
        public bool showingBalance {get; private set;}
        public Session(Progress save,Services host,IStage stage)
        {
            this.host=host;
            this.save=save;
            this.stage=stage;
            data=save.data;
            Load(data.campaign[D.current],false);
        }

        public void Resize(float height,float top=0,float foot=0)
        {
            ui.height=height;
            ui.top=top+11; ui.foot=foot+13;
            CancelTouches();
        }

        public void Tell(string text,float seconds=2.1f)
        {
            toast=text; toastUntil=now+seconds;
        }
        void Sound(string id,int n=0) { if(D.sound) host.sound(id,n); }
        void Buzz(int length=12) { if(D.haptics) host.vibrate(length); }
        public bool Persist()
        {
            bool ok=host.persist();
            if(!ok) Tell("Память недоступна. Сборка останется до закрытия.");
            return ok;
        }
        void Changed()
        {
            test=null; showingBalance=false;
            Persist();
        }
        public void Home()
        {
            angle=.374f; zoom=1; pan=default; tilt=spin=0;
        }

        void Load(Level level,bool write=true)
        {
            if(work!=null) work.Edited-=Changed;
            work=new Workbench(save,level);
            work.Edited+=Changed;
            TrayPage=0; section=0;
            ToBench();
            if(write) Persist();
        }
        void ToBench()
        {
            Hide();
            mode=Mode.Build;
            if(trial!=null) trial.Effect-=Effect;
            trial=null; tape=null; lab=null; judge=null;
            preview=null; test=null; showingBalance=false; lastTap=null; adDue=false;
            if(Tutorial && work.selected==null && work.focus==null) work.Select(Part.Wheel);
            Home();
        }

        void Open(Sheet what,bool replace=false)
        {
            if(!replace && sheet!=Sheet.None) sheets.Push((sheet,ui.scroll));
            sheet=what; ui.scroll=ui.range=scrollVelocity=0;
            CancelTouches();
        }
        void Hide()
        {
            sheet=Sheet.None; sheets.Clear();
            ui.scroll=ui.range=scrollVelocity=0;
            CancelTouches();
        }
        void BackPage()
        {
            if(sheet==Sheet.Tile) tile=Min(tile,save.Current.segments.Length-1);
            if(sheets.Count==0) { Hide(); return; }
            var prev=sheets.Pop();
            sheet=prev.page; ui.scroll=prev.scroll; scrollVelocity=0;
            CancelTouches();
        }

        public void Back()
        {
            if(sheet!=Sheet.None)
            {
                if(sheet==Sheet.Ad) { FinishAd(false); return; }
                if(sheet==Sheet.Result) { ToBench(); return; }
                BackPage(); return;
            }
            switch(mode)
            {
                case Mode.Drive: Open(Sheet.Pause); return;
                case Mode.Replay: EndReplay(); return;
                case Mode.Lesson: case Mode.Outfit: case Mode.Fitting: case Mode.Preview: ToBench(); return;
                default:
                    if(work.Moving || work.focus!=null || work.selected.HasValue && !Tutorial || test.HasValue || showingBalance)
                    {
                        test=null; showingBalance=false; work.Clear(); return;
                    }
                    Open(Sheet.Menu); return;
            }
        }
        public void Pause()
        {
            CancelTouches();
            if(mode==Mode.Drive && sheet==Sheet.None && trial.Active) Open(Sheet.Pause);
            if(mode==Mode.Replay) playing=false;
        }

        public void Frame(float elapsed)
        {
            float dt=Clamp(elapsed,0,.15f);
            now+=dt;
            UpdateInput(dt);
            if(sheet==Sheet.Ad) UpdateAd();
            if(trial!=null) Advance(dt);
            if(now>=toastUntil) toast=null;
            stage.Present(this,dt);
            Draw();
        }

        void Draw()
        {
            ui.Begin();
            ui.Face(new Box(0,0,390,ui.height),"ui-fade");
            switch(mode)
            {
                case Mode.Build: DrawBench(); break;
                case Mode.Outfit: DrawLooks(); break;
                case Mode.Lesson: DrawLesson(); break;
                case Mode.Fitting: DrawFitting(); break;
                case Mode.Preview: DrawPreview(); break;
                case Mode.Drive: DrawDrive(); break;
                case Mode.Replay: DrawReplay(); break;
            }
            if(sheet!=Sheet.None) DrawSheet();
            ui.Front();
            if(toast!=null)
            {
                string message=Typography.Wrap(toast,309,15);
                float h=20+Typography.Lines(message)*19;
                var box=Box.At(195,ui.top+67+h/2,Min(346,Typography.Width(message,15)+38),h);
                ui.Face(box,Toast);
                ui.Text(box.Inset(12),message,15,Milk);
            }
        }

        public void Act(Cmd cmd,int n=0)
        {
            if(cmd==Cmd.None || AdActive && cmd!=Cmd.AdNext && cmd!=Cmd.Back) return;
            if(cmd!=Cmd.Power && cmd!=Cmd.Steer && cmd!=Cmd.Mount && cmd!=Cmd.Seek && cmd!=Cmd.Scan)
                Sound("tap");
            toast=null;
            switch(cmd)
            {
                case Cmd.Back: Back(); return;
                case Cmd.Close: Hide(); return;
                case Cmd.Menu: Open(Sheet.Menu); return;
                case Cmd.Help: Open(Sheet.Help); return;
                case Cmd.Settings: Open(Sheet.Settings); return;
                case Cmd.Option:
                    if(n==0) D.sound=!D.sound;
                    if(n==1) D.music=!D.music;
                    if(n==2) { D.haptics=!D.haptics; Buzz(); }
                    if(n==3) D.low=!D.low;
                    Persist(); return;
                case Cmd.Levels: chapter=D.current/8; Open(Sheet.Levels); return;
                case Cmd.Chapter: chapter=Clamp(n,0,7); ui.scroll=0; return;
                case Cmd.Level:
                    if(n<=save.Unlocked) Load(data.campaign[n]);
                    else Tell("Сначала довези Кубика до финиша на предыдущих уровнях.");
                    return;
                case Cmd.Plans: Open(Sheet.Plans); return;
                case Cmd.Plan: planIndex=n; Open(Sheet.Plan); return;
                case Cmd.UsePlan: Load(data.plans[planIndex]); if(n==1) StartRide(); return;
                case Cmd.Lab: Open(Sheet.Lab); return;
                case Cmd.Problem: labIndex=n; Open(Sheet.Problem); return;
                case Cmd.UseLab: Load(data.lab[labIndex]); return;
                case Cmd.LabRecord: labIndex=Array.IndexOf(data.lab,Level); Open(Sheet.Archive); return;
                case Cmd.RestoreBadge:
                    var l=data.lab[labIndex]; var best=save.Record(l.goals[n].id);
                    if(best?.pieces==null) return;
                    if(Level!=l) Load(l);
                    else ToBench();
                    work.Change(best.pieces.Select(p=>p.Copy()).ToArray());
                    Tell("Машина из журнала на верстаке"); return;
                case Cmd.Pilot: Hide(); mode=Mode.Outfit; Home(); outfit=D.uniform; return;
                case Cmd.Style: spin=0; outfit=(n+data.uniforms.Length)%data.uniforms.Length; return;
                case Cmd.Wear:
                    if(save.CanWear(outfit)) { D.uniform=outfit; Persist(); ToBench(); }
                    return;
            }
            if(Edit(cmd,n) || Drive(cmd,n) || Sand(cmd,n) || Store(cmd,n)) return;
            throw new InvalidOperationException("Unhandled control "+cmd);
        }
    }
}
