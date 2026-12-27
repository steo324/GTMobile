using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GT.EditorTools
{
    /// <summary>Android-APK. Batch: -executeMethod GT.EditorTools.BuildAndroid.Build  → Builds/Android/GTMobile.apk</summary>
    public static class BuildAndroid
    {
        [MenuItem("GT/Android-APK erstellen")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("BUILD FEHLGESCHLAGEN: Android Build Support ist nicht installiert (Unity Hub → Installs → Add modules).");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            BuildGame.Prepare();

            var nt = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(nt, "com.ballistikstudios.gtmobile");
            PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetManagedStrippingLevel(nt, ManagedStrippingLevel.Minimal);
            PlayerSettings.bundleVersion = "0.15." + System.DateTime.Now.ToString("yyMMddHH");
            PlayerSettings.Android.bundleVersionCode = int.Parse(System.DateTime.Now.ToString("yyMMddHH")) % 2000000000;
            EditorUserBuildSettings.buildAppBundle = false;

            string outDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Builds", "Android");
            Directory.CreateDirectory(outDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { BuildGame.ScenePath },
                locationPathName = Path.Combine(outDir, "GTMobile.apk"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"BUILD FEHLGESCHLAGEN: {report.summary.result}, {report.summary.totalErrors} Fehler");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"BUILD FERTIG: {outDir} ({report.summary.totalSize / 1048576} MB)");
        }
    }
}
