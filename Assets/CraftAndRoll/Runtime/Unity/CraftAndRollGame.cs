using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace CraftAndRoll
{
    [DisallowMultipleComponent]
    public sealed class CraftAndRollGame : MonoBehaviour
    {
        [SerializeField] Camera lens=null;
        [SerializeField] Light workLight=null;
        [SerializeField] Material timber=null;
        public Camera Lens=>lens;
        public Material Timber=>timber;
        public Light WorkLight=>workLight;
        Theatre theatre;
        InterfaceView view;
        SoundBox audioRig;
        PlayChannel play;
        Notebook notebook;
        Session game;
        bool background,lowPower;
        int previousWidth,previousHeight;
        Rect previousSafe;

        public static Catalog LoadCatalog()
        {
            return Catalog.Load(id=>Art.Require<TextAsset>("Content/"+id).text,
                JsonUtility.FromJson<Catalog>,JsonUtility.FromJson<LevelSet>);
        }

        void OnEnable()
        {
            if(!lens || !workLight || !timber)
                throw new InvalidOperationException("Workshop scene is missing the camera, lamp or paint material.");
            Input.multiTouchEnabled=true;
            Input.simulateMouseWithTouches=false;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.095f,.075f,.155f);
            lens.allowHDR=false;
            lens.renderingPath=RenderingPath.Forward;
            lens.useOcclusionCulling=false;

            var host=new Services();
            var data=LoadCatalog();
            Progress progress;
#if UNITY_EDITOR
            var request=UnityEditor.SessionState.GetString(Playtest.Key,"");
            Playtest test=null;
            if(!string.IsNullOrEmpty(request))
            {
                test=JsonUtility.FromJson<Playtest>(request);
                progress=test.MakeProfile(data);
            }
            else
#endif
            {
                play=new PlayChannel(gameObject,host);
                notebook=new Notebook(Application.persistentDataPath,host.Live);
                progress=new Progress(data,notebook.Load(JsonUtility.FromJson<Profile>));
                host.persist=()=>notebook.Write(JsonUtility.ToJson(progress.d));
            }
            audioRig=new SoundBox(transform);
            host.sound=audioRig.Play;
            host.vibrate=SoundBox.Feedback;
            theatre=new Theatre(transform,lens,workLight,timber,data);
            view=new InterfaceView();
            game=new Session(progress,host,theatre);
            ApplyQuality();
            Resize(true);
#if UNITY_EDITOR
            if(test!=null) game.OpenTest(test);
#endif
            game.Frame(0);
            view.Paint(game.ui);
            host.store?.Invoke("init","","");
        }

        void ApplyQuality()
        {
            lowPower=game.D.low;
            QualitySettings.vSyncCount=0;
            QualitySettings.pixelLightCount=1;
            QualitySettings.shadows=lowPower?ShadowQuality.Disable:ShadowQuality.All;
            QualitySettings.shadowCascades=1;
            QualitySettings.shadowResolution=Application.isMobilePlatform?ShadowResolution.Medium:ShadowResolution.High;
            QualitySettings.shadowDistance=76;
            QualitySettings.antiAliasing=lowPower?0:Application.isMobilePlatform?2:4;
            Application.targetFrameRate=lowPower?30:60;
        }
        void Resize(bool force=false)
        {
            int w=Mathf.Max(1,Screen.width),h=Mathf.Max(1,Screen.height);
            var safe=Screen.safeArea;
            if(safe.width<1 || safe.height<1) safe=new Rect(0,0,w,h);
            if(!force && previousWidth==w && previousHeight==h && previousSafe==safe) return;
            previousWidth=w; previousHeight=h; previousSafe=safe;
            view.Resize(lens,game,w,h,safe);
        }
        void Update()
        {
            if(game==null || background) return;
            Resize();
            Controls.Read(game,view);
            game.Frame(Time.unscaledDeltaTime);
            view.Paint(game.ui);
            audioRig.Tick(game,false);
            if(game.D.low!=lowPower) ApplyQuality();
        }

        // Called by UnitySendMessage in the opt-in Play channel.
        [Preserve]
        public void StoreMessage(string json)
        {
            if(game==null || string.IsNullOrEmpty(json)) return;
            try { game.Receive(JsonUtility.FromJson<StoreEvent>(json)); }
            catch(ArgumentException) { game.Tell("Не удалось прочитать ответ магазина."); }
        }

        void OnApplicationFocus(bool focus)
        {
            if(!focus && game!=null) game.Pause();
        }

        void OnApplicationPause(bool paused)
        {
            background=paused;
            if(game==null) return;
            if(paused)
            {
                game.Pause();
                game.Persist();
            }
            audioRig.Tick(game,paused);
            if(!paused) game.host.store?.Invoke("resume","","");
        }

        void OnDisable()
        {
            if(game!=null)
            {
                game.CancelTouches();
                game.Persist();
            }
            play?.Dispose(); play=null; notebook=null;
            theatre?.Dispose(); theatre=null;
            view?.Dispose(); view=null;
            audioRig?.Dispose(); audioRig=null;
            game=null;
        }

#if UNITY_EDITOR
        // Build an editor-only still without touching the actual camera,
        // starting a game, writing a save or opening the billing service.
        public static void Preview(Transform parent,int plan,int uniform)
        {
            var data=LoadCatalog();
            var save=new Progress(data);
            save.d.uniform=Mathf.Clamp(uniform,0,data.uniforms.Length-1);
            var work=new Workbench(save,plan<0?data.campaign[0]:data.plans[plan]);
            var lens=Art.Group(parent,"Guide camera").gameObject.AddComponent<Camera>();
            lens.enabled=false;
            var stage=new Workshop(parent,lens,data);
            stage.Sync(work); stage.Resize(844,607,141); stage.Tick(.87f,1,true);
        }
#endif
    }
}
