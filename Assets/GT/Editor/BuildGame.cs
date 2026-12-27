using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT.EditorTools
{
    /// <summary>Menue "GT": Szene erzeugen und Windows-Build. Batch: -executeMethod GT.EditorTools.BuildGame.BuildWindows</summary>
    public static class BuildGame
    {
        public const string ScenePath = "Assets/GT/GT.unity";

        [MenuItem("GT/Szene erzeugen")]
        public static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);   // Kamera/Licht baut das Spiel selbst
            new GameObject("GT").AddComponent<RaceGame>();
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>
        /// Das Spiel baut seine Materialien zur Laufzeit (Shader.Find). Damit die Shader samt benoetigter Varianten im
        /// Build landen, liegt pro Fall ein Material in Resources (statt "Always Included", das alle Varianten kompiliert).
        /// </summary>
        static void ShaderRefs()
        {
            const string dir = "Assets/GT/Resources/ShaderRefs";
            Directory.CreateDirectory(dir);
            void Mat(string name, string shader, params string[] keywords)
            {
                var sh = Shader.Find(shader);
                if (!sh) { Debug.LogWarning("Shader fehlt: " + shader); return; }
                string p = $"{dir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
                m.shader = sh;
                m.shaderKeywords = keywords;
                m.enableInstancing = true;
                if (shader == "Particles/Standard Unlit") { m.SetFloat("_Mode", 2); m.renderQueue = 3000; }
                EditorUtility.SetDirty(m);
            }
            Mat("Standard", "Standard");
            Mat("StandardTex", "Standard");
            Mat("StandardEmission", "Standard", "_EMISSION");
            Mat("StandardNormal", "Standard", "_NORMALMAP");
            Mat("Lack", "GT/Lack");
            Mat("Terrain", "Nature/Terrain/Standard");
            Mat("Partikel", "Particles/Standard Unlit", "_ALPHABLEND_ON");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Szene, Shader-Materialien, Autos und gemeinsame Einstellungen (Windows und Android).</summary>
        public static void Prepare()
        {
            MakeScene();
            ShaderRefs();
            CarModels.RunAll();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ballistik Studios";
            PlayerSettings.productName = "GT Rennen Mobile";
        }

        [MenuItem("GT/Windows-Build erstellen (Selbsttest)")]
        public static void BuildWindows()
        {
            MakeScene();
            ShaderRefs();
            CarModels.RunAll();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ballistik Studios";
            PlayerSettings.productName = "GT Rennen";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            QualitySettings.antiAliasing = 4;

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // GT_OUT=Test baut nach Builds/Test (z. B. waehrend das Spiel in Builds/GT laeuft)
            string outDir = Path.Combine(root, "Builds", System.Environment.GetEnvironmentVariable("GT_OUT") ?? "GT");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir)) File.Delete(f);
            foreach (var d in Directory.GetDirectories(outDir)) Directory.Delete(d, true);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "GTRennen.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"BUILD FEHLGESCHLAGEN: {report.summary.result}, {report.summary.totalErrors} Fehler");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            foreach (var d in Directory.GetDirectories(outDir, "*DoNotShip*")) Directory.Delete(d, true);
            Debug.Log("BUILD FERTIG: " + outDir);
        }
    }
}
