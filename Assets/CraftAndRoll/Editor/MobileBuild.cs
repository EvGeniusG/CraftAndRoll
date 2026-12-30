using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CraftAndRoll.Editor
{
    public static class MobileBuild
    {
        internal static bool PlayRequested { get; private set; }

        [MenuItem("Craft and Roll/Build/Android APK (offline)")]
        public static void Android() => Build(BuildTarget.Android,"CraftAndRoll.apk");

        [MenuItem("Craft and Roll/Build/Android AAB (Play services)")]
        public static void GooglePlay() => Build(BuildTarget.Android,"CraftAndRoll-Play.aab",true);

        [MenuItem("Craft and Roll/Build/iOS Xcode (offline)")]
        public static void IOS() => Build(BuildTarget.iOS,"iOS");

        static void Build(BuildTarget target,string file,bool play=false)
        {
            if(EditorUserBuildSettings.activeBuildTarget!=target)
                throw new BuildFailedException($"Switch the active Build Profile to {target} first, or start Unity with -buildTarget {target}.");
            if(!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target),target))
                throw new BuildFailedException("Install Unity Build Support for "+target);
#if !UNITY_ANDROID
            if(play) throw new BuildFailedException("Switch to the Android build profile before building the Play channel.");
#endif
            if(play && !File.Exists("Tools/Play/Channel.java"))
                throw new BuildFailedException("Missing Tools/Play/Channel.java");
            bool bundle=EditorUserBuildSettings.buildAppBundle;
            bool export=EditorUserBuildSettings.exportAsGoogleAndroidProject;
            WorkshopPreview.Clear();
            try
            {
                BuildChecks.Validate();
                if(target==BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle=play;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
                }
                Directory.CreateDirectory("Builds");
                PlayRequested=play;
                var options=new BuildPlayerOptions
                {
                    scenes=new[]{ WorkshopPreview.ScenePath },
                    locationPathName=Path.Combine("Builds",file),
                    target=target,
                    extraScriptingDefines=play?new[]{"CRAFT_PLAY"}:Array.Empty<string>(),
                    options=BuildOptions.StrictMode
                };
                var report=BuildPipeline.BuildPlayer(options);
                if(report==null || report.summary.result!=BuildResult.Succeeded)
                    throw new BuildFailedException($"Failed to build {file}. See Editor.log.");
                Debug.Log($"Craft & Roll • {report.summary.outputPath} ({report.summary.totalSize/1048576.0:F1} MiB)");
            }
            finally
            {
                PlayRequested=false;
                if(target==BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle=bundle;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject=export;
                }
                WorkshopPreview.Refresh();
            }
        }
    }

#if UNITY_ANDROID
    public sealed class PlayGradle : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder=>100;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string source=MobileBuild.PlayRequested?
                File.ReadAllText(Path.Combine(Application.dataPath,"../Tools/Play/Channel.java")):null;
            PlayExport.Apply(path,source,Environment.GetEnvironmentVariable);
        }
    }
#endif
}
