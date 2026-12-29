using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GT.EditorTools
{
    /// <summary>Macht aus den Innenraeumen (CarModels/Innen/*.glb) Prefabs mit PBR-Materialien. Materialname: I_&lt;Textur&gt;_&lt;Farbe&gt;.</summary>
    public static class CockpitBau
    {
        const string Quelle = "Assets/GT/CarModels/Innen", Tex = "Assets/GT/Innen/Tex", Ziel = "Assets/GT/Resources/Cockpits", Mats = "Assets/GT/Innen/Mats";
        // Textur, Kacheln je Meter, Rauheit dazu, Tiefe, Schimmer
        static readonly Dictionary<string, (string t, float k, float r, float n, float f)> Art = new Dictionary<string, (string, float, float, float, float)>
        {
            ["Leder"] = ("Leder", 14f, 0, 0.75f, 0), ["Kunststoff"] = ("Kunststoff", 14f, 0, 0.7f, 0), ["Alcantara"] = ("Alcantara", 16f, 0, 0.55f, 1), ["Carbon"] = ("Carbon", 20f, -0.10f, 0.5f, 0),
            ["Metall"] = ("Metall", 6f, 0, 0.5f, 0), ["Teppich"] = ("Teppich", 12f, 0, 1f, 0.5f), ["Gurt"] = ("Gurt", 20f, 0, 0.7f, 0), ["Glanz"] = ("Metall", 3f, -0.24f, 0.05f, 0), ["Spiegel"] = ("Metall", 1f, -0.32f, 0, 0), ["Licht"] = ("Kunststoff", 6f, 0, 0.1f, 0),
        };

        public static void Run()
        {
            foreach (var f in Directory.GetFiles(Tex, "*.png"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); if (!ti) continue;
                if (ti.sRGBTexture || ti.maxTextureSize != 1024 || ti.anisoLevel != 4) { ti.sRGBTexture = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
            }
            Directory.CreateDirectory(Ziel); Directory.CreateDirectory(Mats); AssetDatabase.Refresh();
            var sh = Shader.Find("GT/Innen"); var da = new Dictionary<string, Material>(); int n = 0;
            foreach (var f in Directory.GetFiles(Quelle, "*.glb"))
            {
                string p = f.Replace('\\', '/'), id = Path.GetFileNameWithoutExtension(p).Replace("_Innen", ""); var src = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (!src) { Debug.LogError("[Cockpit] fehlt: " + p); continue; }
                var g = Object.Instantiate(src); g.name = id;
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = Mat(ms[i], sh, da); r.sharedMaterials = ms;
                }
                PrefabUtility.SaveAsPrefabAsset(g, $"{Ziel}/{id}.prefab"); Object.DestroyImmediate(g); n++;
            }
            var az = AssetDatabase.LoadAssetAtPath<Material>("Assets/GT/Resources/ShaderRefs/Anzeige.mat"); if (az) { az.SetTexture("_Zeichen", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/Zeichen.png")); EditorUtility.SetDirty(az); }
            AssetDatabase.SaveAssets(); Debug.Log($"[Cockpit] {n} Innenraeume, {da.Count} Materialien");
        }

        static Material Mat(Material src, Shader sh, Dictionary<string, Material> da)
        {
            string n = src ? src.name.Split('.')[0] : ""; if (da.TryGetValue(n, out var m)) return m;
            if (n == "A_Zeiger") { m = new Material(Shader.Find("GT/Anzeige")); m.SetFloat("_Art", 6); }
            else if (n.StartsWith("A_")) return AssetDatabase.LoadAssetAtPath<Material>("Assets/GT/Resources/ShaderRefs/Anzeige.mat");
            else
            {
                var t = n.Split('_'); if (t.Length < 3 || !Art.TryGetValue(t[1], out var a)) { Debug.LogError("[Cockpit] unbekanntes Material " + n); return src; }
                m = new Material(sh); m.SetColor("_Color", src.GetColor("baseColorFactor").gamma); m.SetFloat("_Metallic", t[1] == "Metall" || t[1] == "Spiegel" ? 1 : 0); m.SetTexture("_Karte", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{a.t}.png"));
                m.SetFloat("_Kachel", a.k); m.SetFloat("_Rauh", a.r); m.SetFloat("_Tiefe", a.n); m.SetFloat("_Flausch", a.f); m.SetFloat("_Leucht", t[1] == "Licht" ? 1 : 0);
            }
            string p = $"{Mats}/{n}.mat"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return da[n] = m;
        }
    }
}
