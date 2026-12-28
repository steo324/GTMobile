using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Scheinwerfer, Rueck- und Bremslichter eines Autos. Ein harter Treffer an der Lampe loescht sie bis zur Reparatur.</summary>
    public class Lichter : MonoBehaviour
    {
        /// <summary>Lampenmitte aus dem Modell: x Abstand zur Mitte, y ueber dem Boden, z ab Radmitte, dann halbe Breite und Hoehe; zuerst vorn, dann hinten.</summary>
        static readonly Dictionary<string, float[]> Orte = new Dictionary<string, float[]>
        {
            ["Kompakt"] = new[] { .53f, .655f, 1.93f, .13f, .07f, .47f, .95f, -1.98f, .26f, .08f }, ["Mieze"] = new[] { .53f, .655f, 1.93f, .13f, .07f, .47f, .95f, -1.98f, .26f, .08f },
            ["Sport"] = new[] { .66f, .75f, 1.75f, .08f, .06f, .68f, .97f, -1.95f, .12f, .08f }, ["KompaktCup"] = new[] { .525f, .645f, 1.89f, .12f, .07f, .66f, .71f, -1.84f, .09f, .11f },
            ["Roadster"] = new[] { .58f, .53f, 1.71f, .10f, .06f, .61f, .69f, -1.64f, .12f, .06f }, ["Muscle"] = new[] { .69f, .635f, 1.95f, .08f, .08f, .57f, .675f, -2.40f, .11f, .07f },
            ["MuscleS"] = new[] { .61f, .655f, 2.31f, .12f, .05f, .52f, .77f, -2.65f, .24f, .025f }, ["Limousine"] = new[] { .50f, .595f, 2.04f, .15f, .045f, .54f, .64f, -2.11f, .20f, .05f },
            ["Coupe"] = new[] { .555f, .645f, 1.99f, .12f, .05f, .52f, .80f, -2.22f, .20f, .06f }, ["Tuner"] = new[] { .58f, .58f, 1.81f, .12f, .05f, .64f, .775f, -2.10f, .10f, .07f },
            ["Mittelmotor"] = new[] { .575f, .615f, 1.83f, .12f, .045f, .50f, .73f, -2.14f, .22f, .05f }, ["Keil"] = new[] { .645f, .425f, 2.17f, .075f, .045f, .40f, .54f, -1.99f, .16f, .05f },
            ["Rosso"] = new[] { .54f, .39f, 2.24f, .14f, .05f, .57f, .69f, -2.14f, .06f, .06f }, ["Klassik"] = new[] { .65f, .565f, 1.62f, .08f, .08f, .56f, .60f, -1.78f, .05f, .05f },
            ["Boxer"] = new[] { .585f, .62f, 1.77f, .11f, .07f, .59f, .72f, -1.79f, .13f, .06f }, ["Phoenix"] = new[] { .555f, .57f, 1.97f, .17f, .04f, .57f, .84f, -2.29f, .22f, .05f },
            ["Rallye"] = new[] { .475f, .585f, 1.96f, .15f, .055f, .59f, .74f, -2.08f, .14f, .07f }, ["Drift"] = new[] { .44f, .545f, 1.85f, .13f, .05f, .46f, .61f, -2.06f, .20f, .05f },
            ["Knirps"] = new[] { .50f, .60f, 1.44f, .075f, .075f, .455f, .535f, -1.48f, .03f, .03f }, ["Porsche992"] = new[] { .66f, .64f, 1.72f, .10f, .06f, .55f, .635f, -2.12f, .24f, .035f },
            ["Hyper"] = new[] { .635f, .655f, 2.10f, .16f, .03f, .57f, .965f, -1.54f, .24f, .025f }, ["Prototyp"] = new[] { .76f, .455f, 2.11f, .11f, .08f, .72f, .49f, -2.43f, .15f, .02f },
            ["Formel"] = new[] { .10f, .40f, 2.30f, .04f, .03f, .025f, .26f, -2.30f, .025f, .04f }, ["Maunz"] = new[] { .715f, .52f, .95f, .08f, .07f, .53f, .835f, -1.24f, .10f, .08f },
        };
        const float Boden = -0.09f;       // Nullpunkt des Autos liegt 9 cm ueber dem Boden

        public static readonly List<Lichter> Alle = new List<Lichter>();
        public RaceCar car; public Vector3 vorn, hinten; public Vector2 massV, massH; public bool kaputtL, kaputtR; public float brems, abstand;
        Light strahl;

        public static Lichter An(RaceCar c, string id)
        {
            var l = c.gameObject.AddComponent<Lichter>(); l.car = c;
            if (!Orte.TryGetValue(id, out var o)) o = Orte["Kompakt"];
            l.vorn = new Vector3(o[0], o[1] + Boden, o[2]); l.massV = new Vector2(o[3], o[4]); l.hinten = new Vector3(o[5], o[6] + Boden, o[7]); l.massH = new Vector2(o[8], o[9]);
            return l;
        }
        public static bool Bekannt(string id) => Orte.ContainsKey(id);
        void OnEnable() => Alle.Add(this);
        void OnDisable() => Alle.Remove(this);

        public void Treffer(Vector3 lp, float dv)
        {
            if (dv < 7f || lp.z < vorn.z - 0.9f) return;
            float reich = 0.35f + dv * 0.02f;
            if (Mathf.Abs(lp.x + vorn.x) < reich) kaputtL = true;
            if (Mathf.Abs(lp.x - vorn.x) < reich) kaputtR = true;
        }
        public void Heil() { kaputtL = kaputtR = false; }
        public int Heile => (kaputtL ? 0 : 1) + (kaputtR ? 0 : 1);

        /// <summary>Unitys Lampe beleuchtet nur Autos (Landschaft rechnet selbst, siehe GTLicht.cginc).</summary>
        public void AufAutos(bool an)
        {
            if (an && !strahl)
            {
                var g = new GameObject("Scheinwerfer"); g.transform.SetParent(transform, false); g.transform.localPosition = new Vector3(0, vorn.y, vorn.z + 0.1f); g.transform.localRotation = Quaternion.Euler(1.5f, 0, 0);
                strahl = g.AddComponent<Light>(); strahl.type = LightType.Spot; strahl.range = 55; strahl.spotAngle = 62; strahl.innerSpotAngle = 14; strahl.color = new Color(1f, 0.97f, 0.90f);
                strahl.shadows = LightShadows.None; strahl.renderMode = LightRenderMode.ForcePixel; strahl.cullingMask = 1 << 2;
            }
            if (strahl) { strahl.enabled = an; if (an) strahl.intensity = 0.22f * Heile; }
        }
    }

    /// <summary>Sammelt jedes Bild die Lampen: die naechsten als Lichtquellen fuer Landschaft und Lichtstrahlen, alle als leuchtende Punkte.</summary>
    public class Lichtanlage : MonoBehaviour
    {
        public const int Max = 8, MaxMast = 6;
        public int lampen, masten, punkte;
        readonly Vector4[] p = new Vector4[Max], f = new Vector4[Max], r = new Vector4[Max], mp = new Vector4[MaxMast], mf = new Vector4[MaxMast];
        readonly List<Lichter> nah = new List<Lichter>(); readonly List<Mast> mnah = new List<Mast>();
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Vector4> mass = new List<Vector4>(); readonly List<Color> col = new List<Color>(); readonly List<int> tri = new List<int>();
        Gefuehl gefuehl; Mesh netz; Material mat; Vector3 kam;
        public static List<Mast> Masten = new List<Mast>();
        public struct Mast { public Vector3 kopf, ziel; }

        static readonly System.Comparison<Lichter> Naeher = (a, b) => a.abstand.CompareTo(b.abstand);
        System.Comparison<Mast> mastNaeher;

        void LateUpdate()
        {
            var c = Camera.main; if (!c || !Landschaft.Moeglich) return;
            if (!mat)
            {
                var m = Resources.Load<Material>("ShaderRefs/Schein"); if (!m) return;
                mat = new Material(m); netz = new Mesh { name = "Lampen" }; netz.MarkDynamic(); mastNaeher = (a, b) => (a.kopf - kam).sqrMagnitude.CompareTo((b.kopf - kam).sqrMagnitude);
            }
            kam = c.transform.position; bool nacht = Umwelt.Nacht; v.Clear(); uv.Clear(); mass.Clear(); col.Clear(); tri.Clear(); nah.Clear(); lampen = 0; masten = 0;
            foreach (var l in Lichter.Alle)
            {
                if (!l.car) continue;
                l.abstand = (l.transform.position - kam).sqrMagnitude; if (l.car.damage && l.car.damage.player) l.abstand = -1;
                nah.Add(l); l.brems = Mathf.MoveTowards(l.brems, (l.car.gear < 0 ? l.car.throttleIn : l.car.inputLocked ? 1 : l.car.brakeIn) > 0.04f ? 1 : 0, Time.unscaledDeltaTime * 14);
            }
            nah.Sort(Naeher); if (!gefuehl) gefuehl = GetComponent<Gefuehl>();
            int stufe = Grafik.Stufe, platz = stufe == 0 ? 4 : stufe == 1 ? 6 : Max, aufAutos = stufe <= 1 ? 1 : stufe == 2 ? 2 : 4;
            for (int i = 0; i < nah.Count; i++)
            {
                var l = nah[i]; var t = l.transform; float d = Mathf.Sqrt(Mathf.Max(0, (t.position - kam).sqrMagnitude));
                if (d > 700) { l.AufAutos(false); continue; }
                bool ich = l.abstand < 0; Vector3 vor = t.forward, re = t.right;
                if (nacht)
                {
                    l.AufAutos(i < aufAutos && l.Heile > 0);
                    var ziel = (vor - t.up * 0.028f).normalized;
                    // eigenes Auto: zwei getrennte Kegel und rotes Bremslicht auf der Strasse; andere: beide Lampen zusammen
                    if (ich)
                    {
                        if (!l.kaputtL) Lampe(platz, t.TransformPoint(-l.vorn.x, l.vorn.y, l.vorn.z), ziel, re, 1, 1, 0);
                        if (!l.kaputtR) Lampe(platz, t.TransformPoint(l.vorn.x, l.vorn.y, l.vorn.z), ziel, re, 1, 1, 0);
                        Lampe(platz, t.TransformPoint(0, l.hinten.y, l.hinten.z), (-vor - t.up * 0.12f).normalized, -re, 0.012f + 0.045f * l.brems, 3.2f, 1);
                    }
                    else if (l.Heile > 0 && d < 260) Lampe(platz, t.TransformPoint(l.kaputtL ? l.vorn.x : l.kaputtR ? -l.vorn.x : 0, l.vorn.y, l.vorn.z), ziel, re, l.Heile, 1.1f, 0);
                }
                else l.AufAutos(false);
                // Flamme aus dem Auspuff bei Fehlzuendung
                if (ich && gefuehl && gefuehl.knall > 0.25f) Punkt(t.TransformPoint(l.hinten.x * 0.6f, 0.22f, l.hinten.z - 0.12f), -vor, new Vector2(0.13f, 0.09f) * (0.6f + Random.value * 0.8f), new Color(1f, 0.45f, 0.12f), 1.8f * gefuehl.knall, 0.6f, d);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (nacht && !(s < 0 ? l.kaputtL : l.kaputtR)) Punkt(t.TransformPoint(s * l.vorn.x, l.vorn.y, l.vorn.z), vor, l.massV, new Color(1f, 0.95f, 0.85f), 1.9f, 1.5f, d);
                    float rot = nacht ? 0.55f + 1.1f * l.brems : 0.95f * l.brems;
                    if (rot > 0.02f) Punkt(t.TransformPoint(s * l.hinten.x, l.hinten.y, l.hinten.z), -vor, l.massH, new Color(1f, 0.035f, 0.02f), rot, nacht ? 0.42f + 0.4f * l.brems : 0.3f, d);
                }
            }
            if (nacht)
            {
                mnah.Clear(); mnah.AddRange(Masten); mnah.Sort(mastNaeher);
                for (int i = 0; i < mnah.Count; i++)
                {
                    var m = mnah[i]; float d = (m.kopf - kam).magnitude; if (d > 1500) break;
                    var zu = (m.ziel - m.kopf).normalized;
                    if (i < MaxMast) { mp[masten] = new Vector4(m.kopf.x, m.kopf.y, m.kopf.z, 1); mf[masten++] = zu; }
                    Punkt(m.kopf, Vector3.Lerp(zu, (kam - m.kopf).normalized, 0.55f), new Vector2(0.75f, 0.32f), new Color(1f, 0.95f, 0.82f), 1.5f, 3.2f, d);
                }
            }
            Shader.SetGlobalVectorArray("_GTLampP", p); Shader.SetGlobalVectorArray("_GTLampF", f); Shader.SetGlobalVectorArray("_GTLampR", r);
            Shader.SetGlobalVectorArray("_GTMastP", mp); Shader.SetGlobalVectorArray("_GTMastF", mf); Shader.SetGlobalVector("_GTLampN", new Vector4(lampen, masten, 0, 0));
            punkte = v.Count / 4; if (punkte == 0) return;
            netz.Clear(); netz.SetVertices(v); netz.SetUVs(0, uv); netz.SetUVs(1, mass); netz.SetColors(col); netz.SetTriangles(tri, 0, false); netz.bounds = new Bounds(kam, Vector3.one * 3000);
            Graphics.RenderMesh(new RenderParams(mat) { worldBounds = netz.bounds, layer = 1 }, netz, 0, Matrix4x4.identity);
        }

        void Lampe(int platz, Vector3 ort, Vector3 vor, Vector3 rechts, float staerke, float breite, float rot)
        {
            if (lampen >= platz) return;
            p[lampen] = new Vector4(ort.x, ort.y, ort.z, staerke); f[lampen] = new Vector4(vor.x, vor.y, vor.z, breite); r[lampen++] = new Vector4(rechts.x, rechts.y, rechts.z, rot);
        }
        /// <summary>Leuchtflaeche in Lampengroesse und runder Schein darum, nur von vorn sichtbar.</summary>
        void Punkt(Vector3 ort, Vector3 vor, Vector2 halb, Color farbe, float hell, float schein, float d)
        {
            float w = Vector3.Dot((kam - ort).normalized, vor); if (w < 0.05f) return;
            float auf = Mathf.Clamp01(w * 4), blend = w * w * w;
            var a = farbe * (hell * auf); a.a = 1; Quad(ort, halb.x * Mathf.Lerp(0.5f, 1, w) * 1.5f, halb.y * 1.6f, 0, a);
            // weit weg nicht kleiner als etwa zwei Bildpunkte, ganz nah nicht bildfuellend
            float g = Mathf.Max(Mathf.Min(schein, 0.25f + d * 0.06f) * (0.45f + 0.55f * blend), d * 0.006f); a = farbe * (hell * auf * (0.18f + 0.55f * blend)); a.a = 1; Quad(ort, g, g, 1, a);
        }
        void Quad(Vector3 ort, float b, float h, float art, Color c)
        {
            int s = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(ort); uv.Add(new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1)); mass.Add(new Vector4(b, h, art, 0)); col.Add(c); }
            tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2);
        }
        void OnDestroy() { if (netz) Destroy(netz); if (mat) Destroy(mat); }
    }
}
