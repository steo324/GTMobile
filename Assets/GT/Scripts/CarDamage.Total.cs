using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Was ein Auto wirklich kaputt macht: Raeder reissen ab, Scheiben zersplittern, Bleche aus der Karosserie (CarModel.zonen) fallen heraus,
    /// und wenn Motor oder Rahmen genug abbekommen haben (oder ein Rad fehlt), faehrt es nicht mehr.
    /// </summary>
    public partial class CarDamage
    {
        public bool kaputt; public string grund = ""; public System.Action<string> OnKaputt;
        public float motor = 1, rahmen = 1;              // 1 heil .. 0 zerstoert
        readonly float[] radHp = { 1, 1, 1, 1 }; float kaputtZeit, feuerAcc;
        readonly GameObject[] radTeil = new GameObject[4];
        BitArray[] weg;                                  // je Untermesh der Karosserie: fehlende Dreiecke
        Panel huelle;                                    // die Karosserie, aus der Zonen herausfallen
        /// <summary>Wie viel ein Auto aushaelt: KI etwas mehr, sonst waeren grosse Felder schnell leer; "Hart" weniger.</summary>
        float Robust => (player ? 1f : 1.5f) * (Level == 3 ? 0.65f : 1f);

        public bool RadAb(int i) => car.wheels[i].ab;
        public int RaederAb { get { int n = 0; foreach (var w in car.wheels) if (w.ab) n++; return n; } }

        void Mechanik(Vector3 lp, Vector3 ln, float dv, bool wide)
        {
            if (Level < 2 || remote) return;
            // Rahmen: jeder harte Stoss zaehlt; Motor: nur Treffer an seiner Seite
            rahmen -= Mathf.Max(0, dv - 5f) / (17f * Robust);
            bool vorn = lp.z > body.center.z; if (vorn == model.motorVorn && Mathf.Abs(ln.z) > 0.5f) motor -= Mathf.Max(0, dv - 4f) / (13f * Robust);
            for (int i = 0; i < 4; i++)
            {
                var w = car.wheels[i]; if (w.ab) continue;
                Vector3 zu = model.wheelCenters[i] - lp; float dist = wide ? Mathf.Abs(Vector3.Dot(zu, ln)) - 0.15f : zu.magnitude;
                if (wide && Mathf.Abs(ln.x) > 0.5f && Mathf.Sign(lp.x - body.center.x) != Mathf.Sign(model.wheelCenters[i].x)) continue;     // andere Seite
                if (wide && Mathf.Abs(ln.x) > 0.5f && Mathf.Abs(zu.z) > 1.6f) continue;                                                      // andere Achse
                float n = Mathf.Clamp01(1f - Mathf.Max(0, dist - 0.45f) / 0.75f); float hpVor = radHp[i]; radHp[i] -= Mathf.Max(0, dv * n - 4f) / (11f * Robust);
                if (radHp[i] <= 0) RadAbreissen(i); else RadSchaden(i, hpVor);
            }
            if (kaputt) return;
            if (RaederAb > 0) Totalschaden(RaederAb > 1 ? RaederAb + " Räder abgerissen" : "Rad abgerissen"); else if (motor <= 0) Totalschaden("Motor zerstört"); else if (rahmen <= 0) Totalschaden("Rahmen verzogen");
        }

        public void Totalschaden(string warum)
        {
            if (kaputt) return;
            kaputt = car.kaputt = true; grund = warum; kaputtZeit = Time.time; if (!remote) OnKaputt?.Invoke(warum);
        }

        // ---------------- Raeder ----------------
        static Mesh walze;
        static Mesh Walze()
        {
            if (walze) return walze;
            const int N = 14; var v = new Vector3[N * 2]; var t = new List<int>();
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; v[i] = new Vector3(-0.5f, Mathf.Cos(a), Mathf.Sin(a)); v[i + N] = v[i] + Vector3.right; int j = (i + 1) % N; t.AddRange(new[] { i, j, j + N, i, j + N, i + N }); if (i > 1) t.AddRange(new[] { 0, i, i - 1, N, N + i - 1, N + i }); }
            walze = new Mesh { name = "Walze", vertices = v, triangles = t.ToArray() }; return walze;
        }

        void RadAbreissen(int i)
        {
            var w = car.wheels[i]; if (w.ab) return;
            w.ab = true; Achse(i, false); Rohbau(); if (!w.visual) return;
            var go = new GameObject("Rad ab") { layer = 2 }; go.transform.SetPositionAndRotation(w.visual.position, w.visual.rotation);
            var bild = Instantiate(w.visual.gameObject, go.transform, true); foreach (var t in bild.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2; foreach (var r in bild.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
            foreach (var r in w.visual.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var form = new GameObject("Form") { layer = 2 }; form.transform.SetParent(go.transform, false); form.transform.localScale = new Vector3(0.24f, car.wheelRadius, car.wheelRadius);
            var col = form.AddComponent<MeshCollider>(); col.sharedMesh = Walze(); col.convex = true; col.sharedMaterial = gummi ??= new PhysicsMaterial("Rad") { dynamicFriction = 0.7f, staticFriction = 0.8f, bounciness = 0.45f, bounceCombine = PhysicsMaterialCombine.Maximum };
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 22; rb.angularDamping = 0.15f; rb.maxAngularVelocity = 90; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Physics.IgnoreCollision(col, lower); Physics.IgnoreCollision(col, roof);
            Vector3 aus = transform.right * (w.left ? -1 : 1); var v = car.rb.GetPointVelocity(go.transform.position); if (vorStoss.sqrMagnitude > v.sqrMagnitude) v = vorStoss * 0.7f;       // rollt weiter, waehrend das Auto steht
            rb.linearVelocity = v + aus * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(1f, 3.5f); rb.angularVelocity = transform.right * Mathf.Min(80f, v.magnitude / car.wheelRadius) + Random.insideUnitSphere * 3f;
            go.AddComponent<Debris>(); radTeil[i] = go; Hinlegen(go);
            CrashFx.Hit(this, go.transform.position, aus, 6f, Color.gray);
        }
        static PhysicsMaterial gummi;
        /// <summary>Bremssattel usw., der nicht am drehenden Rad haengt, geht mit dem Rad.</summary>
        void Achse(int i, bool da) { var k = car.wheels[i].knuckle; if (k) foreach (var r in k.GetComponentsInChildren<Renderer>()) r.enabled = da; }

        static void Hinlegen(GameObject go)
        {
            field.RemoveAll(g => !g); field.Add(go);
            int max = Application.isMobilePlatform ? 24 : 40;
            while (field.Count > max) { Destroy(field[0]); field.RemoveAt(0); }
        }

        void Rohbau() => model.ZeigeRohbau(IsOff("TuerL"), IsOff("TuerR"));

        // ---------------- Zonen: Dreiecke aus der Karosserie nehmen ----------------
        void ZonenVorbereiten()
        {
            huelle = panels.Find(q => q.mf.name == "Karosserie"); if (huelle == null) return;
            foreach (var z in model.zonen)
            {
                string n = z.name; if (n[0] == '+') continue;
                var (lim, m) = n.StartsWith("GlasV") ? (9f, 0f) : n.StartsWith("GlasH") ? (8f, 0f) : n.StartsWith("Glas") ? (6f, 0f) : n.StartsWith("Kotfl") ? (9f, 5f) : n.StartsWith("Tuer") ? (12f, 16f) : n.StartsWith("Motorhaube") ? (14f, 12f) : (13f, 12f);
                loose.Add(new Loose { name = n, b = z.b, zone = z, pn = huelle, limit = lim, mass = m });
            }
        }

        int[][] dreiecke; Vector2[] huelleUv; static int[] puffer;      // Kopien aus dem Originalnetz (GetTriangles ist bei grossen Modellen teuer)
        int[] Dreiecke(int s) { dreiecke ??= new int[huelle.orig.subMeshCount][]; return dreiecke[s] ??= huelle.orig.GetTriangles(s); }
        BitArray Weg(int s) { weg ??= new BitArray[huelle.orig.subMeshCount]; return weg[s] ??= new BitArray(Dreiecke(s).Length / 3); }

        /// <summary>Dreiecke der Zone zu Punkten zusammenfallen lassen; nur der betroffene Abschnitt geht an die Grafikkarte.</summary>
        void Ausblenden(CarModel.Zone z) => Umschalten(z, false);
        void Umschalten(CarModel.Zone z, bool da)
        {
            if (huelle == null || gebrochen) return;
            if (huelle.mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32) { foreach (int e in z.tris) Weg(e >> CarModel.Bit)[(e & ((1 << CarModel.Bit) - 1)) / 3] = !da; for (int s = 0; s < weg.Length; s++) if (weg[s] != null) CarModel.Ausschneiden(huelle.mesh, huelle.orig, s, weg[s]); return; }
            const UnityEngine.Rendering.MeshUpdateFlags F = UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices;
            const int M = (1 << CarModel.Bit) - 1; var t = z.tris;
            for (int i = 0; i < t.Length;)
            {
                int s = t[i] >> CarModel.Bit, von = t[i] & M, bis = von, j = i;
                while (j < t.Length && t[j] >> CarModel.Bit == s && (t[j] & M) >= von && (t[j] & M) - bis < 900) bis = Mathf.Max(bis, (t[j++] & M) + 3);      // nahe Stuecke zusammen uebertragen
                var orig = Dreiecke(s); var w = Weg(s); int n = bis - von; if (puffer == null || puffer.Length < n) puffer = new int[Mathf.Max(n, 6000)];
                for (int k = i; k < j; k++) w[(t[k] & M) / 3] = !da;
                for (int k = 0; k < n; k++) puffer[k] = w[(von + k) / 3] ? 0 : orig[von + k];
                huelle.mesh.SetIndexBufferData(puffer, 0, huelle.mesh.GetSubMesh(s).indexStart + von, n, F); i = j;
            }
        }

        /// <summary>Netz und Punktliste einer Zone (nur ihre Dreiecke, beidseitig sichtbar).</summary>
        Vector2[] maskeUv;
        Mesh ZonenNetz(Loose l, out int[] punkte, out List<Material> mats)
        {
            var o = l.pn.orig; var nr = new Dictionary<int, int>(); var ord = new List<int>(); var teile = new SortedDictionary<int, List<int>>(); var idx = new Dictionary<int, int[]>();
            foreach (int e in l.zone.tris)
            {
                int s = e >> CarModel.Bit, k = e & ((1 << CarModel.Bit) - 1); if (!idx.TryGetValue(s, out var t)) { idx[s] = t = Dreiecke(s); teile[s] = new List<int>(); }
                int P(int i) { if (!nr.TryGetValue(i, out int n)) { nr[i] = n = ord.Count; ord.Add(i); } return n; }
                int a = P(t[k]), b = P(t[k + 1]), c = P(t[k + 2]); teile[s].AddRange(new[] { a, b, c, a, c, b });
            }
            punkte = ord.ToArray(); int N = punkte.Length; var m = new Mesh { name = "Truemmerteil" }; if (N > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var v = new Vector3[N]; var no = new Vector3[N]; for (int i = 0; i < N; i++) { v[i] = l.pn.p[punkte[i]]; no[i] = l.pn.n[punkte[i]]; }
            m.vertices = v; m.normals = no; m.SetUVs(2, no); var uv = huelleUv ??= o.uv; if (uv.Length > 0) { var u = new Vector2[N]; for (int i = 0; i < N; i++) u[i] = uv[punkte[i]]; m.uv = u; }
            var ma = maskeUv ??= o.uv2; if (ma.Length > 0) { var u = new Vector2[N]; for (int i = 0; i < N; i++) u[i] = ma[punkte[i]]; m.uv2 = u; }
            m.subMeshCount = teile.Count; mats = new List<Material>(); var alle = l.pn.mf.GetComponent<Renderer>().sharedMaterials; int q = 0; foreach (var kv in teile) { m.SetTriangles(kv.Value, q++); mats.Add(alle[kv.Key]); }
            return m;
        }

        /// <summary>Zone verbiegen wie das Auto an dieser Stelle.</summary>
        void ZonenBiegen(Mesh m, int[] punkte, Panel pn)
        {
            int N = punkte.Length; const Allocator A = Allocator.TempJob;
            using var p = new NativeArray<Vector3>(N, A); using var n = new NativeArray<Vector3>(N, A); using var op = new NativeArray<Vector3>(N, A); using var on = new NativeArray<Vector3>(N, A); using var rest = new NativeArray<Vector4>(N, A);
            var p1 = p; var n1 = n; for (int i = 0; i < N; i++) { p1[i] = pn.p[punkte[i]]; n1[i] = pn.n[punkte[i]]; }
            new DamageLattice.Skin { disp = lattice.disp, srcPos = p, srcNormal = n, outPos = op, outNormal = on, outRest = rest, min = lattice.min, size = lattice.size }.Schedule(N, 1024).Complete();
            m.SetVertices(op); m.SetNormals(on); m.SetUVs(3, rest);
        }

        void Zersplittern(Loose l)
        {
            l.breakAt = -1; l.off = true; l.hp = 0; Ausblenden(l.zone);
            var c = l.b.center; Vector3 aus = l.name == "GlasL" ? Vector3.left : l.name == "GlasR" ? Vector3.right : l.name == "GlasV" ? Vector3.forward : Vector3.back;
            CrashFx.Scherben(transform, l.b, transform.TransformDirection(aus), car.rb.linearVelocity, player);
        }

        void MechanikReparieren()
        {
            BruchHeilen(); ReifenHeilen(); EffekteHeilen();
            kaputt = false; if (car) car.kaputt = false; grund = ""; motor = rahmen = 1; feuerAcc = 0;
            for (int i = 0; i < 4; i++)
            {
                radHp[i] = 1; if (radTeil[i]) Destroy(radTeil[i]); radTeil[i] = null; if (!car) continue;
                var w = car.wheels[i]; if (!w.ab) continue; w.ab = false; Achse(i, true); if (w.visual) foreach (var r in w.visual.GetComponentsInChildren<Renderer>()) r.enabled = true;
            }
            if (model.rohbau) model.rohbau.enabled = false;
            if (weg != null && huelle != null) { foreach (var z in model.zonen) Umschalten(z, true); weg = null; }
        }

        /// <summary>Nach dem Totalschaden: erst Flammen, lange dunkler Qualm.</summary>
        void Brennen()
        {
            Auslaufen(); if (!kaputt || Level < 2 || Time.timeScale == 0) { Schein(false, default); return; }
            float t = Time.time - kaputtZeit; if (t > 40) { Schein(false, default); return; }
            bool brennt = (motor <= 0.15f || gebrochen && !car.strom) && t < 9; feuerAcc += Time.deltaTime * (brennt ? 75f : 9f * (1 - t / 40));
            var ort = new Vector3(0, body.min.y + body.size.y * 0.55f, model.motorVorn ? model.wheelCenters[0].z : Mathf.Lerp(model.wheelCenters[2].z, 0, 0.2f));
            if (gebrochen && !model.motorVorn && haelfte) ort.z = Mathf.Lerp(model.wheelCenters[2].z, schnitt, 0.6f); var woran = gebrochen && !model.motorVorn && haelfte ? haelfte.transform : transform; Schein(brennt, woran.TransformPoint(ort) + Vector3.up * 0.5f);
            while (feuerAcc > 1) { feuerAcc -= 1; var p = woran.TransformPoint(ort + new Vector3(Random.Range(-0.45f, 0.45f), 0, Random.Range(-0.4f, 0.4f))); if (brennt && Random.value < 0.85f) CrashFx.Flamme(p, car.rb.linearVelocity); else CrashFx.Smoke(p, car.rb.linearVelocity, true); }
        }

        Vector3 vorStoss; float schleifAcc;
        /// <summary>Tempo kurz vor dem Aufprall merken (abgerissene Raeder fliegen damit weiter); auf der Nabe schleifen gibt Funken.</summary>
        void MechanikSchritt()
        {
            var v = vVor = car.rb.linearVelocity; if (v.sqrMagnitude > vorStoss.sqrMagnitude) vorStoss = v; else vorStoss = Vector3.Lerp(vorStoss, v, 0.06f);
            if (RaederAb == 0 || v.sqrMagnitude < 9 || Mathf.Abs(car.rb.angularVelocity.x) > 4) return;
            for (int i = 0; i < 4; i++) if (car.wheels[i].ab)
            {
                var p = transform.TransformPoint(new Vector3(model.wheelCenters[i].x, lowC.y - lowS.y / 2, model.wheelCenters[i].z));
                if (Physics.Raycast(p + Vector3.up * 0.2f, Vector3.down, 0.35f, ~(1 << 2), QueryTriggerInteraction.Ignore)) CrashFx.Scrape(this, p, v, v.magnitude, Time.fixedDeltaTime);
            }
        }
    }
}
