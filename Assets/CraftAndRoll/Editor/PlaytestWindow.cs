using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CraftAndRoll.Editor
{
    // Keep sample solutions and the level picker out of the player build.
    sealed class PlaytestWindow : EditorWindow
    {
        static readonly string[] Groups={"Кампания","Чертежи","Опыты"};
        [SerializeField] int group,index,uniform,choice=1;
        [SerializeField] bool unlock;
        Catalog data;
        Solutions examples;
        string error;
        Vector2 scroll;

        [MenuItem("Craft and Roll/Playtest…")]
        static void ShowWindow() => ShowPicker();

        public static void ShowPicker(int plan=-1,int pilot=0)
        {
            var window=GetWindow<PlaytestWindow>("Испытания");
            window.minSize=new Vector2(335,395);
            if(plan>=0)
            {
                window.group=plan==0?0:1;
                window.index=Math.Max(0,plan-1);
                window.uniform=pilot;
                window.choice=1;
            }
            window.Refresh();
            window.Show();
        }

        void OnEnable() => Refresh();
        void OnProjectChange() => Refresh();
        void Refresh()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            error=null;
            try
            {
                data=CraftAndRollGame.LoadCatalog();
                var path=Path.Combine(Application.dataPath,"../Tools/Verification/Solutions.json");
                examples=File.Exists(path)?JsonUtility.FromJson<Solutions>(File.ReadAllText(path)):null;
            }
            catch(Exception e) { error=e.Message; }
            Repaint();
        }

        void OnGUI()
        {
            EditorGUILayout.Space();
            if(error!=null || data==null)
            {
                EditorGUILayout.HelpBox(error??"Идёт импорт ресурсов…",MessageType.Warning);
                if(GUILayout.Button("Обновить")) Refresh();
                return;
            }
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {
                bool temporary=SessionState.GetString(Playtest.Key,"").Length>0;
                EditorGUILayout.HelpBox(temporary?"Испытание идёт во временном профиле. Останови игру для выбора другой трассы.":
                    "Сейчас открыт обычный профиль. Останови игру для запуска испытания.",MessageType.Info);
                if(GUILayout.Button("Остановить игру",GUILayout.Height(30))) EditorApplication.ExitPlaymode();
                return;
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            int next=GUILayout.Toolbar(group,Groups,GUILayout.Height(26));
            if(next!=group) { group=next; index=0; choice=1; }
            var entries=group==0?data.campaign:group==1?data.plans:data.lab;
            index=Mathf.Clamp(index,0,entries.Length-1);
            EditorGUILayout.Space();
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("‹",GUILayout.Width(26))) index=(index+entries.Length-1)%entries.Length;
                index=EditorGUILayout.Popup(index,entries.Select((l,i)=>$"{i+1:00}   {l.name}").ToArray());
                if(GUILayout.Button("›",GUILayout.Width(26))) index=(index+1)%entries.Length;
            }
            var level=entries[index];
            EditorGUILayout.LabelField(level.label,EditorStyles.boldLabel);
            EditorGUILayout.LabelField(level.hint,EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();

            Piece[] pieces=level.start;
            if(group!=1)
            {
                var options=group==0?new[]{"Стартовый набор","Пример на 3 звезды"}:
                    new[]{"Стартовый набор"}.Concat(level.goals.Select(g=>g.name)).ToArray();
                choice=EditorGUILayout.Popup("Машина",Mathf.Clamp(choice,0,options.Length-1),options);
                if(choice>0)
                {
                    pieces=group==0?examples?.campaign?.ElementAtOrDefault(index)?.pieces:
                        examples?.lab?.ElementAtOrDefault(index*3+choice-1)?.pieces;
                    if(group==2) EditorGUILayout.HelpBox(level.goals[choice-1].rule,MessageType.None);
                }
            }
            uniform=EditorGUILayout.Popup("Пилот",Mathf.Clamp(uniform,0,data.uniforms.Length-1),
                data.uniforms.Select(u=>u.name).ToArray());
            unlock=EditorGUILayout.ToggleLeft("Все уровни и максимальный запас песочницы",unlock);
            if(!Assembly.Valid(pieces,level))
            {
                EditorGUILayout.HelpBox("Сборка недоступна. Проверь набор деталей и Tools/Verification/Solutions.json.",MessageType.Error);
                EditorGUILayout.EndScrollView();
                return;
            }

            var stats=new Balance(data,pieces);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("На верстаке",EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Деталей {pieces.Length}    ·    Масса {stats.mass:F2} г    ·    Ведущих осей {stats.drive}");
            EditorGUILayout.LabelField(string.Join(", ",pieces.GroupBy(p=>p.type).Select(g=>
                data[g.Key].name+(g.Count()==1?"":" ×"+g.Count()))),EditorStyles.wordWrappedMiniLabel);
            var request=new Playtest{slug=level.slug,pieces=pieces,uniform=uniform,unlock=unlock};
            var profile=request.MakeProfile(data);
            string ready=new Workbench(profile,level).Ready;
            if(ready!="") EditorGUILayout.HelpBox(ready,MessageType.Warning);
            EditorGUILayout.Space();
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Верстак",GUILayout.Height(32))) Start(request,LaunchPoint.Bench);
                if(GUILayout.Button("Маршрут",GUILayout.Height(32))) Start(request,LaunchPoint.Route);
            }
            using(new EditorGUI.DisabledScope(ready!=""))
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Заезд",GUILayout.Height(32))) Start(request,LaunchPoint.Drive);
                if(GUILayout.Button(data.FreeRoom(pieces).room.Title,GUILayout.Height(32))) Start(request,LaunchPoint.Room);
            }
            EditorGUILayout.HelpBox("Временный профиль. После остановки игры все правки исчезнут. Личный прогресс останется прежним.",MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        static void Start(Playtest request,LaunchPoint target)
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var forced=EditorSceneManager.playModeStartScene;
            if(forced && AssetDatabase.GetAssetPath(forced)!=WorkshopPreview.ScenePath)
            {
                Debug.LogWarning("Для Play Mode закреплена другая стартовая сцена. Выбери Workshop или сними закрепление.");
                return;
            }
            WorkshopPreview.Open();
            if(SceneManager.GetActiveScene().path!=WorkshopPreview.ScenePath) return;
            request.start=target;
            SessionState.SetString(Playtest.Key,JsonUtility.ToJson(request));
            try { EditorApplication.EnterPlaymode(); }
            catch { SessionState.EraseString(Playtest.Key); throw; }
        }
    }
}
