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

        public float[] roof = new float[0];               // Dachhoehe ueber dem Auge bei Sitz -0,2 .. +0,2 m (Schritt 0,1); 99 = offen

        public float RoofAt(float fwd)
        {
            if (roof.Length < 2) return 99f;
            float f = Mathf.Clamp((fwd + 0.2f) / 0.1f, 0, roof.Length - 1.001f);
            int i = (int)f;
            return Mathf.Min(roof[i], roof[i + 1]);
        }

        /// <summary>Teil, das bei Unfaellen abreissen kann; Mesh in Autokoordinaten.</summary>
        [System.Serializable] public class Piece { public string name; public Transform t; public Bounds b; }
        public Piece[] pieces = new Piece[0];

        /// <summary>Stueck der geschlossenen Karosserie, das abreissen oder zersplittern kann: Dreiecke (Startindex + Untermesh * 2^22) im Netz "Karosserie". "+Haube" verschwindet zusammen mit dem Teil "Haube".</summary>
        [System.Serializable] public class Zone { public string name; public Bounds b; public int[] tris; }
        public Zone[] zonen = new Zone[0]; public const int Bit = 22;
        public MeshRenderer rohbau; public bool motorDa, motorVorn;      // Motor, Radhaeuser, Tuerrahmen (Editor/TeileBau.cs); sichtbar erst, wenn etwas fehlt

        /// <summary>Rohbau zeigen; die Tuerrahmen nur dort, wo die Tuer fehlt.</summary>
        public void ZeigeRohbau(bool links, bool rechts)
        {
            if (!rohbau) return;
            rohbau.enabled = true; var m = rohbau.sharedMaterials; if (m.Length < 3) return;
            var weg = Resources.Load<Material>("ShaderRefs/Unsichtbar"); m[1] = links ? m[0] : weg; m[2] = rechts ? m[0] : weg; rohbau.sharedMaterials = m;
        }

        /// <summary>Netz ohne die markierten Dreiecke (weg[Untermesh][Dreieck]).</summary>
        public static void Ausschneiden(Mesh ziel, Mesh quelle, int s, System.Collections.BitArray weg)
        {
            var t = quelle.GetTriangles(s); var neu = new System.Collections.Generic.List<int>(t.Length);
            for (int k = 0; k < t.Length; k += 3) if (!weg[k / 3]) { neu.Add(t[k]); neu.Add(t[k + 1]); neu.Add(t[k + 2]); }
            ziel.SetTriangles(neu, s, false);
        }

        public Transform steeringWheel;                   // dreht um steerAxis (lokal)
        public Vector3 steerAxis = Vector3.forward;

        public Vector3 innenOrt; public Quaternion innenDreh = Quaternion.identity; public float innenMass = 1;   // Lage des neuen Innenraums (Cockpit.cs)

        public Mesh[] fern = new Mesh[0];                 // grobe Netze fuer entfernte Autos (Editor/FernBau.cs)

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
            if (!string.IsNullOrEmpty(colorProperty) && liveryHues.Length > 0) { SetPaint(LiveryPaint(index)); return; }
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

        Color LiveryPaint(int index)
        {
            float hue = liveryHues[index % liveryHues.Length];
            // Weiss/Gelb heller, sonst kraeftig
            return Color.HSVToRGB(Mathf.Max(0, hue), hue > 0.1f && hue < 0.2f ? 0.85f : 0.8f, hue > 0.6f && hue < 0.7f ? 0.55f : 0.8f);
        }

        /// <summary>Lack umfaerben; ein gemeinsames Material fuer alle Teile.</summary>
        public void SetPaint(Color n)
        {
            if (string.IsNullOrEmpty(colorProperty)) return;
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
                        n.a = mats[i].GetColor(colorProperty).a;
                        shared.SetColor(colorProperty, n);
                    }
                    mats[i] = shared; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
