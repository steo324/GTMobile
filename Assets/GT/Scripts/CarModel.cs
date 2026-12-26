using UnityEngine;

namespace GT
{
    /// <summary>
    /// Haengt am aufbereiteten Auto-Prefab (Resources/Cars/&lt;id&gt;): wo die Raeder sitzen, Radius, Karosseriemasse,
    /// Lenkrad und Lackierungen. Radreihenfolge wie RaceCar.wheels: 0 vorn links, 1 vorn rechts, 2 hinten links, 3 hinten rechts.
    /// </summary>
    public class CarModel : MonoBehaviour
    {
        public string title;
        public string credit;
        public Vector3[] wheelCenters = new Vector3[4];
        public float wheelRadius = 0.33f;
        public Bounds body;
        public Transform[] wheels = new Transform[4];     // drehen + lenken (Pivot = Radmitte)
        public Transform[] knuckles = new Transform[4];   // nur lenken (Bremssattel usw.), darf leer sein
        public float powerScale = 1f;
        public float massKg = 1300f;
        public Vector3 eye = new Vector3(-0.37f, 0.95f, -0.25f);   // Fahrerauge (Cockpitkamera)

        public Transform steeringWheel;                   // dreht um steerAxis (lokal)
        public Vector3 steerAxis = Vector3.forward;

        public string paintMaterial;                      // Material mit der Lackierung
        public Texture skin;                              // Original-Lackiertextur
        public string skinProperty;
        public Texture2D[] liveries = new Texture2D[0];   // Farbvarianten (ohne Original)

        public string colorProperty;                      // Lack ohne Textur: Farbe umfaerben
        public float[] liveryHues = new float[0];

        public int LiveryCount => !string.IsNullOrEmpty(colorProperty) && liveryHues.Length > 0 ? liveryHues.Length : liveries.Length + 1;

        /// <summary>Lackierung waehlen: 0 = Original, 1.. = Farbvarianten.</summary>
        public void SetLivery(int index)
        {
            if (index <= 0) return;
            if (!string.IsNullOrEmpty(colorProperty) && liveryHues.Length > 0) { Recolor(index); return; }
            if (liveries.Length == 0 || string.IsNullOrEmpty(skinProperty)) return;
            var tex = liveries[(index - 1) % liveries.Length];
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].name.StartsWith(paintMaterial)) continue;
                    var m = new Material(mats[i]);
                    m.SetTexture(skinProperty, tex);
                    mats[i] = m; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Lackmaterial in einer Farbe aus liveryHues (Index 0 = Original); ein gemeinsames Material fuer alle Teile.</summary>
        void Recolor(int index)
        {
            float hue = liveryHues[index % liveryHues.Length];
            if (hue < 0) return;
            Material shared = null;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].name.StartsWith(paintMaterial)) continue;
                    if (!shared)
                    {
                        shared = new Material(mats[i]);
                        Color c = mats[i].GetColor(colorProperty);
                        // Weiss/Gelb heller, sonst kraeftig
                        float s = hue > 0.1f && hue < 0.2f ? 0.85f : 0.8f, v = hue > 0.6f && hue < 0.7f ? 0.55f : 0.8f;
                        Color n = Color.HSVToRGB(hue, s, v); n.a = c.a;
                        shared.SetColor(colorProperty, n);
                    }
                    mats[i] = shared; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
