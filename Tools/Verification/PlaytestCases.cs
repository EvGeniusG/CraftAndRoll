using System;
using System.Linq;
using System.Text.Json;
using CraftAndRoll;

internal static partial class Program
{
    static void PlaytestCases()
    {
        int launches=0;
        var stage=new TouchStage();
        var layouts=new(float height,float top,float foot)[]{(600,0,0),(690,27,15),(844,47,34),(950,49,32)};
        void Run(Level level,Piece[] pieces,bool unlock,int skin)
        {
            foreach(LaunchPoint start in Enum.GetValues<LaunchPoint>())
            {
                var request=new Playtest{slug=level.slug,pieces=pieces,start=start,uniform=skin,unlock=unlock};
                var restored=Read<Playtest>(JsonSerializer.Serialize(request,Json));
                var state=restored.MakeProfile(data);
                var game=new Session(state,new Services(),stage);
                game.OpenTest(restored);
                Check(game.Level==level && game.work.car.Length==pieces.Length && game.D.uniform==skin,"test setup "+level.slug);
                Check(!game.host.Live && game.D.noAds && game.Persist(),"isolated services");
                Check(state.Unlocked==(unlock?data.campaign.Length:Math.Max(0,Array.IndexOf(data.campaign,level))),"playtest unlock");
                if(unlock) Check(data.items.Values.All(x=>state.Quota(x)==x.limit),"full workshop allowance");
                bool ready=game.work.Ready=="";
                Mode mode=start==LaunchPoint.Route?Mode.Preview:start==LaunchPoint.Bench || !ready?Mode.Build:Mode.Drive;
                Check(game.mode==mode && game.Free==(ready && start==LaunchPoint.Room),"test mode "+level.slug+" "+start);
                foreach(var s in layouts)
                {
                    game.Resize(s.height,s.top,s.foot);
                    game.Frame(.01f);
                    CheckPad(game);
                }
                if(game.Free)
                {
                    game.Act(Cmd.RoomMap);
                    game.Frame(.01f);
                    Check(game.sheet==Sheet.Map,"room map "+level.slug);
                    CheckPad(game);
                }
                launches++;
            }
        }
        for(int i=0;i<data.campaign.Length;i++)
        {
            Run(data.campaign[i],data.campaign[i].start,false,0);
            Run(data.campaign[i],examples.campaign[i].pieces,true,i%data.uniforms.Length);
        }
        for(int i=0;i<data.plans.Length;i++) Run(data.plans[i],data.plans[i].start,i%2==0,i%data.uniforms.Length);
        for(int i=0;i<examples.lab.Length;i++) Run(data.lab[i/3],examples.lab[i].pieces,true,1);
        var fresh=new Progress(data);
        Check(fresh.Unlocked==0 && fresh.d.uniform==0 && fresh.d.drafts.Count==0 && !fresh.d.noAds,"ordinary profile unaffected");
        Console.WriteLine($"Playtest: {launches} isolated launches, {layouts.Length} screen layouts.");
    }
}
