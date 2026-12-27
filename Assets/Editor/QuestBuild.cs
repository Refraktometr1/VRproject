using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TaikoRush.EditorTools
{
    public static class QuestBuild
    {
        public const string ProfilePath = "Assets/Settings/Build Profiles/Meta Quest.asset";

        [MenuItem("Taiko Rush/Build Phase 1 APK")]
        public static void Build()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile == null || !profile.overrideGlobalScenes || profile.scenes.Length != 2 ||
                profile.scenes[0].path != "Assets/Scenes/Bootstrap.unity" ||
                profile.scenes[1].path != "Assets/Scenes/SakuraRiver.unity")
                throw new BuildFailedException("The Quest profile must start at Bootstrap and include SakuraRiver.");

            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = "Builds/TaikoRush-Phase1.apk",
                options = Array.IndexOf(Environment.GetCommandLineArgs(), "-taikoDevelopment") >= 0
                    ? BuildOptions.Development : BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Quest build failed: " + report.summary.result);
            Debug.Log("[Taiko] Build ready: " + report.summary.outputPath);
        }
    }
}
