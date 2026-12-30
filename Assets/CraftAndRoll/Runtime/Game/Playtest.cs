#if UNITY_EDITOR || CRAFT_VERIFY
using System;

namespace CraftAndRoll
{
    enum LaunchPoint { Bench, Route, Drive, Room }

    // Only the chosen build crosses the domain reload. The editor never
    // opens a Notebook for this session, even on pause, exit or re-enable.
    [Serializable]
    sealed class Playtest
    {
        public const string Key="CraftAndRoll.Playtest.v1";
        public string slug;
        public Piece[] pieces;
        public int uniform;
        public bool unlock;
        public LaunchPoint start;

        public Progress MakeProfile(Catalog data)
        {
            if(string.IsNullOrEmpty(slug) || !data.entries.TryGetValue(slug,out var level))
                throw new InvalidOperationException("Не найдена трасса для проверки.");
            if(!Assembly.Valid(pieces,level) || uniform<0 || uniform>=data.uniforms.Length)
                throw new InvalidOperationException("Обнови проверочную машину или форму пилота.");
            int index=Array.IndexOf(data.campaign,level);
            var save=new Progress(data);
            int wins=unlock?data.campaign.Length:Math.Max(index,0);
            for(int i=0;i<wins;i++) save.d.records.Add(3);
            save.d.uniform=uniform;
            save.d.current=Math.Max(index,0);
            save.d.noAds=true;
            if(unlock)
            {
                save.d.crystals=1000;
                foreach(var kind in data.items.Values)
                    if(kind.limit>kind.initial) save.d.extra.Add(new Extra{id=kind.id,count=kind.limit-kind.initial});
            }
            save.Store(level,pieces);
            return save;
        }
    }

    sealed partial class Session
    {
        public void OpenTest(Playtest request)
        {
            if(host.Live) throw new InvalidOperationException("Playtesting requires an offline session.");
            Load(data.entries[request.slug],false);
            if(request.start!=LaunchPoint.Bench)
                StartRide(room:request.start==LaunchPoint.Room,scout:request.start==LaunchPoint.Route);
        }
    }
}
#endif
