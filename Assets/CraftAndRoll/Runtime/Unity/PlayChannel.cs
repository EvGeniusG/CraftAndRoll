using System;
using UnityEngine;

namespace CraftAndRoll
{
    // Enabled only for a separately configured Android Play build. No SDK,
    // advertising identifier or billing permission in the offline player.
    sealed class PlayChannel : IDisposable
    {
#if CRAFT_PLAY && UNITY_ANDROID && !UNITY_EDITOR
        [Serializable]
        sealed class Request { public string op,sku,key; }
        readonly AndroidJavaObject channel;

        public PlayChannel(GameObject receiver,Services host)
        {
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
            channel=new AndroidJavaObject("com.evgeniusg.craftandroll.billing.Channel",activity,receiver.name);
            host.store=Send;
        }
        void Send(string op,string sku,string key)
        {
            string json=JsonUtility.ToJson(new Request {op=op,sku=sku,key=key});
            channel.Call("post",json);
        }
        public void Dispose()
        {
            channel.Call("close");
            channel.Dispose();
        }
#else
        public PlayChannel(GameObject receiver,Services host) {}
        public void Dispose() {}
#endif
    }
}
