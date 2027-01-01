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
        /// <summary>Handy und PC eines Releases brauchen dieselbe Nummer, sonst bietet das Spiel sein eigenes Update an: GT_STAMP=yyMMddHH fuer beide Baue setzen.</summary>
        public static string Version => "0.44." + (System.Environment.GetEnvironmentVariable("GT_STAMP") ?? System.DateTime.Now.ToString("yyMMddHH"));

        [MenuItem("GT/Szene erzeugen")]
        public static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);   // Kamera/Licht baut das Spiel selbst
            new GameObject("GT").AddComponent<RaceGame>();
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;    // sonst fehlen die Dunst-Varianten im Build
            RenderSettings.ambientMode = AmbientMode.Trilight;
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
            Mat("Fern", "GT/Fern"); Mat("Lack", "GT/Lack"); Mat("Anzeige", "GT/Anzeige"); Mat("Unsichtbar", "GT/Unsichtbar");
            foreach (var n in new[] { "Boden", "Strasse", "Bau", "Pflanze", "Halm", "Himmel", "Kontakt", "Schein", "Ruecklicht", "Zaun", "Teilchen", "Spur", "Haus", "Schrift", "Bremse", "Scheinwerfer", "Scheibe" }) Mat(n, "GT/" + n);
            Mat("Wolken", "Hidden/GT/Wolken"); Mat("Strahlen", "Hidden/GT/Strahlen"); Mat("Nachbild", "Hidden/GT/Nachbild");
            // voller Helligkeitsumfang im sparsamen Format (32 Bit je Bildpunkt), auch auf dem Handy
            foreach (var bg in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android }) foreach (var ti in new[] { UnityEngine.Rendering.GraphicsTier.Tier1, UnityEngine.Rendering.GraphicsTier.Tier2, UnityEngine.Rendering.GraphicsTier.Tier3 })
            { var ts = UnityEditor.Rendering.EditorGraphicsSettings.GetTierSettings(bg, ti); if (ts.hdr && ts.hdrMode == UnityEngine.Rendering.CameraHDRMode.R11G11B10) continue; ts.hdr = true; ts.hdrMode = UnityEngine.Rendering.CameraHDRMode.R11G11B10; UnityEditor.Rendering.EditorGraphicsSettings.SetTierSettings(bg, ti, ts); }
            AssetDatabase.DeleteAsset(dir + "/Terrain.mat");
            // Spiegelung (ReflectionProbe zur Laufzeit) braucht Unitys Wuerfel-Shader im Build
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); var arr = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in new[] { "Hidden/CubeBlur", "Hidden/CubeCopy", "Hidden/CubeBlend" })
            {
                var sh = Shader.Find(n); bool da = !sh; for (int i = 0; i < arr.arraySize; i++) da |= arr.GetArrayElementAtIndex(i).objectReferenceValue == sh;
                if (!da) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; }
            }
            gs.ApplyModifiedProperties();
            Mat("Partikel", "Particles/Standard Unlit", "_ALPHABLEND_ON");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Szene, Shader-Materialien, Autos und gemeinsame Einstellungen (Windows und Android).</summary>
        public static void Prepare()
        {
            MakeScene();
            ShaderRefs();
            NaturBuild.Run();
            CarModels.RunAll(); CockpitBau.Run();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ballistik Studios";
            PlayerSettings.productName = "GT Rennen Mobile";
        }

        [MenuItem("GT/Windows-Build erstellen (Selbsttest)")]
        public static void BuildWindows()
        {
            MakeScene();
            ShaderRefs();
            NaturBuild.Run();
            CarModels.RunAll(); CockpitBau.Run();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ballistik Studios";
            PlayerSettings.productName = "GT Rennen";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.resizableWindow = true; PlayerSettings.bundleVersion = Version;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            QualitySettings.antiAliasing = 4;

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // GT_OUT=Test baut nach Builds/Test (z. B. waehrend das Spiel in Builds/GT laeuft)
            string outDir = Path.Combine(root, "Builds", System.Environment.GetEnvironmentVariable("GT_OUT") ?? "GT");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir)) File.Delete(f);
            foreach (var d in Directory.GetDirectories(outDir)) Directory.Delete(d, true);

            // GT_VULKAN=1: Testbau mit den Grafikschnittstellen der Handys (Vulkan; mit -force-glcore OpenGL)
            bool vk = System.Environment.GetEnvironmentVariable("GT_VULKAN") == "1";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, !vk);
            if (vk) PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore });
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "GTRennen.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, true);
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
