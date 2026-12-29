using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Tauscht nach dem Lackieren die Materialien des Modells: Karosserie bekommt GT/Lack mit Klarlack, Fenster GT/Scheibe. Beide spiegeln die Umgebung (GTSpiegel.cginc).</summary>
    public static class Klarlack
    {
        static readonly Dictionary<Material, Material> glas = new Dictionary<Material, Material>();
        public static bool IstGlas(string n) => n.StartsWith("Glas") || n.StartsWith("EXT_Windows") || n.StartsWith("UCB_Lights_and_Glass_T");

        public static void An(CarModel model)
        {
            if (!model) return; Material scheibe = Resources.Load<Material>("ShaderRefs/Scheibe"); var lack = new Dictionary<Material, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (!m || m.shader.name.StartsWith("GT/")) continue;
                    if (!string.IsNullOrEmpty(model.paintMaterial) && m.name.StartsWith(model.paintMaterial) && m.HasProperty("baseColorFactor"))
                    {
                        if (!lack.TryGetValue(m, out var k)) lack[m] = k = Sponsoren.Lack(m, model.body);
                        ms[i] = k; ch = true;
                    }
                    else if (scheibe && IstGlas(m.name))
                    {
                        if (!glas.TryGetValue(m, out var g) || !g)
                        {
                            glas[m] = g = new Material(scheibe) { name = m.name }; if (m.HasProperty("baseColorFactor")) g.SetColor("_Color", m.GetColor("baseColorFactor"));
                            if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture")) { g.mainTexture = m.GetTexture("baseColorTexture"); g.mainTextureScale = m.GetTextureScale("baseColorTexture"); g.mainTextureOffset = m.GetTextureOffset("baseColorTexture"); }
                            Debug.Log($"[Scheibe] {m.name}: Farbe {g.color}, Bild {(g.mainTexture ? g.mainTexture.name : "-")}, Reihenfolge {m.renderQueue}");
                        }
                        ms[i] = g; ch = true;
                    }
                }
                if (ch) r.sharedMaterials = ms;
            }
        }
    }
}
