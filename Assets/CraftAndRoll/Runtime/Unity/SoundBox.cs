using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CraftAndRoll
{
    sealed class SoundBox : IDisposable
    {
        readonly GameObject board;
        readonly AudioSource music,rolling;
        readonly AudioSource[] channels=new AudioSource[6];
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        int playing;
        bool started,paused;

        public SoundBox(Transform parent)
        {
            board=Art.Group(parent,"Music box").gameObject;
            AudioSource Source(string loop=null,float volume=1)
            {
                var audio=board.AddComponent<AudioSource>();
                audio.playOnAwake=false;
                audio.spatialBlend=0;
                audio.volume=volume;
                if(loop!=null) { audio.clip=Clip(loop); audio.loop=true; }
                return audio;
            }
            music=Source("Night",.34f); rolling=Source("engine",.119f);
            for(int i=0;i<channels.Length;i++) channels[i]=Source();
        }

        AudioClip Clip(string name)
        {
            if(!clips.TryGetValue(name,out var clip)) clips[name]=clip=Art.Require<AudioClip>("Audio/"+name);
            return clip;
        }
        public void Play(string id,int value)
        {
            if(paused) return;
            var (pitch,gain)=id switch
            {
                "tap"=>(1.52f,.62f),"place"=>(UnityEngine.Random.Range(.93f,1.118f),.87f),
                "undo"=>(.782f,.52f),"wind"=>(1.482f,.86f),"win"=>(1f,.79f),
                "bump"=>(.66f,.662f),"star"=>(1.09f+.19f*value,.68f),
                "jump"=>(1.286f,.88f),"boost"=>(1.46f,.69f),"toss"=>(.87f,.96f),"crash"=>(.688f,.94f),
                _=>(1f,.66f)
            };
            var channel=channels[playing++%channels.Length];
            channel.pitch=pitch; channel.volume=gain; channel.clip=Clip(id);
            channel.Play();
        }

        public void Tick(Session game,bool background)
        {
            paused=background || game.AdActive;
            bool playMusic=!paused && game.D.music;
            if(playMusic && !music.isPlaying)
            {
                if(!started) { music.Play(); started=true; }
                else music.UnPause();
            }
            if(!playMusic && music.isPlaying) music.Pause();
            if(paused || !game.D.sound)
                foreach(var channel in channels) if(channel.isPlaying) channel.Stop();
            if(!paused && game.D.sound && game.Engine)
            {
                if(!rolling.isPlaying) rolling.Play();
                rolling.pitch=Mathf.Lerp(rolling.pitch,Mathf.Clamp(.38f+Mathf.Abs((float)game.trial.speed)*.069f,.3f,2.2f),
                    1-Mathf.Exp(-12*Time.unscaledDeltaTime));
            }
            else if(rolling.isPlaying) rolling.Stop();
        }
        public static void Feedback(int ms)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread",new AndroidJavaRunnable(()=>
                {
                    try
                    {
                        using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                        using var active=unity.GetStatic<AndroidJavaObject>("currentActivity");
                        using var win=active.Call<AndroidJavaObject>("getWindow");
                        using var view=win.Call<AndroidJavaObject>("getDecorView");
                        view.Call<bool>("performHapticFeedback",ms>24?0:3);
                    }
                    catch(AndroidJavaException) { }
                }));
            }
            catch(AndroidJavaException) { }
#elif UNITY_IOS && !UNITY_EDITOR
            if(ms>24) Handheld.Vibrate();
#endif
        }
        public void Dispose()
        {
            if(board) Object.Destroy(board);
        }
    }
}
