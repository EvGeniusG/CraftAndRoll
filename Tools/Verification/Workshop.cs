using System;
using System.Linq;
using System.Text.Json;
using CraftAndRoll;

internal static partial class Program
{
    static void Workshop()
    {
        var save=new Progress(data);
        var bench=new Workbench(save,data.campaign[0]);
        Check(bench.First && bench.Ready!="","first run requires the front axle");
        var front=bench.sockets.Single(p=>p.x==4);
        Check(bench.Mount(front) && bench.Ready=="","first axle");
        Check(bench.Undo() && bench.Ready!="","undo first");
        Check(bench.Undo(true) && bench.Ready=="","redo first");
        bench.Inspect(bench.car[0]);
        Check(!bench.Remove() && !bench.Move(false),"starter locks");
        Check(save.Complete(0,1)==5 && save.Complete(0,3)==4 && save.Complete(0,1)==0,"rewards");
        Check(save.d.crystals==21 && save.CanWear(2) && !save.CanWear(5),"cosmetic locks");
        Check(save.Grant("receipt-a","gems_50") && !save.Grant("receipt-a","gems_50"),"grant once");
        Check(save.Grant("receipt-b","no_ads") && save.d.noAds,"no ads");
        Check(save.Reward(10000) && !save.Reward(10059) && save.Reward(10060),"reward delay");
        Check(save.d.crystals==81,"balance");
        Check(!save.Expand(data[Part.Leg]),"cannot buy a progression lock");
        Check(save.Expand(data[Part.Wheel]) && save.Quota(data[Part.Wheel])==3,"extra wheel pair");
        var b=new Workbench(save,data.lab[0]);
        var wing=new[]{
            new Piece(Part.Wing,new Cell(2,1,2)),
            new Piece(Part.Wheel,new Cell(2,-1,1)){drive=false,steer=true},
            new Piece(Part.Truss,new Cell(2,0,1)),
            new Piece(Part.Hinge,new Cell(2,1,1)){dir=4}
        };
        Check(b.Change(wing),"wing build");
        b.Inspect(wing[2]);
        Check(b.Move(true) && b.Mount(b.Twin),"mirror");
        Check(b.car.Length==8 && b.car[7].dir==5 && b.car[5].steer && !b.car[5].drive,"reflected controls");
        Check(b.Joints.links.Count==2 && b.Joints.links.All(l=>!l.blocked),"two live pivots");
        b.Joints.Pose(0,1);
        Check(b.Joints.At(b.car[0]).y>2.65 && b.Joints.At(b.car[4]).y>2.65,"wing lift");
        Check(b.Undo() && b.car.Length==4 && b.Undo(true),"atomic edit");
        var model=examples.lab[0].pieces;
        Check(save.Price(model).level==25 && save.PurchaseCopy(model,0)==null,"sandbox gate");
        string encoded=JsonSerializer.Serialize(save.d,Json);
        var loaded=new Progress(data,Read<Profile>(encoded));
        Check(loaded.Load(b.level).Length==8 && loaded.Load(b.level)[5].steer && loaded.Load(b.level)[7].dir==5,"draft round trip");
        Check(loaded.d.crystals==save.d.crystals && loaded.d.noAds && loaded.Quota(data[Part.Wheel])==3,"wallet round trip");
        loaded.d.projects[1].segments[0]=new Segment("bogus");
        loaded.d.projects[2].car=wing;
        loaded.d.uniform=4;
        var fixedUp=new Progress(data,loaded.d);
        Check(fixedUp.d.uniform==0 && fixedUp.d.projects[2].car.Length==0 && fixedUp.d.projects[1].segments[0].type=="flat","validate damaged slots");

        var player=new Progress(data);
        for(int i=0;i<64;i++) Check(player.Complete(i,0)==3,"finish without stars");
        int before=player.d.crystals;
        Check(player.Price(model).cost==13 && player.PurchaseCopy(model,12)==null && player.d.crystals==before,"atomic import");
        var sandbox=new Workbench(player,player.Sandbox(0));
        foreach(var fleet in examples.campaign.Select(e=>e.pieces).Concat(data.plans.Select(l=>l.start)).Concat(examples.lab.Select(e=>e.pieces)))
        {
            var q=player.Price(fleet);
            Check(sandbox.Import(fleet,q.cost) && sandbox.car.All(p=>!p.locked),"sandbox fleet import");
        }
        Check(before-player.d.crystals==132,"cost of all extra stock");
        int moves=0,copies=0,refits=0;
        var all=player.Sandbox(0);
        Array.Fill(all.stock,70);
        foreach(var level in data.campaign.Concat(data.plans))
        {
            int n=Array.IndexOf(data.campaign,level);
            var fleet=n>=0?examples.campaign[n].pieces:level.start;
            all.start=level.start;
            foreach(var p in fleet)
            {
                foreach(bool copy in new[]{true,false})
                {
                    var opts=Assembly.Moves(fleet,p,all,copy);
                    foreach(var next in opts.Values)
                    {
                        if(copy) copies++; else moves++;
                        Check(Assembly.Valid(next,all),"relocated "+level.slug+" "+p);
                        Check(copy?fleet.All(v=>next.Contains(v)):next.Length==fleet.Length,"original preserved");
                    }
                }
                foreach(var kind in Parts.All)
                {
                    var refit=Assembly.Refit(fleet,level,p,kind,Assembly.Batch.Single);
                    if(refit==null) continue;
                    refits++;
                    Check(Assembly.Valid(refit,level),"refit "+level.slug+" "+p);
                }
            }
        }
        Console.WriteLine($"Moves {moves}, copies {copies}, single-part swaps {refits}, stock cost {before-player.d.crystals}");
        Check(moves>4000 && copies>4500 && refits>750,"construction coverage");
    }
}
