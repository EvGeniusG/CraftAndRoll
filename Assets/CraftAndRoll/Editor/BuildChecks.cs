using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CraftAndRoll.Editor
{
    public static class BuildChecks
    {
        static void Expect(bool ok,string reason)
        {
            if(!ok) throw new BuildFailedException(reason);
        }

        [MenuItem("Craft and Roll/Validate Project")]
        public static void Validate()
        {
            var scenePath=WorkshopPreview.ScenePath;
            Expect(EditorBuildSettings.scenes.Any(s=>s.enabled && s.path==scenePath),"Workshop is missing from Build Settings.");
            var content=CraftAndRollGame.LoadCatalog();
            Expect(content.campaign.Length>=64 && content.plans.Length>=15 && content.lab.Length>=3,"Incomplete content.");
            foreach(var level in content.entries.Values)
            {
                Expect(Assembly.Valid(level.start,level),"Invalid starting inventory • "+level.slug);
                Expect(Track.For(level,level.start).stars.Count==3,"Missing stars • "+level.slug);
            }
            var sprites=Resources.LoadAll<Sprite>("Interface").ToDictionary(s=>s.name);
            Expect(sprites.Count>=125 && sprites["ui-plate"].border.sqrMagnitude>0,"Reimport the sliced HUD sprites.");
            foreach(var id in new[]{"CraftSans","CraftSerif"})
                Expect(Art.Require<Font>("Fonts/"+id).HasCharacter('Я'),"Missing Cyrillic characters • "+id);
            foreach(var id in new[]{"tap","wind","star","engine","win","jump","toss","undo","boost","bump","crash","place","Night"})
                Expect(Art.Require<AudioClip>("Audio/"+id).length>0,"Empty audio clip • "+id);
            foreach(var shader in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/CraftAndRoll/Shaders"}))
            {
                string file=AssetDatabase.GUIDToAssetPath(shader);
                var asset=AssetDatabase.LoadAssetAtPath<Shader>(file);
                Expect(asset && !ShaderUtil.ShaderHasError(asset),"Shader errors • "+file);
            }
            int count=0;
            foreach(string path in Directory.GetFiles("Assets/CraftAndRoll/Resources/Models","*.glb"))
            {
                string id=Path.GetFileNameWithoutExtension(path);
                var prefab=Art.Require<GameObject>("Models/"+id);
                var filters=prefab.GetComponentsInChildren<MeshFilter>(true);
                Expect(filters.Length>0,"No meshes • "+id);
                foreach(var filter in filters)
                {
                    var renderer=filter.GetComponent<MeshRenderer>();
                    Expect(filter.sharedMesh && filter.sharedMesh.vertexCount>0,"Empty mesh • "+id);
                    Expect(renderer && renderer.sharedMaterial && renderer.sharedMaterial.shader,"Missing material • "+id);
                }
                count++;
            }
            Expect(count>=58,"Incomplete model library.");
            var scene=EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                var bootstrap=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<CraftAndRollGame>(true)).Single();
                Expect(bootstrap.Lens && bootstrap.WorkLight && bootstrap.Timber,"Missing Workshop scene bindings.");
                Expect(bootstrap.Lens.GetComponent<AudioListener>(),"Missing listener.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Debug.Log($"Craft & Roll • {content.entries.Count} routes, {count} models, {sprites.Count} sprites, scene validated.");
        }

        // Headless Editor check for resource loading, camera projections,
        // placement and the transition between the two 3D views.
        [MenuItem("Craft and Roll/Check First Ride")]
        public static void CheckFirstRide()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Run the check in Edit Mode.");
            var host=new GameObject("Validation") {hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var root=host.transform;
                var lens=Art.Group(root,"Camera").gameObject.AddComponent<Camera>();
                lens.enabled=false;
                var light=Art.Group(root,"Key").gameObject.AddComponent<Light>();
                light.enabled=false;
                var data=CraftAndRollGame.LoadCatalog();
                var timber=AssetDatabase.LoadAssetAtPath<Material>(ToyImporter.Materials+"paint.mat");
                using var stage=new Theatre(root,lens,light,timber,data);
                var game=new Session(new Progress(data),new Services(),stage);
                game.Resize(844,36,21);
                game.Frame(0);
                void Tap(Cmd cmd)
                {
                    var hit=game.ui.hits.First(h=>h.cmd==cmd);
                    var p=hit.box.Center;
                    if(hit.scroll)
                    {
                        game.ui.scroll=Mathf.Clamp(p.y-game.ui.window.h*.5f,0,game.ui.range);
                        game.Frame(.001f);
                        p=new Point(p.x,p.y+game.ui.window.y-game.ui.scroll);
                    }
                    Expect(game.ui.HitTest(p).cmd==cmd,"Obstructed control "+cmd);
                    Expect(p.x>0 && p.x<390 && p.y>0 && p.y<844,"Off-screen control "+cmd);
                    game.Down(1,p); game.Up(1,p); game.Frame(.016f);
                }
                Tap(Cmd.Mount);
                Expect(game.work.Ready=="","The first chassis should now roll.");
                Tap(Cmd.Start);
                for(int i=0;i<320 && !game.Suspended;i++) game.Frame(.1f);
                Expect(game.sheet==Sheet.Result && game.save.Stars==3,"First ride did not complete.");
                Tap(Cmd.Replay);
                Expect(game.mode==Mode.Replay,"Replay unavailable.");
                game.Act(Cmd.ToBench);
                game.Frame(.1f);
                Expect(game.trial==null && game.mode==Mode.Build,"The workshop did not reopen.");
                Debug.Log("Craft & Roll • camera, placement, first ride and replay passed.");
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
