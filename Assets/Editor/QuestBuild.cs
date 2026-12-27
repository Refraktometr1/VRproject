using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR.Features;

namespace TaikoRush.EditorTools
{
    public static class QuestBuild
    {
        public const string ProfilePath = "Assets/Settings/Build Profiles/Meta Quest.asset";
        static readonly string[] QuestFeatures =
        {
            "com.unity.openxr.feature.metaquest",
            "com.unity.openxr.feature.input.oculustouch",
            "com.unity.openxr.feature.input.metaquestplus",
            "com.unity.openxr.feature.input.metaquestpro"
        };

        [MenuItem("Taiko Rush/Build River APK")]
        public static void Build()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile == null || !profile.overrideGlobalScenes || profile.scenes.Length != 2 ||
                profile.scenes[0].path != "Assets/Scenes/Bootstrap.unity" ||
                profile.scenes[1].path != "Assets/Scenes/SakuraRiver.unity")
                throw new BuildFailedException("The Quest profile must start at Bootstrap and include SakuraRiver.");

            // Switching to generic Android can turn off Quest features before
            // BuildPlayer runs, even when given the correct scene profile.
            var temporary = new List<OpenXRFeature>();
            try
            {
                foreach (var id in QuestFeatures)
                {
                    var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, id);
                    if (!feature) throw new BuildFailedException($"Missing OpenXR feature {id}.");
                    if (feature.enabled) continue;
                    temporary.Add(feature);
                    feature.enabled = true;
                    if (!feature.enabled) throw new BuildFailedException($"Cannot enable {id}.");
                }
                BuildApk(profile);
            }
            finally
            {
                foreach (var feature in temporary) feature.enabled = false;
            }
        }

        static void BuildApk(BuildProfile profile)
        {
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = "Builds/TaikoRush-River.apk",
                options = Array.IndexOf(Environment.GetCommandLineArgs(), "-taikoDevelopment") >= 0
                    ? BuildOptions.Development : BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Quest build failed: " + report.summary.result);
            Debug.Log("[Taiko] Build ready: " + report.summary.outputPath);
        }
    }
}
