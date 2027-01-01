using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine; using Random = UnityEngine.Random;

namespace GT
{
    /// <summary>
    /// Das Auto reisst durch: seitlich mit viel Tempo gegen einen Mast, Baum oder ein anderes Auto, oder frontal weit ueber dem, was eine Karosserie aushaelt.
    /// Alle Bleche werden hinter der Sitzzelle entlang einer gezackten Linie geschnitten; vorn bleibt das eigentliche Auto, hinten entsteht ein Truemmerteil mit eigener Physik.
    /// </summary>
    public partial class CarDamage
    {
        /// <summary>Seit 0.44 aus: das Auto bleibt auch bei extremem Aufprall ganz und wird nur krumm (Wunsch des Spielers). Der Schnitt bleibt zum Wiedereinschalten.</summary>
        public static readonly bool Durchreissen = false;
        public bool gebrochen; public float schnitt; public GameObject haelfte; GameObject rand; float bruchHp = 1, bruchZeit = -1, trennZeit;
        Vector3 bruchN, bruchP, comAlt, tensorAlt; float bruchDv, masseAlt; public static double msBruch, msSchnitt;
        readonly List<Renderer> mitHinten = new List<Renderer>(); readonly List<Collider> haelfteCol = new List<Collider>(); readonly List<Panel> geschnitten = new List<Panel>();

        /// <summary>Wie weit ist der Rahmen? Ein schmales Hindernis in der Flanke trifft nur Schweller und Tunnel, dort geht am wenigsten hinein.</summary>
        void Bruchlast(Vector3 lp, Vector3 ln, float dv, float breite)
        {
            if (Level < 2 || remote || gebrochen || bruchZeit > 0 || schneiden != null || !player && !Bereit()) return;
            bool seite = Mathf.Abs(ln.x) > 0.6f, mitte = lp.z > model.wheelCenters[2].z + 0.15f && lp.z < model.wheelCenters[0].z - 0.15f;
            float f = seite ? mitte && breite < 2.1f ? 1.6f : 1f : 0.8f; bruchHp -= Mathf.Max(0, dv * f - 14f) / (Level == 3 ? 24f : 28f);
            if (bruchHp > 0) return; if (!Durchreissen) { bruchHp = 0; Totalschaden("Rahmen gebrochen"); return; }
            bruchZeit = Time.time + 0.07f; bruchN = ln; bruchP = lp; bruchDv = dv; Totalschaden("Auto durchgerissen");
        }

        void BruchSchritt()
        {
            if (bruchZeit > 0 && Time.time >= bruchZeit) Brechen();
            Fertig(Time.captureDeltaTime > 0 && Time.time > schnittAb + 0.12f);      // im Test laeuft die Spielzeit schneller als die Uhr
            if (trennZeit > 0 && Time.time > trennZeit) { trennZeit = -1; foreach (var c in haelfteCol) if (c) { Physics.IgnoreCollision(c, lower, false); Physics.IgnoreCollision(c, roof, false); } }
        }

        static float Zack(float x, float y, float z0) => z0 + 0.10f * noise.snoise(new float2(x * 2.3f + 3, y * 2.9f)) + 0.045f * noise.snoise(new float2(x * 9f, y * 8f + 7));

        /// <summary>Sammelt Punkte und Dreiecke nach Material.</summary>
        class Bau
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), n0 = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Vector4> uv1 = new List<Vector4>(), ruhe = new List<Vector4>();
            public readonly Dictionary<Material, List<int>> t = new Dictionary<Material, List<int>>();
            /// <summary>Teilstueck anhaengen: jedes Blech wird fuer sich auf einem eigenen Kern geschnitten.</summary>
            public void Dazu(Bau b)
            {
                int o = v.Count; v.AddRange(b.v); n.AddRange(b.n); n0.AddRange(b.n0); uv.AddRange(b.uv); uv1.AddRange(b.uv1); ruhe.AddRange(b.ruhe);
                foreach (var kv in b.t) { var l = Fuer(kv.Key); int c = kv.Value.Count; if (l.Capacity < l.Count + c) l.Capacity = Mathf.Max(l.Count + c, l.Capacity * 2); for (int i = 0; i < c; i++) l.Add(kv.Value[i] + o); }
            }
            public void Platz(int k) { v.Capacity = n.Capacity = n0.Capacity = uv.Capacity = uv1.Capacity = ruhe.Capacity = k; }
            public List<int> Fuer(Material m) { if (!t.TryGetValue(m, out var l)) t[m] = l = new List<int>(); return l; }
            public int P(Vector3 p, Vector3 no) { v.Add(p); n.Add(no); n0.Add(no); uv.Add(default); uv1.Add(default); ruhe.Add(new Vector4(.5f, .5f, .5f, 0.6f)); return v.Count - 1; }
            public void Dreieck(List<int> l, Vector3 a, Vector3 b, Vector3 c) { var no = Vector3.Cross(b - a, c - a).normalized; int i = P(a, no); P(b, no); P(c, no); l.Add(i); l.Add(i + 1); l.Add(i + 2); i = P(a, -no); P(b, -no); P(c, -no); l.Add(i); l.Add(i + 2); l.Add(i + 1); }
            public void Rohr(List<int> l, Vector3[] w, float r)
            {
                const int S = 6; int s0 = v.Count; for (int i = 0; i < w.Length; i++)
                {
                    var d = (w[Mathf.Min(i + 1, w.Length - 1)] - w[Mathf.Max(i - 1, 0)]).normalized; var a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(d, a);
                    for (int k = 0; k < S; k++) { float w0 = k * Mathf.PI * 2 / S; var o = a * Mathf.Cos(w0) + b * Mathf.Sin(w0); P(w[i] + o * r, o); }
                }
                for (int i = 0; i < w.Length - 1; i++) for (int k = 0; k < S; k++) { int a = s0 + i * S + k, b = s0 + i * S + (k + 1) % S; l.Add(a); l.Add(b); l.Add(a + S); l.Add(b); l.Add(b + S); l.Add(a + S); }
            }
            public GameObject Fertig(string name, Transform eltern)
            {
                var g = new GameObject(name) { layer = 2 }; g.transform.SetParent(eltern, false); var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetUVs(2, n0); m.SetUVs(3, ruhe); m.subMeshCount = t.Count; var ms = new Material[t.Count]; int q = 0; foreach (var kv in t) { ms[q] = kv.Key; m.SetTriangles(kv.Value, q++, false); }
                m.RecalculateBounds(); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = ms; g.AddComponent<Netzweg>().netz = m; return g;
            }
        }
        class Netzweg : MonoBehaviour { public Mesh netz; void OnDestroy() { if (netz) Destroy(netz); } }

        static Material mMetall, mDunkel, mRot, mGelb;
        static Material Stoff(ref Material m, Color c, float metall, float glanz) { if (!m) { m = new Material(Resources.Load<Material>("ShaderRefs/Standard")) { color = c }; m.SetFloat("_Metallic", metall); m.SetFloat("_Glossiness", glanz); } return m; }

        class Auftrag { public Bau h = new Bau(), r = new Bau(); public List<int> hd, rd; public float[] prof = new float[Winkel]; public Panel pn; public bool haut; public int[][] tri; public List<int>[] vorn, lh, lr; public bool[] zeig; public Vector2[] uv; public List<Vector4> uv1 = new List<Vector4>(); }
        void Fertig(bool warten) { if (schneiden == null || !warten && !schneiden.IsCompleted) return; try { schneiden.Wait(); } catch (System.AggregateException) { } Trennen(); }
        float schnittAb; bool leicht; System.Threading.Tasks.Task schneiden; Bau teilH, teilR; List<Auftrag> auftraege; const int Winkel = 44; double bruchMs;

        /// <summary>Schneiden und trennen. Wird auch vom Mehrspieler und vom Replay aufgerufen (LostMask Bit 31). Gerechnet wird auf einem Nebenthread, solange ruht das Blech.</summary>
        public void Brechen()
        {
            bruchZeit = -1; if (gebrochen || schneiden != null) return; Prepare(); double t0 = Time.realtimeSinceStartupAsDouble; skinJob.Complete();
            if (CrashFx.Still) for (int k = 0; k < 90 && lattice.awake > 0; k++) lattice.Step(0.0085f);
            Rohbau(); SkinNow();
            float hinten = model.wheelCenters[2].z + car.wheelRadius + 0.14f; schnitt = Mathf.Clamp(model.eye.z - 0.42f, hinten, Mathf.Max(hinten, body.center.z + 0.35f));
            Bau h = teilH = new Bau(), r = teilR = new Bau(); var metall = Stoff(ref mMetall, new Color(0.17f, 0.17f, 0.18f), 0.6f, 0.34f); var dunkel = Stoff(ref mDunkel, new Color(0.045f, 0.045f, 0.05f), 0.2f, 0.3f); var rot = Stoff(ref mRot, new Color(0.45f, 0.03f, 0.02f), 0, 0.45f); var gelb = Stoff(ref mGelb, new Color(0.75f, 0.33f, 0.02f), 0, 0.45f);
            foreach (var z in new[] { h, r }) foreach (var m in new[] { metall, dunkel, rot, gelb }) z.Fuer(m);
            var liste = auftraege = new List<Auftrag>();
            foreach (var pn in panels)
            {
                var re = pn.mf.GetComponent<Renderer>(); if (!re || !re.enabled || pn.orig.bounds.min.z > schnitt + 0.25f) continue;
                var a = new Auftrag { pn = pn, haut = pn == huelle || loose.Exists(l => l.zone == null && l.pn == pn) }; int n = pn.mesh.subMeshCount; a.tri = new int[n][]; a.vorn = new List<int>[n]; a.lh = new List<int>[n]; a.lr = new List<int>[n]; a.zeig = new bool[n]; a.uv = pn.orig.uv; pn.orig.GetUVs(1, a.uv1); var mats = re.sharedMaterials;
                for (int s = 0; s < n; s++) { var mat = s < mats.Length ? mats[s] : null; if (!mat) continue; a.tri[s] = pn.mesh.GetTriangles(s); a.zeig[s] = !mat.name.StartsWith("Unsichtbar"); a.lh[s] = a.h.Fuer(a.zeig[s] ? mat : dunkel); a.lr[s] = a.r.Fuer(a.zeig[s] ? mat : dunkel); } a.hd = a.h.Fuer(dunkel); a.rd = a.r.Fuer(dunkel);
                liste.Add(a);
            }
            bruchMs = (Time.realtimeSinceStartupAsDouble - t0) * 1000; List<int> hd = h.Fuer(dunkel), rd = r.Fuer(dunkel), hm = h.Fuer(metall), rm = r.Fuer(metall), hr = h.Fuer(rot), rr = r.Fuer(rot), hg = h.Fuer(gelb), rg = r.Fuer(gelb);
            schnittAb = Time.time; schneiden = System.Threading.Tasks.Task.Run(() =>
            {
                Vector2 mi = new Vector2(body.center.x, body.min.y + body.size.y * 0.42f); var prof = new float[Winkel]; const int W = Winkel; var uhr = System.Diagnostics.Stopwatch.StartNew();
                System.Threading.Tasks.Parallel.ForEach(liste, a => { a.h.Platz(a.pn.p.Length / 2 + 64); Teilen(a, a.h, a.r, a.hd, a.rd, a.prof, mi); });
                int nh = 4000, nv = 4000; foreach (var a in liste) { nh += a.h.v.Count; nv += a.r.v.Count; } h.Platz(nh); r.Platz(nv);
                foreach (var a in liste) { h.Dazu(a.h); r.Dazu(a.r); for (int k = 0; k < W; k++) prof[k] = Mathf.Max(prof[k], a.prof[k]); }
                for (int k = 0; k < W; k++) if (prof[k] <= 0) { float s = 0; int c = 0; for (int d = 1; d < W / 2 && c < 2; d++) { if (prof[(k + d) % W] > 0) { s += prof[(k + d) % W]; c++; } if (prof[(k - d + W) % W] > 0) { s += prof[(k - d + W) % W]; c++; } } prof[k] = c > 0 ? -s / c : -0.5f; }
                for (int k = 0; k < W; k++) prof[k] = Mathf.Abs(prof[k]);
                Bruchstelle(r, 1, prof, mi, rm, rd, rr, rg); Bruchstelle(h, -1, prof, mi, hm, hd, hr, hg); msSchnitt = System.Math.Max(msSchnitt, uhr.Elapsed.TotalMilliseconds);
            });
            if (CrashFx.Still) { schneiden.Wait(); Trennen(); }
        }

        void Teilen(Auftrag w, Bau h, Bau r, List<int> ih, List<int> ir, float[] prof, Vector2 mi)
        {
            var pn = w.pn; int n = pn.p.Length; var uv = w.uv; var uv1 = w.uv1; var seite = new bool[n]; int[] nr = new int[n], nrV = new int[n];
            for (int i = 0; i < n; i++) { nr[i] = nrV[i] = -1; var p = pn.p[i]; float d = p.z - schnitt; seite[i] = Mathf.Abs(d) > 0.16f ? d > 0 : p.z >= Zack(p.x, p.y, schnitt); }
            int Kopie(Bau z, int[] d, int i) { int k = d[i]; if (k >= 0) return k; d[i] = k = z.v.Count; z.v.Add(pn.op[i]); z.n.Add(pn.on[i]); z.n0.Add(pn.n[i]); z.uv.Add(i < uv.Length ? uv[i] : default); z.uv1.Add(i < uv1.Count ? uv1[i] : default); z.ruhe.Add(pn.rest[i]); return k; }
            int Zwischen(Bau z, int a, int c)
            {
                if (a > c) (a, c) = (c, a); Vector3 pa = pn.p[a], pc = pn.p[c]; float fa = pa.z - Zack(pa.x, pa.y, schnitt), fc = pc.z - Zack(pc.x, pc.y, schnitt), t = Mathf.Clamp01(fa / (fa - fc));
                var po = Vector3.Lerp(pn.op[a], pn.op[c], t); z.v.Add(po); z.n.Add(Vector3.Lerp(pn.on[a], pn.on[c], t).normalized); z.n0.Add(Vector3.Lerp(pn.n[a], pn.n[c], t)); z.uv.Add(a < uv.Length ? Vector2.Lerp(uv[a], uv[c], t) : default); z.uv1.Add(a < uv1.Count ? Vector4.Lerp(uv1[a], uv1[c], t) : default);
                var ru = Vector4.Lerp(pn.rest[a], pn.rest[c], t); ru.w = Mathf.Max(ru.w, 0.75f); z.ruhe.Add(ru);
                if (w.haut) { var d = new Vector2(po.x, po.y) - mi; int k = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (Mathf.PI * 2), 1) * Winkel) % Winkel; prof[k] = Mathf.Max(prof[k], d.magnitude); }
                return z.v.Count - 1;
            }
            void Neu(List<int> l, List<int> innen, int a, int c, int e, bool rueck) { l.Add(a); l.Add(c); l.Add(e); if (rueck) { innen.Add(a); innen.Add(e); innen.Add(c); } }
            for (int s = 0; s < w.tri.Length; s++)
            {
                var tri = w.tri[s]; if (tri == null) continue; var vorn = w.vorn[s] = new List<int>(tri.Length); bool zeig = w.zeig[s]; List<int> lh = w.lh[s], lr = w.lr[s];
                for (int i = 0; i < tri.Length; i += 3)
                {
                    int a = tri[i], c = tri[i + 1], e = tri[i + 2]; if (a == c && c == e) continue; int k = (seite[a] ? 1 : 0) + (seite[c] ? 1 : 0) + (seite[e] ? 1 : 0); bool nah = w.haut && Mathf.Abs(pn.p[a].z - schnitt) < 0.9f;
                    if (k == 3) { vorn.Add(a); vorn.Add(c); vorn.Add(e); if (nah && zeig) { int A = Kopie(r, nrV, a), C = Kopie(r, nrV, c), E = Kopie(r, nrV, e); ir.Add(A); ir.Add(E); ir.Add(C); } continue; }
                    if (!zeig) continue;
                    if (k == 0) { Neu(lh, ih, Kopie(h, nr, a), Kopie(h, nr, c), Kopie(h, nr, e), nah); continue; }
                    // Spitze: der Punkt, der allein auf seiner Seite liegt
                    bool allein = k == 1; if (seite[c] == allein) (a, c, e) = (c, e, a); else if (seite[e] == allein) (a, c, e) = (e, a, c);
                    Bau zs = allein ? r : h, zv = allein ? h : r; int[] ds = allein ? nrV : nr, dv = allein ? nr : nrV; List<int> ls = allein ? lr : lh, lv = allein ? lh : lr, iS = allein ? ir : ih, iV = allein ? ih : ir;
                    Neu(ls, iS, Kopie(zs, ds, a), Zwischen(zs, a, c), Zwischen(zs, a, e), w.haut);
                    int x = Zwischen(zv, a, c), y = Zwischen(zv, a, e), C2 = Kopie(zv, dv, c), E2 = Kopie(zv, dv, e); Neu(lv, iV, x, C2, E2, w.haut); Neu(lv, iV, x, E2, y, w.haut);
                }
            }
        }

        /// <summary>Hauptthread: geschnittene Netze einsetzen, Heck als eigenen Koerper loslassen.</summary>
        void Trennen()
        {
            var auftrag = schneiden; schneiden = null; if (auftrag.IsFaulted) { Debug.LogException(auftrag.Exception); return; }
            double t0 = Time.realtimeSinceStartupAsDouble; gebrochen = true; geschnitten.Clear();
            foreach (var a in auftraege) { geschnitten.Add(a.pn); for (int s = 0; s < a.tri.Length; s++) if (a.vorn[s] != null) a.pn.mesh.SetTriangles(a.vorn[s], s, false); }
            var h = teilH; rand = teilR.Fertig("Bruchkante", model.transform); teilH = teilR = null; auftraege = null;
            // alles ohne eigenes Schadensnetz, das hinten sitzt
            mitHinten.Clear(); foreach (var q in model.GetComponentsInChildren<Renderer>()) if (q.enabled && q.gameObject != rand && !IsMoving(q.transform) && !panels.Exists(p => p.mf.transform == q.transform) && q.name != "Fern" && transform.InverseTransformPoint(q.bounds.center).z < schnitt) { q.enabled = false; mitHinten.Add(q); }
            foreach (var l in loose) if (!l.off) { l.breakAt = -1; if (l.zone == null && l.b.center.z < schnitt) { l.off = true; l.r.enabled = false; } }
            if (lichter) lichter.hintenWeg = true;
            Hintenteil(h); KastenKuerzen();
            if (!remote && !leicht) { leicht = true; var rb = car.rb; masseAlt = rb.mass; comAlt = rb.centerOfMass; tensorAlt = rb.inertiaTensor; rb.mass *= 0.58f; rb.centerOfMass = new Vector3(0, comAlt.y, Mathf.Lerp(schnitt, body.max.z, 0.45f)); rb.inertiaTensor = Vector3.Scale(tensorAlt, new Vector3(0.28f, 0.28f, 0.55f)); }
            var ort = transform.TransformPoint(new Vector3(0, body.center.y, schnitt)); if (!CrashFx.Still) CrashFx.Zerreissen(this, ort, car.rb.linearVelocity, !car.strom);
            meshDirty = true; msBruch = System.Math.Max(msBruch, System.Math.Max(bruchMs, (Time.realtimeSinceStartupAsDouble - t0) * 1000));
        }

        void Bruchstelle(Bau z, int vz, float[] prof, Vector2 mi, List<int> lm, List<int> ld, List<int> rot, List<int> gelb)
        {
            int W = prof.Length; var zufall = new System.Random(vz * 31 + verts); float R(float a, float b) => a + (float)zufall.NextDouble() * (b - a); Vector3 bug = lattice.Sample(new Vector3(mi.x, mi.y, schnitt));
            Vector3 Am(int k, float f, float dz) { k = (k % W + W) % W; float w = (k + 0.5f) * Mathf.PI * 2 / W, q = prof[k] * f; return new Vector3(mi.x + Mathf.Cos(w) * q, mi.y + Mathf.Sin(w) * q, schnitt + dz); }
            var tiefe = new float[3, W]; for (int i = 0; i < 3; i++) for (int k = 0; k < W; k++) tiefe[i, k] = vz * (0.30f + R(-0.09f, 0.09f));
            float[] ring = { 0.93f, 0.62f, 0.3f }; var mitte = new Vector3(mi.x, mi.y, schnitt + vz * 0.24f) + new Vector3(bug.x, bug.y, 0);
            for (int k = 0; k < W; k++)
            {
                int j = (k + 1) % W; for (int i = 0; i < 2; i++) { Vector3 a = Am(k, ring[i], tiefe[i, k]), b = Am(j, ring[i], tiefe[i, j]), c = Am(k, ring[i + 1], tiefe[i + 1, k]), d = Am(j, ring[i + 1], tiefe[i + 1, j]); var l = (k / 5 + i) % 3 == 0 ? lm : ld; z.Dreieck(l, a, b, c); z.Dreieck(l, b, d, c); }
                z.Dreieck(ld, Am(k, ring[2], tiefe[2, k]), Am(j, ring[2], tiefe[2, j]), mitte);
                // Blechfetzen am Rand, nach innen oder aussen gebogen
                if (R(0, 1) < 0.75f) { float lang = R(0.04f, 0.17f), aus = R(0.88f, 1.10f); Vector3 a = Am(k, 0.985f, vz * 0.10f), b = Am(j, 0.985f, vz * 0.10f), c = Am(k, Mathf.Lerp(1, aus, 0.5f), -vz * lang * 0.45f), d = Am(zufall.Next(2) == 0 ? k : j, aus, -vz * lang); z.Dreieck(lm, a, b, c); z.Dreieck(lm, b, d, c); }
            }
            float un = body.min.y + 0.10f, bx = body.extents.x;
            foreach (float s in new[] { -1f, 1f })
            {
                float l1 = R(0.05f, 0.24f); z.Rohr(lm, new[] { new Vector3(s * bx * 0.72f, un, schnitt + vz * 0.45f), new Vector3(s * bx * 0.72f, un, schnitt), new Vector3(s * bx * (0.72f + R(-0.08f, 0.05f)), un + R(-0.04f, 0.10f), schnitt - vz * l1) }, 0.045f);
                z.Rohr(lm, new[] { new Vector3(s * bx * 0.30f, un + 0.03f, schnitt + vz * 0.45f), new Vector3(s * bx * 0.30f, un + 0.03f, schnitt), new Vector3(s * bx * (0.30f + R(-0.1f, 0.1f)), un + R(0f, 0.16f), schnitt - vz * R(0.05f, 0.3f)) }, 0.028f);
            }
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = new Vector3(R(-0.6f, 0.6f) * bx, mi.y + R(-0.18f, 0.22f), schnitt + vz * 0.3f), d = new Vector3(R(-0.5f, 0.5f), R(-0.1f, 0.4f), -vz).normalized; float lang = R(0.25f, 0.6f); var w = new Vector3[6];
                for (int q = 0; q < 6; q++) { float t = q / 5f * lang; w[q] = p + d * t + Vector3.down * (t * t * 1.5f) + new Vector3(Mathf.Sin(q * 1.7f + i), 0, 0) * 0.02f; if (w[q].y < body.min.y + 0.03f) w[q].y = body.min.y + 0.03f; }
                z.Rohr(i % 5 == 0 ? lm : i % 4 == 1 ? rot : i % 4 == 2 ? gelb : ld, w, i % 5 == 0 ? 0.012f : R(0.004f, 0.008f));
            }
        }

        void Hintenteil(Bau h)
        {
            var g = haelfte = new GameObject("Haelfte") { layer = 2 }; g.transform.SetPositionAndRotation(transform.position, transform.rotation); h.Fertig("Heck", g.transform); haelfteCol.Clear();
            var rb = g.AddComponent<Rigidbody>(); var mat = truemmerMat ??= new PhysicsMaterial("Truemmer") { dynamicFriction = 0.55f, staticFriction = 0.6f, bounciness = 0.15f };
            void Kasten(BoxCollider q) { Vector3 lo = q.center - q.size / 2, hi = q.center + q.size / 2; hi.z = Mathf.Min(hi.z, schnitt - 0.06f); if (hi.z - lo.z < 0.15f) return; var c = g.AddComponent<BoxCollider>(); c.center = (lo + hi) / 2; c.size = hi - lo; c.sharedMaterial = mat; haelfteCol.Add(c); }
            Kasten(lower); Kasten(roof);
            for (int i = 2; i < 4; i++)
            {
                var w = car.wheels[i]; if (w.ab) continue; w.ab = true; Achse(i, false); if (!w.visual) continue; var bild = Instantiate(w.visual.gameObject, g.transform, true); foreach (var t in bild.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2; foreach (var r in bild.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
                foreach (var r in w.visual.GetComponentsInChildren<Renderer>()) r.enabled = false;
                var f = new GameObject("Form") { layer = 2 }; f.transform.SetParent(g.transform, false); f.transform.localPosition = g.transform.InverseTransformPoint(w.visual.position); f.transform.localScale = new Vector3(0.24f, car.wheelRadius, car.wheelRadius); var c = f.AddComponent<MeshCollider>(); c.sharedMesh = Walze(); c.convex = true; c.sharedMaterial = mat; haelfteCol.Add(c);
            }
            foreach (var c in haelfteCol) { Physics.IgnoreCollision(c, lower); Physics.IgnoreCollision(c, roof); } trennZeit = Time.time + 0.7f;
            rb.mass = Mathf.Max(200, car.rb.mass * 0.42f); rb.centerOfMass = new Vector3(0, body.min.y + 0.32f, Mathf.Lerp(body.min.z, schnitt, 0.52f)); rb.angularDamping = 0.25f; rb.maxAngularVelocity = 14; rb.maxDepenetrationVelocity = 2.5f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.interpolation = RigidbodyInterpolation.Interpolate;
            // beide Haelften nehmen den Restschwung mit und klappen um das Hindernis
            Vector3 v = car.rb.linearVelocity, vor = vorStoss.sqrMagnitude > v.sqrMagnitude ? vorStoss : v, n = bruchN.sqrMagnitude > 0.1f ? transform.TransformDirection(bruchN) : transform.right; bool seite = Mathf.Abs(bruchN.x) > 0.6f; float klapp = Mathf.Min(6.5f, bruchDv * 0.16f);
            Vector3 achse = Vector3.Cross(transform.forward, n); var hoch = Vector3.up * Random.Range(0.8f, 2.2f);
            rb.linearVelocity = Vector3.Lerp(v, vor, seite ? 0.5f : 0.35f) - transform.forward * Random.Range(1f, 2.5f) + hoch;
            rb.angularVelocity = (seite ? achse * klapp : transform.right * Random.Range(-2.5f, 2.5f) + Vector3.up * Random.Range(-2.5f, 2.5f)) + UnityEngine.Random.insideUnitSphere;
            if (!remote && !CrashFx.Still) { if (seite) { car.rb.linearVelocity = Vector3.Lerp(v, vor, 0.45f) + transform.forward * Random.Range(0.5f, 1.5f); car.rb.angularVelocity = -achse * klapp * 0.8f; } car.schleuder = Mathf.Max(car.schleuder, 2f); }
            g.AddComponent<Debris>().gross = true; Hinlegen(g);
        }

        void KastenKuerzen()
        {
            foreach (var q in new[] { lower, roof }) { Vector3 lo = q.center - q.size / 2, hi = q.center + q.size / 2; lo.z = Mathf.Min(hi.z - 0.1f, Mathf.Max(lo.z, schnitt + 0.06f)); q.center = (lo + hi) / 2; q.size = hi - lo; }
        }

        void Abbrechen() { if (schneiden == null) return; try { schneiden.Wait(); } catch (System.AggregateException) { } schneiden = null; teilH = teilR = null; auftraege = null; }
        void BruchHeilen()
        {
            bruchHp = 1; bruchZeit = trennZeit = -1; Abbrechen(); if (leicht && !remote) { leicht = false; var rb = car.rb; rb.mass = masseAlt; rb.centerOfMass = comAlt; rb.inertiaTensor = tensorAlt; }
            if (!gebrochen) return; gebrochen = false; if (haelfte) Destroy(haelfte); if (rand) Destroy(rand); haelfte = rand = null; haelfteCol.Clear();
            foreach (var pn in geschnitten) for (int s = 0; s < pn.orig.subMeshCount; s++) pn.mesh.SetTriangles(pn.orig.GetTriangles(s), s, false); geschnitten.Clear();
            foreach (var r in mitHinten) if (r) r.enabled = true; mitHinten.Clear(); if (lichter) lichter.hintenWeg = false;
        }
        /// <summary>Selbsttest: alle Netze nach der Reparatur wieder vollstaendig?</summary>
        public bool NetzeGanz() { foreach (var pn in panels) for (int s = 0; s < pn.orig.subMeshCount; s++) if (pn.mesh.GetIndexCount(s) != pn.orig.GetIndexCount(s)) return false; return true; }
    }
}
