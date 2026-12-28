using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Haelt grosse Felder bezahlbar: nur die naechsten Autos haben das volle Modell, Ton und genaue Physik. Alle anderen zeigen ein grobes Netz
    /// (CarModel.fern) aus zwei Zeichenaufrufen und rechnen mit weniger Unterschritten (RaceCar.einfach).
    /// </summary>
    public class Feld : MonoBehaviour
    {
        public class Wagen
        {
            public RaceCar car; public bool ich; public float d; public int stufe = -1;       // 0 voll, 1 grob, 2 sehr grob
            public Renderer[] voll; public MeshRenderer bild; public MeshFilter netz; public Mesh[] fern; public CarAudio ton; public AudioSource quelle; public bool laut = true;
        }
        public static Feld Aktuell;
        public readonly List<Wagen> wagen = new List<Wagen>();
        readonly List<Wagen> nah = new List<Wagen>();
        public int volle; float naechste;
        public static int MaxVoll => Grafik.Stufe switch { 0 => 5, 1 => 8, 2 => 11, _ => 16 };
        const int MaxTon = 8;

        void Awake() { Aktuell = this; }
        public void Leeren() { wagen.Clear(); naechste = 0; }
        public void Dazu(RaceCar car, bool ich)
        {
            var m = car.GetComponentInChildren<CarModel>(); var w = new Wagen { car = car, ich = ich, ton = car.GetComponent<CarAudio>(), quelle = car.GetComponent<AudioSource>() };
            if (!ich && m && m.fern.Length == 2 && m.fern[0] && Landschaft.Moeglich)
            {
                w.voll = m.GetComponentsInChildren<Renderer>(true); w.fern = m.fern;
                var g = new GameObject("Fern") { layer = 2 }; g.transform.SetParent(m.transform, false); w.netz = g.AddComponent<MeshFilter>(); w.netz.sharedMesh = m.fern[1]; w.bild = g.AddComponent<MeshRenderer>();
                Material lack = null; foreach (var r in w.voll) { foreach (var x in r.sharedMaterials) if (x && !string.IsNullOrEmpty(m.paintMaterial) && x.name.StartsWith(m.paintMaterial)) { lack = x; break; } if (lack) break; }
                lack = lack ? Sponsoren.Lack(lack, m.body) : new Material(Resources.Load<Material>("ShaderRefs/Lack")); lack.SetFloat("_Heil", 1); lack.SetFloat("_CullMode", 0);
                w.bild.sharedMaterials = new[] { lack, Resources.Load<Material>("ShaderRefs/Fern") }; w.bild.enabled = false; g.AddComponent<Wegwerfen>().mat = lack;
            }
            wagen.Add(w);
        }
        class Wegwerfen : MonoBehaviour { public Material mat; void OnDestroy() { if (mat) Destroy(mat); } }

        void LateUpdate()
        {
            if (Time.unscaledTime < naechste && naechste - Time.unscaledTime < 1) return;
            naechste = Time.unscaledTime + 0.12f; Ordnen();
        }

        public void Ordnen()
        {
            var k = Camera.main; if (!k) return; var ort = k.transform.position; Vector3 spieler = ort; nah.Clear();
            foreach (var w in wagen) if (w.ich && w.car) spieler = w.car.transform.position;
            for (int i = wagen.Count - 1; i >= 0; i--)
            {
                var w = wagen[i]; if (!w.car) { wagen.RemoveAt(i); continue; }
                var p = w.car.transform.position; w.d = Mathf.Sqrt(Mathf.Min((p - ort).sqrMagnitude, (p - spieler).sqrMagnitude)) * (w.stufe == 0 ? 0.88f : 1); if (w.ich) w.d = -1; nah.Add(w);
            }
            nah.Sort(Naeher); volle = 0; int max = MaxVoll;
            for (int i = 0; i < nah.Count; i++)
            {
                var w = nah[i]; bool gross = nah.Count > 12;
                w.car.einfach = gross && !w.ich && w.d > 45f;
                // die genaue Kollisionssuche ist teuer; bei 120 Hz und 4,5 m langen Autos reicht sie im grossen Feld fuer den Spieler
                if (w.car.rb) { var art = gross && !w.ich ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic; if (w.car.rb.collisionDetectionMode != art) w.car.rb.collisionDetectionMode = art; }
                bool laut = w.ich || i <= MaxTon; if (laut != w.laut && w.ton) { w.laut = laut; w.ton.enabled = laut; if (w.quelle) w.quelle.mute = !laut; }
                int s = w.bild == null || i <= max && w.d < 110f ? 0 : w.d < 60f ? 1 : 2; if (s == 0) volle++;
                if (s == w.stufe) continue;
                if (w.bild != null)
                {
                    if (s > 0) w.netz.sharedMesh = w.fern[s - 1];
                    if (s == 0 != (w.stufe == 0) || w.stufe < 0) { w.bild.enabled = s > 0; foreach (var r in w.voll) if (r) r.forceRenderingOff = s > 0; }
                }
                w.stufe = s; w.car.fern = s > 0;
            }
        }
        static readonly System.Comparison<Wagen> Naeher = (a, b) => a.d.CompareTo(b.d);
    }
}
