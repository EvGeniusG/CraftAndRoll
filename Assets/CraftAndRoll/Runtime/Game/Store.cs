using System;
using System.Collections.Generic;

namespace CraftAndRoll
{
    [Serializable]
    public sealed class StoreEvent
    {
        [Serializable] public sealed class Prices { public string no_ads,gems_50,gems_150; }
        public string kind,sku,key,text;
        public Prices prices;
        public bool owned;
    }

    sealed partial class Session
    {
        static readonly string[] skus={"no_ads","gems_50","gems_150"};
        static readonly string[] products={"Без рекламы","50 кристаллов","150 кристаллов"};
        static readonly string[] descriptions={"Отключает перерывы. Бонусы можно забирать без ролика.",
            "Пополнить запас деталей и участков.","Для больших проектов и целой коллекции машин."};
        readonly Dictionary<string,string> prices=new Dictionary<string,string>();
        int offer;
        bool adDue,rewardAd;
        float adStart;
        const float Duration=3.4f;

        public void Receive(StoreEvent e)
        {
            if(!host.Live || e==null) return;
            switch(e.kind)
            {
                case "message":
                    if(!string.IsNullOrEmpty(e.text)) Tell(e.text,3.8f); break;
                case "prices":
                    if(e.prices==null) break;
                    prices["no_ads"]=e.prices.no_ads; prices["gems_50"]=e.prices.gems_50; prices["gems_150"]=e.prices.gems_150;
                    break;
                case "item":
                    if(string.IsNullOrEmpty(e.key) || Array.IndexOf(skus,e.sku)<0) break;
                    if(save.Grant(e.key,e.sku))
                    {
                        Sound("star");
                        Tell(e.sku=="no_ads"?"Реклама отключена":"Кристаллы получены");
                    }
                    if(D.grants.Contains(e.key) && Persist()) host.store("confirm",e.sku,e.key);
                    break;
                case "status": D.noAds=e.owned; Persist(); break;
                case "reward": if(AdActive && rewardAd) RewardGems(); break;
                case "closed": if(AdActive) FinishAd(false); break;
            }
        }
        void RewardGems()
        {
            if(!save.Reward(host.time())) return;
            Persist(); Sound("star"); Tell("Бонус · +5 кристаллов");
        }
        void Intermission(bool reward=false)
        {
            adDue=false;
            if(D.noAds)
            {
                if(reward) RewardGems();
                return;
            }
            adStart=now; rewardAd=reward;
            Open(Sheet.Ad);
            host.store?.Invoke(reward?"reward":"break","","");
        }
        void UpdateAd()
        {
            if(now-adStart>=(host.Live?90:Duration)) FinishAd(!host.Live);
        }
        void FinishAd(bool completed)
        {
            if(completed && rewardAd) RewardGems();
            rewardAd=false; BackPage();
        }

        bool Store(Cmd cmd,int n)
        {
            switch(cmd)
            {
                case Cmd.Shop: Open(Sheet.Store); break;
                case Cmd.Offer:
                    if(n==0 && D.noAds) { Tell("Реклама уже отключена"); break; }
                    offer=n; Open(Sheet.Offer); break;
                case Cmd.ConfirmOffer:
                    BackPage();
                    if(host.Live) host.store("buy",skus[offer],"");
                    else if(save.Grant("demo-"+Guid.NewGuid().ToString("N"),skus[offer]))
                    {
                        Persist(); Sound("star");
                        Tell(offer==0?"Демо · реклама отключена":"Демо · кристаллы добавлены");
                    }
                    break;
                case Cmd.Reward: if(D.rewardAt<=host.time()) Intermission(true); break;
                case Cmd.Privacy: host.store?.Invoke("privacy","",""); break;
                case Cmd.Restore: host.store?.Invoke("restore","",""); break;
                case Cmd.AdNext: FinishAd(false); break;
                default: return false;
            }
            return true;
        }
    }
}
