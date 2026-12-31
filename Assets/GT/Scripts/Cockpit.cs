using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Neuer Innenraum fuer das Auto des Spielers (Resources/Cockpits/&lt;id&gt;, gebaut von Tools/blender/innen.py und Editor/CockpitBau.cs):
    /// blendet den alten Innenraum aus, dreht das Lenkrad, bewegt die Zeiger und versorgt die Displays mit Fahrdaten.
    /// </summary>
    public class Cockpit : MonoBehaviour
    {
        /// <summary>Fahrdaten vom Spiel: Rundenzeit, beste, letzte (kleiner 0 = keine) und Platz, Autos, Runde, Runden (0 = ohne Ende).</summary>
        public static Vector3 Zeiten = -Vector3.one; public static Vector4 Platz = new Vector4(1, 1, 1, 0);
        public static Cockpit Aktiv;
        public RaceCar car; public float tempoMax, drehMax;
        public class Zeiger { public Transform t; public Quaternion null0; public int art; public float w, v; }
        public readonly List<Zeiger> zeiger = new List<Zeiger>(); public int displays; bool lenkDisplay;      // Display am Lenkrad: das am Armaturenbrett zeigt dann die Rundenseite
        Transform lenk; Quaternion lenk0; float temp = 40, tank = 0.85f;
        static readonly int Fahrt = Shader.PropertyToID("_GTFahrt"), Runde = Shader.PropertyToID("_GTRunde"), PlatzId = Shader.PropertyToID("_GTPlatz"), Lampe = Shader.PropertyToID("_GTLampe");

        static Material haut; Transform glimm; readonly List<(Renderer r, Material[] an, Material[] aus)> helm = new List<(Renderer, Material[], Material[])>(); bool helmWeg;
        static readonly int Ambi = Shader.PropertyToID("_GTAmbi"), Glimm = Shader.PropertyToID("_GTGlimm"), GlimmF = Shader.PropertyToID("_GTGlimmF");

        public bool Lesbar => displays > 0 || zeiger.Count > 0;
        public float LenkWinkel => lenk ? Quaternion.Angle(lenk0, lenk.localRotation) : 0;

        public static Cockpit An(RaceCar car, string id, CarModel model)
        {
            var c = car.gameObject.AddComponent<Cockpit>(); c.car = car; Aktiv = c; var spec = CarSpecs.Get(id);
            c.tempoMax = Mathf.Ceil(spec.VMax * 3.6f * 1.06f / 20) * 20; c.drehMax = Mathf.Ceil(spec.limiter * 1.06f / 1000);
            var pf = Resources.Load<GameObject>("Cockpits/" + id); var leer = Resources.Load<Material>("ShaderRefs/Unsichtbar");
            if (!pf) { c.NurDisplay(model, leer, spec); return c; }
            // alten Innenraum ausblenden
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; bool neu = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] && (ms[i].name.StartsWith("UCB_Interiors") || ms[i].name.StartsWith("Cockpit") || ms[i].name.StartsWith("Sitz") && id != "Hyper" && (spec.cls == "hyper" || spec.cls == "proto"))) { ms[i] = leer; neu = true; }
                if (neu) r.sharedMaterials = ms;
            }
            // Fahrer im Formelwagen: aus der Cockpitsicht steckt die Kamera im Helm, dort verschwinden Helm und Visier
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var an = r.sharedMaterials; if (!System.Array.Exists(an, m => m && m.name.StartsWith("Helm"))) continue;
                c.helm.Add((r, an, System.Array.ConvertAll(an, m => m && (m.name.StartsWith("Helm") || m.name.StartsWith("Scheibe")) ? leer : m)));
            }
            if (model.steeringWheel) foreach (var r in model.steeringWheel.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var g = Instantiate(pf, model.transform, false); g.name = "Innenraum"; var t = g.transform; t.localPosition = model.innenOrt; t.localRotation = model.innenDreh; t.localScale = Vector3.one * model.innenMass;
            // Innenhaut der eigenen Autos (Dach, Saeulen): Stoff mit Spanten statt einfarbig schwarz
            Material stoff = null; foreach (var r in g.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) if (!stoff && m && m.name.StartsWith("I_Alcantara")) stoff = m;
            if (stoff)
            {
                if (!haut) { haut = new Material(stoff) { name = "Innenhaut" }; haut.SetColor("_Color", new Color(0.30f, 0.30f, 0.32f)); haut.SetFloat("_Haut", 1); haut.SetFloat("_Flausch", 0.25f); }
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (r.transform.IsChildOf(t)) continue; var ms = r.sharedMaterials; bool neu = false;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] && ms[i].name.StartsWith("Innen")) { ms[i] = haut; neu = true; }
                    if (neu) r.sharedMaterials = ms;
                }
            }
            foreach (var tr in g.GetComponentsInChildren<Transform>()) c.lenkDisplay |= tr.name == "DISPLAY_LENK";
            foreach (var tr in g.GetComponentsInChildren<Transform>())
            {
                string n = tr.name;
                if (n == "LENK") { c.lenk = tr; c.lenk0 = tr.localRotation; }
                else if (n.StartsWith("ZEIGER_")) c.zeiger.Add(new Zeiger { t = tr, null0 = tr.localRotation, art = n.EndsWith("TACHO") ? 2 : n.EndsWith("DREH") ? 3 : n.EndsWith("TANK") ? 4 : 5 });
                else if (tr.TryGetComponent<Renderer>(out var r)) c.Flaeche(r, n, spec);
            }
            foreach (var tr in t.GetComponentsInChildren<Transform>())
            {
                tr.gameObject.layer = 2; if (tr.name.StartsWith("DISPLAY_LENK") || !c.glimm && (tr.name.StartsWith("DISPLAY_TAFEL") || tr.name.StartsWith("DREH"))) c.glimm = tr;
                if (tr.TryGetComponent<Renderer>(out var q)) foreach (var m in q.sharedMaterials) if (m && m.name.StartsWith("I_Licht_") && !m.name.EndsWith("creme")) Shader.SetGlobalColor(Ambi, m.GetColor("_Color").linear);
            }
            return c;
        }

        void Flaeche(Renderer r, string n, CarSpec spec)
        {
            int art = n.StartsWith("DISPLAY_MITTE") || n.StartsWith("DISPLAY_TAFEL") && lenkDisplay ? 1 : n.StartsWith("DISPLAY") ? 0 : n.StartsWith("TACHO") ? 2 : n.StartsWith("DREH") ? 3 : n.StartsWith("TANK") ? 4 : n.StartsWith("TEMP") ? 5 : -1; if (art < 0) return;
            var m = new Material(Resources.Load<Material>("ShaderRefs/Anzeige")); m.SetFloat("_Art", art); var ms = r.GetComponent<MeshFilter>().sharedMesh.bounds.size; float h = Mathf.Max(ms.y, 0.001f);
            m.SetFloat("_Seiten", ms.x / h); m.SetFloat("_Max", art == 3 ? drehMax : tempoMax); m.SetFloat("_Schritt", art == 3 ? drehMax > 10 ? 2 : 1 : tempoMax > 200 ? 40 : 20);
            if (art == 2 && tempoMax > 200) { tempoMax = Mathf.Ceil(tempoMax / 40) * 40; m.SetFloat("_Max", tempoMax); }
            if (art == 3 && drehMax > 10) { drehMax = Mathf.Ceil(drehMax / 2) * 2; m.SetFloat("_Max", drehMax); }
            m.SetFloat("_Rot", art == 3 ? spec.limiter * 0.93f / 1000 / drehMax : 2); var k = CarSpecs.Class(spec.cls).color; m.SetColor("_Akzent", k);
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (art < 2) displays++;
        }

        /// <summary>Autos mit eigenem Cockpit (Porsche): nur das vorhandene Display bekommt Leben.</summary>
        void NurDisplay(CarModel model, Material leer, CarSpec spec)
        {
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>(); if (!r || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue; var ms = r.sharedMaterials; bool neu = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (!ms[i]) continue; string n = ms[i].name;
                    if (n.StartsWith("DISPLAY") && !n.StartsWith("DISPLAY_SAS"))
                    {
                        var v = mf.sharedMesh.vertices; var no = mf.sharedMesh.normals; Vector3 lo = Vector3.one * 99, hi = -lo, N = Vector3.zero; var tr = mf.sharedMesh.GetTriangles(i); if (tr.Length == 0) continue;
                        foreach (int k in tr) { lo = Vector3.Min(lo, v[k]); hi = Vector3.Max(hi, v[k]); N += no[k]; }
                        N.x = 0; N.Normalize(); var up = Vector3.Cross(N, Vector3.right).normalized; if (up.y < 0) up = -up; float b = hi.x - lo.x, h = Vector3.Scale(hi - lo, new Vector3(0, 1, 1)).magnitude; var c = (lo + hi) / 2 + N * 0.004f;
                        var g = new GameObject("DISPLAY_TAFEL"); g.transform.SetParent(mf.transform, false);
                        // aus Fahrersicht (Blick nach +Z) liegt links bei -X
                        Vector3 x = Vector3.right * b / 2, y = up * h / 2; var me = new Mesh { name = "Display", vertices = new[] { c - x - y, c + x - y, c + x + y, c - x + y }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, normals = new[] { N, N, N, N }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
                        me.RecalculateBounds(); g.AddComponent<MeshFilter>().sharedMesh = me; var q = g.AddComponent<MeshRenderer>(); Flaeche(q, "DISPLAY_TAFEL", spec); q.sharedMaterial.SetFloat("_Seiten", b / h); g.layer = 2;
                    }
                    if (n.StartsWith("PHISICS_DASH")) { ms[i] = leer; neu = true; }
                }
                if (neu) r.sharedMaterials = ms;
            }
        }

        void LateUpdate()
        {
            if (!car) return; float dt = Time.deltaTime;
            if (glimm) { var gr = glimm.position + (Camera.main ? (Camera.main.transform.position - glimm.position).normalized * 0.06f : Vector3.zero); Shader.SetGlobalVector(Glimm, new Vector4(gr.x, gr.y, gr.z, Umwelt.Nacht ? 1.3f : 0.12f)); Shader.SetGlobalColor(GlimmF, displays > 0 && zeiger.Count == 0 ? new Color(0.45f, 0.62f, 0.85f) : new Color(0.85f, 0.72f, 0.55f)); }
            if (helm.Count > 0)
            {
                var cc = CarCamera.Haupt; bool weg = cc && cc.mode == CarCamera.Mode.Cockpit; if (weg != helmWeg) { helmWeg = weg; foreach (var h in helm) if (h.r) h.r.sharedMaterials = weg ? h.aus : h.an; }
            }
            if (lenk) lenk.localRotation = lenk0 * Quaternion.AngleAxis(-car.LenkGrad, Vector3.forward);
            temp = Mathf.MoveTowards(temp, 88 + 8 * Mathf.Clamp01(car.rpm / car.limiterRpm - 0.6f), dt * 1.5f); tank = Mathf.Max(0.06f, tank - dt * car.throttleIn * 0.00035f);
            foreach (var z in zeiger)
            {
                float ziel = z.art == 2 ? Mathf.Abs(car.speedKmh) / tempoMax : z.art == 3 ? car.rpm / 1000 / drehMax : z.art == 4 ? tank : Mathf.InverseLerp(40, 130, temp); ziel = Mathf.Clamp(ziel, 0, 1.02f);
                z.v = dt <= 0 ? z.v : Mathf.SmoothDamp(z.v, ziel, ref z.w, z.art == 3 ? 0.035f : 0.07f, 99, dt); float a = z.art < 4 ? 135 : 60;
                z.t.localRotation = z.null0 * Quaternion.AngleAxis(-(-a + 2 * a * z.v), Vector3.forward);
            }
            Shader.SetGlobalVector(Fahrt, new Vector4(Mathf.Abs(car.speedKmh), car.gear, car.rpm, car.limiterRpm)); Shader.SetGlobalVector(Runde, new Vector4(Zeiten.x, Zeiten.y, Zeiten.z, tank));
            Shader.SetGlobalVector(PlatzId, Platz); Shader.SetGlobalVector(Lampe, new Vector4(car.absActive ? 1 : 0, car.tcActive ? 1 : 0, temp, Umwelt.Nacht ? 1 : 0));
        }
        void OnDestroy() { if (Aktiv == this) Aktiv = null; }
    }
}
