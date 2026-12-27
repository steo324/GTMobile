using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

namespace GT
{
    /// <summary>Abreissbare Teile: erst locker (haengen, klappern), nach harten Treffern fallen sie verbeult auf die Strecke.</summary>
    public partial class CarDamage
    {
        class Loose
        {
            public CarModel.Piece d; public Panel pn; public Renderer r;
            public float hp = 1, limit, mass, breakAt = -1; public bool off; public int side = 1; public GameObject debris, reserve; public Vector3 push;
        }
        readonly List<Loose> loose = new List<Loose>();
        static readonly List<GameObject> field = new List<GameObject>();   // alles, was auf der Strecke liegt
        public int Lost { get { int n = 0; foreach (var l in loose) if (l.off) n++; return n; } }
        public string LostNames { get { var s = new List<string>(); foreach (var l in loose) if (l.off) s.Add(l.d.name); else if (l.hp < 0.45f) s.Add("(" + l.d.name + ")"); return s.Count == 0 ? "-" : string.Join(" ", s); } }
        public bool Has(string piece) { foreach (var p in model.pieces) if (p.name == piece) return true; return false; }
        public bool IsOff(string piece) { foreach (var l in loose) if (l.d.name == piece) return l.off; return false; }
        public static int DebrisCount { get { field.RemoveAll(g => !g); return field.Count; } }

        void PrepareParts()
        {
            foreach (var p in model.pieces)
            {
                var pn = panels.Find(q => q.mf.transform == p.t);
                if (pn == null) continue;
                var (lim, m) = p.name.StartsWith("Stoss") ? (9f, 8f) : p.name.StartsWith("Haube") ? (19f, 14f) : p.name.StartsWith("Klappe") ? (15f, 12f)
                    : p.name.StartsWith("Tuer") ? (14f, 16f) : p.name.StartsWith("Spiegel") ? (3.5f, 1.5f) : p.name.StartsWith("Fluegel") ? (8f, 7f) : (8f, 3f);
                loose.Add(new Loose { d = p, pn = pn, r = pn.mf.GetComponent<Renderer>(), limit = lim, mass = m });
            }
            foreach (var l in loose) Reserve(l);
        }

        /// <summary>Das abgefallene Teil liegt fertig, aber abgeschaltet bereit (auch von hinten sichtbar, eigener Ursprung in der Mitte).</summary>
        void Reserve(Loose l)
        {
            if (l.reserve) return;
            var m = Instantiate(l.pn.orig); m.name = "Truemmerteil"; m.MarkDynamic(); m.SetUVs(2, l.pn.n);
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s); var t2 = new int[t.Length * 2]; t.CopyTo(t2, 0);
                for (int i = 0; i < t.Length; i += 3) { t2[t.Length + i] = t[i]; t2[t.Length + i + 1] = t[i + 2]; t2[t.Length + i + 2] = t[i + 1]; }
                m.SetTriangles(t2, s);
            }
            var go = l.reserve = new GameObject("Truemmer " + l.d.name) { layer = 2 }; go.SetActive(false);
            var bild = new GameObject("Blech") { layer = 2 }; bild.transform.SetParent(go.transform, false);
            bild.AddComponent<MeshFilter>().sharedMesh = m; bild.AddComponent<MeshRenderer>();
            go.AddComponent<BoxCollider>().sharedMaterial = truemmerMat ??= new PhysicsMaterial("Truemmer") { dynamicFriction = 0.55f, staticFriction = 0.6f, bounciness = 0.15f };
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = l.mass; rb.linearDamping = 0.12f; rb.angularDamping = 0.5f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            go.AddComponent<Debris>().mesh = m;
        }
        static PhysicsMaterial truemmerMat;

        /// <summary>Treffer auf die Halterungen verteilen: nah voll, der Rest spuert nur die Erschuetterung.</summary>
        void Wear(Vector3 lp, Vector3 inward, float dv)
        {
            foreach (var l in loose)
            {
                if (l.off || l.breakAt > 0) continue;
                float dist = Vector3.Distance(lp, l.d.b.ClosestPoint(lp));
                float w = Mathf.Max(0.22f, 1f - Mathf.Max(0, dist - 0.35f) / 0.8f);
                float d = Mathf.Max(0, dv * w - 2.5f) / l.limit * (Level == 3 ? 1.25f : 1f);
                if (d <= 0) continue;
                l.hp -= d; l.side = lp.x > l.d.b.center.x ? 1 : -1; l.push = inward;
                if (l.hp <= 0) l.breakAt = Time.time + 0.09f;      // erst mitverbiegen, dann abreissen
            }
        }

        void Rub(Vector3 lp, Vector3 inward, float dist)
        {
            foreach (var l in loose)
                if (!l.off && l.breakAt < 0 && l.limit < 10 && Vector3.Distance(lp, l.d.b.ClosestPoint(lp)) < 0.3f)
                { l.hp -= dist * (l.limit < 4 ? 0.05f : 0.006f); l.push = inward; if (l.hp <= 0) l.breakAt = Time.time; }
        }

        float PartsAero
        {
            get
            {
                float f = 1;
                foreach (var l in loose) if (l.off) f *= l.d.name.StartsWith("Fluegel") ? 0.6f : l.limit > 5 ? 0.92f : 1f;
                return f;
            }
        }

        void PartsFixed()
        {
            foreach (var l in loose) if (l.breakAt > 0 && Time.time >= l.breakAt) { double t0 = Time.realtimeSinceStartupAsDouble; TearOff(l); msTear = System.Math.Max(msTear, (Time.realtimeSinceStartupAsDouble - t0) * 1000); }
        }

        void TearOff(Loose l)
        {
            l.breakAt = -1; l.off = true; l.hp = 0;
            Reserve(l);
            // nur dieses Teil auf den neuesten Stand bringen
            skinJob.Complete();
            var go = l.reserve; l.reserve = null; var m = go.GetComponent<Debris>().mesh;
            new DamageLattice.Skin { disp = lattice.disp, srcPos = l.pn.p, srcNormal = l.pn.n, outPos = l.pn.op, outNormal = l.pn.on, outRest = l.pn.rest, min = lattice.min, size = lattice.size }.Schedule(l.pn.p.Length, 1024).Complete();
            l.pn.bent = true;
            m.SetVertices(l.pn.op); m.SetNormals(l.pn.on); m.SetUVs(3, l.pn.rest); m.RecalculateBounds();
            var b = m.bounds; Vector3 c = b.center;
            var part = l.d.t;
            Vector3 world = part.TransformPoint(c);
            go.transform.SetPositionAndRotation(world, part.rotation);
            var bild = go.transform.GetChild(0); bild.localPosition = -c; bild.GetComponent<MeshRenderer>().sharedMaterials = l.r.sharedMaterials;
            var box = go.GetComponent<BoxCollider>();
            box.size = Vector3.Max(b.size * 0.85f, Vector3.one * 0.06f);
            go.SetActive(true);
            Physics.IgnoreCollision(box, lower); Physics.IgnoreCollision(box, roof);
            var rb = go.GetComponent<Rigidbody>();
            Vector3 away = transform.TransformDirection((c - body.center).normalized + l.push * 0.4f);
            float sp = car.rb.linearVelocity.magnitude;
            rb.linearVelocity = car.rb.GetPointVelocity(world) * 0.8f + away * Random.Range(0.8f, 2f) + Vector3.up * Random.Range(1f, 2.2f + Mathf.Min(sp, 30f) * 0.05f);
            rb.angularVelocity = Random.insideUnitSphere * (2f + Mathf.Min(sp, 30f) * 0.2f);
            l.debris = go; l.r.enabled = false;
            field.RemoveAll(g => !g);
            field.Add(go);
            int max = Application.isMobilePlatform ? 18 : 30;
            while (field.Count > max) { Destroy(field[0]); field.RemoveAt(0); }
            CrashFx.Hit(this, world, away, 4f, Color.gray);
            if (Level > 1) car.dmgAero *= Mathf.Lerp(1f, l.d.name.StartsWith("Fluegel") ? 0.6f : l.limit > 5 ? 0.92f : 1f, player ? Level == 3 ? 1f : 0.4f : 0.3f);
        }

        /// <summary>Lockere Teile haengen schief und klappern im Fahrtwind.</summary>
        void PartsLate()
        {
            float sp = car.rb.linearVelocity.magnitude;
            foreach (var l in loose)
            {
                if (l.off) continue;
                float k = Mathf.Clamp01((0.45f - l.hp) / 0.45f);
                if (k <= 0) continue;
                float shake = Mathf.Sin(Time.time * 31f + l.limit) * Mathf.Min(sp, 40f) * 0.03f * k;
                var b = l.d.b; string n = l.d.name; Vector3 h; Quaternion q;
                if (n.StartsWith("Haube")) { h = new Vector3(b.center.x, b.max.y, b.min.z); q = Quaternion.Euler(-(player ? 9f : 20f) * k - shake * 2, 0, 0); }
                else if (n.StartsWith("Klappe")) { h = new Vector3(b.center.x, b.max.y, b.max.z); q = Quaternion.Euler(20f * k + shake * 2, 0, 0); }
                else if (n.StartsWith("Tuer")) { h = new Vector3(b.center.x, b.center.y, b.max.z); q = Quaternion.Euler(0, (b.center.x < 0 ? 1 : -1) * (12f * k + Mathf.Abs(shake)), 0); }
                else if (n.StartsWith("Spiegel") || n.StartsWith("Ohr")) { h = new Vector3(b.center.x < 0 ? b.max.x : b.min.x, b.min.y, b.center.z); q = Quaternion.Euler(-20f * k + shake * 3, 0, (b.center.x < 0 ? 1 : -1) * 15f * k); }
                else { h = new Vector3(b.center.x - l.side * b.extents.x, b.max.y, b.center.z); q = Quaternion.Euler(0, 0, -l.side * (5f * k + Mathf.Abs(shake) * 0.4f)); }
                l.d.t.localRotation = q; l.d.t.localPosition = h - q * h;
            }
        }

        void PartsRepair()
        {
            foreach (var l in loose)
            {
                l.hp = 1; l.off = false; l.breakAt = -1; l.r.enabled = true;
                l.d.t.localRotation = Quaternion.identity; l.d.t.localPosition = Vector3.zero;
                if (l.debris) Destroy(l.debris);
                l.debris = null;
                Reserve(l);
            }
        }

        // Selbsttest: liegen die Teile vernuenftig (nicht durch den Boden, nicht weggeschossen)?
        public bool DebrisOk(float ground)
        {
            foreach (var l in loose) if (l.debris)
            {
                var p = l.debris.transform.position;
                if (p.y < ground - 0.3f || (p - transform.position).magnitude > 150f || float.IsNaN(p.x)) return false;
            }
            return true;
        }
    }

    /// <summary>Teil auf der Strecke: verschwindet nach einer Weile.</summary>
    public class Debris : MonoBehaviour
    {
        public Mesh mesh; float age;
        void Update() { age += Time.deltaTime; if (age > 45f) Destroy(gameObject); }
        void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
