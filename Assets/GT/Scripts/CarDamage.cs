using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Schaden am Auto: wertet Zusammenstoesse aus, verbiegt das Traggitter (DamageLattice) samt Karosserieblech, zeichnet Kratzer in
    /// eine Schadenskarte (Shader GT/Lack) und leitet daraus Folgen fuers Fahren ab. Speicher wird erst beim ersten Treffer belegt.
    /// </summary>
    public partial class CarDamage : MonoBehaviour
    {
        /// <summary>0 aus, 1 nur Optik, 2 normal, 3 hart.</summary>
        public static int Level = 2;
        public static readonly string[] LevelNames = { "Aus", "Nur Optik", "Normal", "Hart" };
        public static double msSolve, msSkin, msTex, msPrep, msTear;     // groesste Rechenzeit (Selbsttest)
        public int Verts => verts;

        public RaceCar car; public Lichter lichter;
        public bool player;
        CarModel model;
        BoxCollider lower, roof;
        Vector3 lowC, lowS, roofC, roofS;
        Bounds body;

        // Schaden je Seite, 0..1
        public float front, rear, left, right, top, total;
        public float maxHit;                             // staerkster Aufprall (m/s)
        public DamageLattice lattice;

        class Panel
        {
            public MeshFilter mf; public Mesh orig, mesh;
            public NativeArray<Vector3> p, n, op, on; public NativeArray<Vector4> rest;
            public int lo, hi; public bool bent;      // Gitterzellen des Teils (Schichten laengs); schon einmal verbogen
        }
        readonly List<Panel> panels = new List<Panel>();
        int verts;
        Texture2D tex; NativeArray<byte> px; int res; bool texDirty; float texTime;
        bool meshDirty; float meshTime;
        readonly List<(Renderer r, Material[] orig)> painted = new List<(Renderer, Material[])>();
        readonly List<ContactPoint> cps = new List<ContactPoint>();
        readonly float[] bristle = new float[7];         // Hoehen, in denen die Wand gerade kratzt
        float bristleTime = -9, slipAcc, smokeAcc;
        uint seed = 7;

        float Rnd() { seed = seed * 1664525u + 1013904223u; return (seed >> 9) / 8388608f; }

        public void Init(RaceCar c, CarModel m, BoxCollider lo, BoxCollider ro)
        {
            car = c; model = m; lower = lo; roof = ro; body = m.body;
            lowC = lo.center; lowS = lo.size; roofC = ro.center; roofS = ro.size;
        }

        bool IsMoving(Transform t)
        {
            for (; t && t != transform; t = t.parent)
            {
                if (t == model.steeringWheel) return true;
                foreach (var w in model.wheels) if (t == w) return true;
                foreach (var w in model.knuckles) if (t && t == w) return true;
            }
            return false;
        }

        /// <summary>Beim Laden statt beim ersten Treffer: Netzkopien, Schadenskarte, Reserveteile, Effekte.</summary>
        public void Warm() { if (Level > 0) { Prepare(); CrashFx.Warm(transform.position); } }

        static float naechstes;
        /// <summary>Darf das Blech dieses Autos jetzt rechnen? In grossen Feldern nur sichtbare Autos und hoechstens eins je 0,4 s neu (das Anlegen kostet Zeit).</summary>
        bool Bereit()
        {
            if (lattice != null || player || remote || AiDriver.AllCars.Count <= 12) return true;
            if (car.fern || car.einfach || Time.time < naechstes && naechstes - Time.time < 1) return false;
            naechstes = Time.time + 0.4f; return true;
        }

        void Prepare()
        {
            if (lattice != null) return;
            double t0 = Time.realtimeSinceStartupAsDouble;
            PrepareAll();
            msPrep = System.Math.Max(msPrep, (Time.realtimeSinceStartupAsDouble - t0) * 1000);
        }

        void PrepareAll()
        {
            lattice = new DamageLattice(body);
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if (IsMoving(mf.transform) || !mf.sharedMesh || !mf.sharedMesh.isReadable || !mf.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) continue;
                var pn = new Panel { mf = mf, orig = mf.sharedMesh, mesh = Instantiate(mf.sharedMesh) };
                int n = pn.mesh.vertexCount;
                using (var data = Mesh.AcquireReadOnlyMeshData(pn.orig))
                {
                    pn.p = new NativeArray<Vector3>(n, Allocator.Persistent); pn.n = new NativeArray<Vector3>(n, Allocator.Persistent);
                    data[0].GetVertices(pn.p); data[0].GetNormals(pn.n);
                }
                pn.op = new NativeArray<Vector3>(n, Allocator.Persistent); pn.on = new NativeArray<Vector3>(n, Allocator.Persistent);
                pn.rest = new NativeArray<Vector4>(n, Allocator.Persistent);
                pn.mesh.MarkDynamic();
                pn.mesh.SetUVs(2, pn.n);
                var b = pn.mesh.bounds; 
                pn.lo = Mathf.Clamp(Mathf.FloorToInt((b.min.z - body.min.z) / body.size.z * (DamageLattice.NZ - 1)), 0, DamageLattice.NZ - 2);
                pn.hi = Mathf.Clamp(Mathf.CeilToInt((b.max.z - body.min.z) / body.size.z * (DamageLattice.NZ - 1)), pn.lo + 1, DamageLattice.NZ - 1);
                b.Expand(0.3f); pn.mesh.bounds = b;
                mf.sharedMesh = pn.mesh;
                panels.Add(pn);
                verts += n;
            }
            dispKopie = new NativeArray<float3>(DamageLattice.Count, Allocator.Persistent);
            PrepareParts();
            SkinNow(true);
            // Lack gegen den Schadens-Shader tauschen (gleiche Farbe, gleicher Glanz)
            res = player ? 1024 : 512;
            tex = new Texture2D(res, res, TextureFormat.RG16, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Schadenskarte" };
            px = new NativeArray<byte>(res * res * 2, Allocator.Persistent);
            texDirty = true; meshDirty = false;
            var map = new Dictionary<Material, Material>();
            foreach (var pn in panels)
            {
                var r = pn.mf.GetComponent<Renderer>();
                var ms = r.sharedMaterials; var old = (Material[])ms.Clone(); bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (!m || string.IsNullOrEmpty(model.paintMaterial) || !m.name.StartsWith(model.paintMaterial)) continue;
                    if (!map.TryGetValue(m, out var k))
                    {
                        map[m] = k = Sponsoren.Lack(m, body); k.name = m.name + " Schaden"; k.SetFloat("_Heil", 0);
                        k.SetTexture("_DamageTex", tex);
                    }
                    ms[i] = k; ch = true;
                }
                if (ch) { painted.Add((r, old)); r.sharedMaterials = ms; }
            }
            if (schmutz) schmutz.Zeige();
            if (painted.Count == 0)
                foreach (var pn in panels) foreach (var m in pn.mf.GetComponent<Renderer>().sharedMaterials)
                    Debug.LogWarning($"Schaden: kein Lack ({model.paintMaterial}) - {pn.mf.name}: {(m ? m.name + " / " + m.shader.name : "-")}");
        }

        public int PaintedParts => painted.Count;

        // ---------------- Zusammenstoesse ----------------
        [System.NonSerialized] public float kontaktAuto, kontaktWand;      // staerkster Stoss (m/s) seit dem letzten Abfragen (Highway)
        void OnCollisionEnter(Collision c)
        {
            if (player && c.contactCount > 0 && Mathf.Abs(c.GetContact(0).normal.y) < 0.6f) { float dv = c.impulse.magnitude / car.rb.mass; if (c.rigidbody && c.rigidbody.mass > 300) kontaktAuto = Mathf.Max(kontaktAuto, dv); else if (!c.rigidbody) kontaktWand = Mathf.Max(kontaktWand, dv); }
            Touch(c);
        }
        void OnCollisionStay(Collision c) => Touch(c);

        void Touch(Collision c)
        {
            if (Level == 0 || !car || c.contactCount == 0) return;
            if (c.rigidbody && c.rigidbody.mass < 50f) return;      // herumliegendes Teil
            c.GetContacts(cps);
            Vector3 lp = Vector3.zero, ln = Vector3.zero, lo = Vector3.one * 1e9f, hi = -lo;
            foreach (var cp in cps)
            {
                var p = transform.InverseTransformPoint(cp.point);
                lp += p; lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                // Normale immer ins Auto hinein
                ln += transform.InverseTransformDirection(cp.normal);
            }
            lp /= cps.Count;
            if (ln.sqrMagnitude < 1e-6f) return;
            ln.Normalize();
            if (Vector3.Dot(ln, body.center - lp) < 0) ln = -ln;
            if (ln.y > 0.6f) return;                      // Aufsetzen auf Boden/Curb: kein Blechschaden

            Vector3 world = transform.TransformPoint(lp);
            Vector3 rel = car.rb.GetPointVelocity(world) - (c.rigidbody ? c.rigidbody.GetPointVelocity(world) : Vector3.zero);
            Vector3 lrel = transform.InverseTransformDirection(rel);
            Vector3 slip = lrel - ln * Vector3.Dot(lrel, ln);
            float dv = c.impulse.magnitude / car.rb.mass;
            float dt = Time.fixedDeltaTime;

            car.letzterStoss = dv;
            if (dv > 1f && !remote)                       // fremde Autos melden ihre Treffer selbst
            {
                Bruchlast(lp, ln, dv, hi.z - lo.z); var gr = c.collider ? c.collider.bounds.size : Vector3.one * 9; Impact(lp, ln, dv, !c.rigidbody && Mathf.Max(gr.x, gr.z) > 1.6f);      // Mast oder Baum drueckt eine Kerbe, eine Mauer die ganze Seite
                Schleudern(lp, ln, dv);
            }
            if (dv > 0.25f && !remote) slipAcc += slip.magnitude * 0.18f * Mathf.Clamp01(dv / 1.8f);   // ein Anprall mit Fahrt reisst sofort lange Striche, auch ein leichter
            float sp = slip.magnitude;
            if (sp > 1.5f && dv > 0.002f && Bereit())
            {
                Prepare();
                Scrape(lo, hi, ln, slip, sp * dt, Mathf.Clamp01(0.35f + dv * 2f));
                Rub(lp, ln, sp * dt);
                CrashFx.Scrape(this, world, rel, sp, dt);
            }
        }

        // Mehrspieler: Treffer des eigenen Autos zaehlen und merken, fremde nachspielen
        public bool remote;
        public byte hitCount, repairs; [System.NonSerialized] public Schmutz schmutz;
        public readonly NetSession.Hit[] lastHits = new NetSession.Hit[3];    // neuester zuerst

        /// <summary>Aufprall in Autokoordinaten: Blech, Halterungen, Kratzer, Funken.</summary>
        public void Impact(Vector3 lp, Vector3 ln, float dv, bool wide)
        {
            if (Level == 0) return;
            if (!Bereit()) { maxHit = Mathf.Max(maxHit, dv); return; }
            Prepare(); OnTreffer?.Invoke(lp, ln, dv, wide);
            maxHit = Mathf.Max(maxHit, dv); if (lichter) lichter.Treffer(lp, dv);
            lattice.Hit(lp, ln, (dv - 1f) * 0.028f * (Level == 3 ? 1.25f : 1f), wide ? 6f : 0.45f);
            if (!remote)
            {
                Wear(lp, ln, dv); Mechanik(lp, ln, dv, wide);
                hitCount++;
                lastHits[2] = lastHits[1]; lastHits[1] = lastHits[0]; lastHits[0] = new NetSession.Hit { p = lp, n = ln, dv = dv, wide = wide };
            }
            Scuff(lp, ln, Mathf.Clamp01(dv / 12f), Vector3.zero);
            CrashFx.Hit(this, transform.TransformPoint(lp), transform.TransformDirection(ln), dv, model.paintMaterial == null ? Color.gray : PaintColor);
        }

        /// <summary>Was fehlt: Bit 0-11 Teile, 12-25 Zonen, 26-29 Raeder, 30 Totalschaden, 31 durchgerissen.</summary>
        public uint LostMask { get { uint m = (kaputt ? 1u << 30 : 0) | (gebrochen ? 1u << 31 : 0); foreach (var l in loose) if (l.off && l.bit < 26) m |= 1u << l.bit; for (int i = 0; i < 4; i++) if (car.wheels[i].ab) m |= 1u << 26 + i; return m; } }

        bool synced;
        /// <summary>Schaden eines fremden Autos aus den Netzdaten uebernehmen.</summary>
        public void Sync(NetSession.CarState s)
        {
            if (!synced) { synced = true; repairs = s.repairs; hitCount = 0; if (s.hitCount > 0) hitCount = (byte)(s.hitCount - Mathf.Min(3, s.hitCount)); }
            if (Level == 0) { hitCount = s.hitCount; repairs = s.repairs; return; }
            if (repairs != s.repairs) { Repair(); repairs = s.repairs; hitCount = s.hitCount; }
            int n = (byte)(s.hitCount - hitCount);
            hitCount = s.hitCount;
            for (int i = Mathf.Min(3, n) - 1; i >= 0; i--) if (s.hits[i].dv > 1f && s.hits[i].n.sqrMagnitude > 0.5f) Impact(s.hits[i].p, s.hits[i].n.normalized, s.hits[i].dv, s.hits[i].wide);
            if (s.lost != 0)
            {
                Verlieren(s.lost);
            }
        }

        Color PaintColor => painted.Count > 0 ? painted[0].r.sharedMaterials[System.Array.FindIndex(painted[0].r.sharedMaterials, m => m && m.HasProperty("_DamageTex"))].GetColor("_Color") : Color.gray;

        // ---------------- Kratzer ----------------
        /// <summary>Stelle (0..1 in den Karosseriemassen) auf die Schadenskarte; gleiche Aufteilung wie im Shader.</summary>
        static Vector2 MapUV(Vector3 r, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            r = new Vector3(Mathf.Clamp(r.x, 0.01f, 0.99f), Mathf.Clamp(r.y, 0.01f, 0.99f), Mathf.Clamp(r.z, 0.01f, 0.99f));
            if (ay > Mathf.Max(ax, az)) return new Vector2(r.z, 0.4f + r.x * 0.4f);
            if (ax > az) return new Vector2(r.z, (n.x < 0 ? 0f : 0.2f) + r.y * 0.2f);
            return new Vector2((n.z > 0 ? 0f : 0.5f) + r.x * 0.5f, 0.8f + r.y * 0.2f);
        }

        Vector3 Norm(Vector3 p) => new Vector3((p.x - body.min.x) / body.size.x, (p.y - body.min.y) / body.size.y, (p.z - body.min.z) / body.size.z);

        void Dot(int x, int y, float r, float g)
        {
            if (x < 0 || y < 0 || x >= res || y >= res) return;
            int i = (y * res + x) * 2;
            byte a = (byte)(Mathf.Clamp01(r) * 255), b = (byte)(Mathf.Clamp01(g) * 255);
            if (a > px[i]) px[i] = a;
            if (b > px[i + 1]) px[i + 1] = b;
        }

        /// <summary>Kratzer von a nach b (Autokoordinaten), aussen flach auslaufend.</summary>
        void Stroke(Vector3 a, Vector3 b, Vector3 outward, float strength, float widthPx)
        {
            Vector2 A = MapUV(Norm(a), outward) * res, B = MapUV(Norm(b), outward) * res;
            float len = (B - A).magnitude;
            int n = Mathf.Clamp(Mathf.CeilToInt(len), 1, 600), w = Mathf.CeilToInt(widthPx);
            Vector2 side = len > 0.01f ? new Vector2(-(B - A).y, (B - A).x) / len : Vector2.up;
            float wob = Rnd() * 10f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float s = strength * Mathf.Clamp01(Mathf.Min(t, 1 - t) * 8f + 0.25f) * (0.65f + 0.5f * Mathf.PerlinNoise(wob + i * 0.09f, wob));
                Vector2 c = Vector2.Lerp(A, B, t) + side * (Mathf.PerlinNoise(wob, i * 0.02f) - 0.5f) * 3f;
                for (int k = -w - 1; k <= w + 1; k++)
                {
                    Vector2 q = c + side * k;
                    float f = Mathf.Clamp01(1f - Mathf.Abs(k) / (widthPx + 0.6f));
                    Dot((int)q.x, (int)q.y, s * f, s * Mathf.Clamp01(1f - Mathf.Abs(k) / (w + 2f)) * 0.7f);
                }
            }
            texDirty = true;
        }

        /// <summary>Entlangschrammen: die Unebenheiten der Wand ziehen Striche ueber das Blech, gegen die Bewegung des Autos.</summary>
        void Scrape(Vector3 lo, Vector3 hi, Vector3 inward, Vector3 slip, float dist, float strength)
        {
            if (Time.time - bristleTime > 0.35f) for (int i = 0; i < bristle.Length; i++) bristle[i] = Rnd();
            else if (Rnd() < 0.04f) bristle[(int)(Rnd() * bristle.Length) % bristle.Length] = Rnd();
            bristleTime = Time.time;
            slipAcc += dist;
            if (slipAcc < 0.35f) return;
            int count = Mathf.Min(16, (int)(slipAcc / 0.35f));
            slipAcc = 0;
            Vector3 dir = -slip.normalized, outw = -inward;
            bool flank = Mathf.Abs(outw.y) < 0.6f;
            for (int s = 0; s < count; s++)
            {
                float h = bristle[(int)(Rnd() * bristle.Length) % bristle.Length];
                Vector3 p = new Vector3(Mathf.Lerp(lo.x, hi.x, Rnd()), Mathf.Lerp(lo.y, hi.y, Rnd()), Mathf.Lerp(lo.z, hi.z, Rnd()));
                // Flanke: Karosserie steht zwischen Schweller und Guertellinie am weitesten vor
                if (flank) p.y = body.min.y + body.size.y * Mathf.Lerp(0.2f, 0.62f, h) + (Rnd() - 0.5f) * 0.02f;
                else p.x = body.center.x + body.size.x * (h - 0.5f) * 0.6f;
                if (hi.z - lo.z < 0.3f) p.z += (Rnd() - 0.5f) * 0.7f;
                float len = Mathf.Lerp(0.3f, 2.4f, Rnd() * Rnd()) * Mathf.Clamp01(0.3f + slip.magnitude / 15f);
                Vector3 q = p + dir * len;
                q = Vector3.Max(body.min, Vector3.Min(body.max, q));
                float st = strength * Mathf.Lerp(0.45f, 1.1f, Rnd());
                Stroke(p, q, outw, st, (Rnd() < 0.3f ? 3.5f : 1.1f) * res / 1024f);
            }
        }

        /// <summary>Aufprallstelle: matt gescheuerter Fleck mit Kerben.</summary>
        void Scuff(Vector3 p, Vector3 inward, float s, Vector3 span)
        {
            Vector3 outw = -inward;
            float r = 0.18f + 0.35f * s;
            Vector2 c = MapUV(Norm(p), outw) * res;
            int R = Mathf.CeilToInt(r / body.size.z * res);
            float off = Rnd() * 50f;
            for (int y = -R; y <= R; y++) for (int x = -R; x <= R; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y) / R;
                if (d > 1) continue;
                float n = Mathf.PerlinNoise(off + x * 0.13f, off + y * 0.13f);
                Dot((int)c.x + x, (int)c.y + y, (n - 0.45f) * 1.6f * s * (1 - d), (1 - d) * (0.3f + n) * s);
            }
            for (int i = 0; i < 3 + (int)(9 * s); i++)
            {
                Vector3 a = p + new Vector3(Rnd() - 0.5f, Rnd() - 0.5f, Rnd() - 0.5f) * r * 2.4f;
                Vector3 b = a + new Vector3(Rnd() - 0.5f, Rnd() - 0.5f, Rnd() - 0.5f) * r * 1.6f;
                Stroke(a, b, outw, 0.4f + 0.6f * s, 0.8f * res / 1024f);
            }
            texDirty = true;
        }

        // ---------------- Rechnen ----------------
        void FixedUpdate() { if (lattice == null) return; long t = System.Diagnostics.Stopwatch.GetTimestamp(); Schritt(); Zeiten.schaden += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Schritt()
        {
            PartsFixed(); MechanikSchritt(); BruchSchritt();
            double t0 = Time.realtimeSinceStartupAsDouble;
            bool was = lattice.awake > 0;
            if (lattice.Step(Time.fixedDeltaTime))
            {
                msSolve = System.Math.Max(msSolve, (Time.realtimeSinceStartupAsDouble - t0) * 1000);
                meshDirty = true;
                if (was && lattice.awake <= 0) Settle();
            }
        }

        /// <summary>Nach dem Verbiegen: Schaden je Seite, Stossflaechen und Fahrwerk anpassen.</summary>
        void Settle()
        {
            var d = lattice.disp;
            float cf = 0, cr = 0, cl = 0, cri = 0, ct = 0; int nf = 0, ns = 0, nt = 0;
            const int NX = DamageLattice.NX, NY = DamageLattice.NY, NZ = DamageLattice.NZ;
            for (int i = 0; i < d.Length; i++) if (!math.all(math.isfinite(d[i]))) { Debug.LogError("Schadensgitter instabil"); Repair(); return; }
            for (int y = 0; y < NY - 1; y++) for (int x = 0; x < NX; x++)
            { cf += Mathf.Max(0, -d[DamageLattice.Index(x, y, NZ - 1)].z); cr += Mathf.Max(0, d[DamageLattice.Index(x, y, 0)].z); nf++; }
            for (int y = 0; y < NY - 1; y++) for (int z = 0; z < NZ; z++)
            { cl += Mathf.Max(0, d[DamageLattice.Index(0, y, z)].x); cri += Mathf.Max(0, -d[DamageLattice.Index(NX - 1, y, z)].x); ns++; }
            for (int x = 0; x < NX; x++) for (int z = 2; z < NZ - 2; z++) { ct += Mathf.Max(0, -d[DamageLattice.Index(x, NY - 1, z)].y); nt++; }
            cf /= nf; cr /= nf; cl /= ns; cri /= ns; ct /= nt;
            front = Mathf.Clamp01(cf / 0.4f); rear = Mathf.Clamp01(cr / 0.4f);
            left = Mathf.Clamp01(cl / 0.14f); right = Mathf.Clamp01(cri / 0.14f); top = Mathf.Clamp01(ct / 0.14f);
            total = Mathf.Clamp01(front * 0.35f + rear * 0.25f + (left + right) * 0.2f + top * 0.2f);

            // Stossflaechen schrumpfen mit (nur kleiner werden, das schiebt nie jemanden weg)
            SetBox(lower, lowC, lowS, cl, cri, 0, cr, cf);
            SetBox(roof, roofC, roofS, cl * 0.5f, cri * 0.5f, ct, 0, 0); if (gebrochen) KastenKuerzen();

            // Folgen fuers Fahren
            float mech = Level <= 1 ? 0 : Level == 3 ? 1f : 0.4f;
            if (!player) mech = Mathf.Min(mech, 0.3f);
            car.dmgPower = 1f - 0.5f * front * mech;
            car.dmgAero = (1f - 0.6f * Mathf.Max(front, rear) * mech) * Mathf.Lerp(1f, PartsAero, mech);
            for (int i = 0; i < 4; i++)
            {
                float3 w = lattice.Sample(model.wheelCenters[i]);
                var wh = car.wheels[i];
                wh.offset = Vector3.ClampMagnitude(new Vector3(w.x, w.y * 0.3f, w.z), 0.10f);
                wh.camber = Mathf.Clamp(-w.x * 70f, -12f, 12f);
                wh.toe = player ? Mathf.Clamp((w.x * 30f + (wh.left ? -w.z : w.z) * 12f) * mech, -5f, 5f) : 0;
            }
        }

        static void SetBox(BoxCollider b, Vector3 c, Vector3 s, float l, float r, float t, float back, float fr)
        {
            Vector3 lo = c - s * 0.5f, hi = c + s * 0.5f;
            lo.x += l; hi.x -= r; hi.y -= t; lo.z += back; hi.z -= fr;
            b.center = (lo + hi) * 0.5f; b.size = hi - lo;
        }

        void LateUpdate()
        {
            if (lattice == null) return;
            Fertig(false); PartsLate(); Brennen(); ReifenLate();
            if (schneiden != null) { } else if (hoch >= 0) Hochladen();
            else if (meshDirty && (Time.time - meshTime > (verts > 100000 ? (Application.isMobilePlatform ? 0.2f : 0.1f) : 0.03f) || meshTime > Time.time))
            {
                meshTime = Time.time; meshDirty = false;
                SkinStart();
            }
            if (texDirty && (Time.time - texTime > (player ? 0.1f : 0.3f) || texTime > Time.time))
            {
                double t0 = Time.realtimeSinceStartupAsDouble;
                texTime = Time.time; texDirty = false;
                tex.LoadRawTextureData(px); tex.Apply(false);
                msTex = System.Math.Max(msTex, (Time.realtimeSinceStartupAsDouble - t0) * 1000);
            }
            // Kuehlerqualm bei schwerem Frontschaden
            if (front > 0.45f && Level > 0 && !kaputt && Time.timeScale > 0)
            {
                smokeAcc += Time.deltaTime * 14f * front;
                while (smokeAcc > 1) { smokeAcc -= 1; CrashFx.Smoke(transform.TransformPoint(new Vector3(0, body.max.y * 0.6f, body.max.z - 0.7f)), car.rb.linearVelocity); }
            }
        }

        // Verbiegen in zwei Schritten: Nebenthreads rechnen, danach werden je Bild nur einige Netze hochgeladen
        NativeArray<float3> dispKopie; JobHandle skinJob; int hoch = -1, warten; readonly List<Panel> neu = new List<Panel>();

        bool Betroffen(Panel pn)
        {
            if (pn.bent) return true;
            const int S = DamageLattice.NX * DamageLattice.NY; float m = 0;
            for (int i = pn.lo * S; i < (pn.hi + 1) * S; i++) m = math.max(m, math.lengthsq(dispKopie[i]));
            return m > 1e-6f;
        }

        void SkinStart(bool alle = false)
        {
            double t0 = Time.realtimeSinceStartupAsDouble;
            dispKopie.CopyFrom(lattice.disp); neu.Clear(); skinJob = default;
            foreach (var pn in panels)
            {
                if (!alle && !Betroffen(pn)) continue;
                pn.bent = !alle; neu.Add(pn);
                skinJob = JobHandle.CombineDependencies(skinJob, new DamageLattice.Skin
                {
                    disp = dispKopie, srcPos = pn.p, srcNormal = pn.n, outPos = pn.op, outNormal = pn.on, outRest = pn.rest,
                    min = lattice.min, size = lattice.size
                }.Schedule(pn.p.Length, 1024));
            }
            JobHandle.ScheduleBatchedJobs(); hoch = 0; warten = 0;
            msSkin = System.Math.Max(msSkin, (Time.realtimeSinceStartupAsDouble - t0) * 1000);
        }

        void Hochladen(bool alles = false)
        {
            if (!alles && !skinJob.IsCompleted && ++warten < 4) return;
            double t0 = Time.realtimeSinceStartupAsDouble;
            skinJob.Complete();
            const UnityEngine.Rendering.MeshUpdateFlags F = UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices;
            for (int punkte = 0; hoch < neu.Count && (alles || punkte < 40000); hoch++)
            {
                var pn = neu[hoch]; int n = pn.op.Length; punkte += n;
                pn.mesh.SetVertices(pn.op, 0, n, F); pn.mesh.SetNormals(pn.on, 0, n, F); pn.mesh.SetUVs(3, pn.rest, 0, n, F);
            }
            if (hoch >= neu.Count) hoch = -1;
            msSkin = System.Math.Max(msSkin, (Time.realtimeSinceStartupAsDouble - t0) * 1000);
        }

        /// <summary>Sofort und vollstaendig (Laden, Reparatur, Abreissen).</summary>
        void SkinNow(bool alle = false)
        {
            if (hoch >= 0) Hochladen(true);
            SkinStart(alle); Hochladen(true);
        }

        /// <summary>Alles wie neu.</summary>
        public void Repair()
        {
            front = rear = left = right = top = total = maxHit = 0; seed = 7;
            repairs++; if (lichter) lichter.Heil(); if (schmutz) schmutz.Sauber();
            if (car)
            {
                car.dmgPower = car.dmgAero = 1f;
                foreach (var w in car.wheels) { w.offset = Vector3.zero; w.camber = w.toe = 0; }
            }
            MechanikReparieren();
            if (lattice == null) return;
            lattice.Repair();
            PartsRepair();
            for (int i = 0; i < px.Length; i++) px[i] = 0;
            texDirty = false; tex.LoadRawTextureData(px); tex.Apply(false);
            meshDirty = false; SkinNow(true);
            lower.center = lowC; lower.size = lowS; roof.center = roofC; roof.size = roofS;
        }

        // Selbsttest: groesste Verschiebung im Blech und in der Fahrgastzelle
        public void Measure(out float skin, out float cabin, out float scratched)
        {
            skin = cabin = scratched = 0; if (hoch >= 0) Hochladen(true);
            foreach (var pn in panels) for (int i = 0; i < pn.p.Length; i++) skin = Mathf.Max(skin, (pn.op[i] - pn.p[i]).magnitude);
            if (lattice == null) return;
            cabin = math.length(lattice.Sample(model.eye));
            int n = 0; for (int i = 0; i < px.Length; i += 2) if (px[i] > 60) n++;
            scratched = n / (px.Length * 0.5f);
        }

        void OnDestroy()
        {
            Abbrechen();
            skinJob.Complete(); if (dispKopie.IsCreated) dispKopie.Dispose(); ReifenHeilen(); if (haelfte) Destroy(haelfte); if (pfuetze) Destroy(pfuetze.gameObject); if (feuerschein) Destroy(feuerschein.gameObject);
            foreach (var g in radTeil) if (g) Destroy(g);
            foreach (var l in loose) { if (l.debris) Destroy(l.debris); if (l.reserve) Destroy(l.reserve); }
            foreach (var pn in panels) { pn.p.Dispose(); pn.n.Dispose(); pn.op.Dispose(); pn.on.Dispose(); pn.rest.Dispose(); Destroy(pn.mesh); }
            panels.Clear();
            foreach (var (r, _) in painted) if (r) foreach (var m in r.sharedMaterials) if (m && m.HasProperty("_DamageTex")) Destroy(m);
            if (px.IsCreated) px.Dispose();
            if (tex) Destroy(tex);
            lattice?.Dispose(); lattice = null;
        }
    }
}
