using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using CraftAndRoll;

internal static partial class Program
{
    static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true,IgnoreReadOnlyProperties=true};
    static Catalog data;
    static int checks;
    static T Read<T>(string text) => JsonSerializer.Deserialize<T>(text,Json);
    static void Check(bool success,string context)
    {
        if (!success) throw new InvalidOperationException(context);
        checks++;
    }

    sealed class Example { public Piece[] pieces { get; set; } }
    sealed class Solutions { public Example[] campaign { get; set; } public Example[] lab { get; set; } }
    static Solutions examples;

    static void Main(string[] args)
    {
        data=Catalog.Load(id=>File.ReadAllText("Assets/CraftAndRoll/Resources/Content/"+id+".json"),Read<Catalog>,Read<LevelSet>);
        examples=Read<Solutions>(File.ReadAllText("Tools/Verification/Solutions.json"));
        Check(data.campaign.Length==64 && data.plans.Length==15 && data.lab.Length==3,"chapter counts");
        Check(data.parts.Length==24 && data.tiles.Length==44,"workshop inventory");
        foreach(var l in data.entries.Values)
        {
            Check(Assembly.Valid(l.start,l),"starter "+l.name);
            var track=Track.For(l,l.start);
            Check(track.stars.Count==3 && track.finish>50,"course "+l.name);
            Check(l.stock.Length==data.parts.Length && l.order.All(t=>l.stock[(int)t]>0),"stock "+l.name);
        }
        foreach(var plan in data.plans)
        {
            var car=Array.Empty<Piece>();
            foreach(var step in plan.lessons)
            {
                car=car.Concat(step.parts).ToArray();
                Check(Assembly.Valid(car,plan),"step "+plan.name);
            }
            Check(car.Length==plan.start.Length,"complete lesson "+plan.name);
        }
        Models();
        Workshop();
        Persistence();
        Mobile();
        Simulations(args);
        Console.WriteLine($"Passed {checks} checks.");
    }
}
