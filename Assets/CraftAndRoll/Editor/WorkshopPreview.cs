using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace CraftAndRoll.Editor
{
    // A non-serialized view of the actual workshop for artists. Never creates
    // files or a SaveGame and is removed before Play Mode or a player build.
    [InitializeOnLoad]
    static class WorkshopPreview
    {
        public const string ScenePath="Assets/CraftAndRoll/Scenes/Workshop.unity";
        static GameObject instance;
        static int plan,look;
        static string[] plans,uniforms;
        static WorkshopPreview()
        {
            if(Application.isBatchMode) return;
            EditorSceneManager.sceneOpened+=OnOpened;
            EditorSceneManager.sceneClosing+=OnClosing;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.ExitingEditMode) Clear();
                if(state==PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseString(Playtest.Key);
                    Refresh();
                }
            };
            AssemblyReloadEvents.beforeAssemblyReload+=Clear;
            Refresh();
        }
        static void OnOpened(Scene scene,OpenSceneMode mode) { if(scene.path==ScenePath) Refresh(); }
        static void OnClosing(Scene scene,bool removing) { if(scene.path==ScenePath) Clear(); }
        public static void Refresh()
        {
            EditorApplication.delayCall-=Create;
            EditorApplication.delayCall+=Create;
        }
        static void Create()
        {
            if(Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            if(EditorApplication.isCompiling || EditorApplication.isUpdating) { Refresh(); return; }
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath || !scene.isLoaded) return;
            Clear();
            var data=CraftAndRollGame.LoadCatalog();
            plans=new[]{"Первый заезд"}.Concat(data.plans.Select(l=>l.name)).ToArray();
            uniforms=data.uniforms.Select(l=>l.name).ToArray();
            plan=Mathf.Clamp(plan,0,plans.Length-1);
            look=Mathf.Clamp(look,0,uniforms.Length-1);
            instance=new GameObject("Editor only • Workshop") { hideFlags=HideFlags.HideAndDontSave };
            try
            {
                CraftAndRollGame.Preview(instance.transform,plan-1,look);
                foreach(var t in instance.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags=HideFlags.HideAndDontSave;
                SceneView.RepaintAll();
            }
            catch { Clear(); throw; }
        }
        public static void Clear()
        {
            EditorApplication.delayCall-=Create;
            if(instance) Object.DestroyImmediate(instance);
            instance=null;
        }

        public static void Picker()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Предпросмотр мастерской",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Здесь можно примерить чертёж и форму без запуска игры. Сохранение игрока не меняется.",MessageType.Info);
            if(plans!=null)
            {
                EditorGUI.BeginChangeCheck();
                plan=EditorGUILayout.Popup("Машина",plan,plans);
                look=EditorGUILayout.Popup("Пилот",look,uniforms);
                if(EditorGUI.EndChangeCheck()) Refresh();
            }
            if(GUILayout.Button("Испытать машину на трассе…")) PlaytestWindow.ShowPicker(plan,look);
            if(GUILayout.Button(instance?"Скрыть предпросмотр":"Показать предпросмотр"))
            {
                if(instance) Clear();
                else Refresh();
            }
        }
        [MenuItem("Craft and Roll/Open Workshop")]
        internal static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(SceneManager.GetActiveScene().path!=ScenePath)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            Refresh();
            var driver=Object.FindFirstObjectByType<CraftAndRollGame>();
            if(driver) Selection.activeGameObject=driver.gameObject;
            if(SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.LookAt(new Vector3(0,.15f,0),Quaternion.Euler(16.9f,-21.43f,0),4,true,true);
        }
    }

    [CustomEditor(typeof(CraftAndRollGame))]
    sealed class WorkshopInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if(!EditorApplication.isPlayingOrWillChangePlaymode) WorkshopPreview.Picker();
        }
    }
}
