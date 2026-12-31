using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine; using Random = UnityEngine.Random;

namespace GT
{
    /// <summary>Raeder zwischen heil und abgerissen: die Felge bekommt Schlag und Dellen, der Reifen platzt, liegt platt auf und zerfetzt beim Weiterfahren.</summary>
    public partial class CarDamage
    {
        class RadNetz { public Mesh orig, mesh; public MeshFilter mf; public NativeArray<float3> p, basis, aus; public Matrix4x4 zu, weg; }
        readonly List<RadNetz>[] radNetz = new List<RadNetz>[4]; readonly float[] schlag = new float[4], delle = new float[4], fetzen = new float[4], platztAb = new float[4]; readonly bool[] zerfetzt = new bool[4]; readonly float[] spinAlt = new float[4]; float gummiAcc;
        /// <summary>Selbsttest: geplatzte Reifen und staerkste Verformung einer Felge (m).</summary>
        public int Platte { get { int n = 0; foreach (var w in car.wheels) if (w.platt > 0 && !w.ab) n++; return n; } }
        public float Felgenschlag { get { float m = 0; foreach (float s in schlag) m = Mathf.Max(m, s); return m; } }

        /// <summary>Rad hat etwas abbekommen (radHp): Felge verbiegen, ab der Haelfte platzt der Reifen.</summary>
        void RadSchaden(int i, float vorher)
        {
            float hp = radHp[i]; if (hp >= vorher || hp <= 0) return; float s = Mathf.Clamp01(1 - hp);
            if (schlag[i] == 0) delle[i] = Random.Range(0f, 6.28f); schlag[i] = Mathf.Max(schlag[i], s); if (hp < 0.55f && car.wheels[i].platt == 0) Platzen(i); RadFormen(i);
        }

        void Platzen(int i)
        {
            var w = car.wheels[i]; if (w.ab || w.platt > 0) return; w.platt = player ? 1f : 0.35f; platztAb[i] = Time.time; if (w.visual && !CrashFx.Still) CrashFx.Reifenplatzer(w.visual.position - Vector3.up * car.wheelRadius * 0.7f, car.rb.linearVelocity, transform.right * (w.left ? -1 : 1));
        }

        List<RadNetz> Netze(int i)
        {
            if (radNetz[i] != null) return radNetz[i]; var l = radNetz[i] = new List<RadNetz>(); var v = car.wheels[i].visual; if (!v) return l;
            foreach (var mf in v.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (!m || !m.isReadable || mf.name.StartsWith("Brems") || m.vertexCount > 60000) continue; var n = new RadNetz { mf = mf, orig = m, mesh = Instantiate(m) }; n.mesh.MarkDynamic();
                n.weg = v.worldToLocalMatrix * mf.transform.localToWorldMatrix; n.zu = n.weg.inverse; var vs = m.vertices; const Allocator A = Allocator.Persistent; n.p = new NativeArray<float3>(vs.Length, A); n.basis = new NativeArray<float3>(vs.Length, A); n.aus = new NativeArray<float3>(vs.Length, A);
                for (int k = 0; k < vs.Length; k++) n.p[k] = n.weg.MultiplyPoint3x4(vs[k]); var b = n.mesh.bounds; b.Expand(b.size.magnitude * 0.3f); n.mesh.bounds = b; mf.sharedMesh = n.mesh; l.Add(n);
            }
            return l;
        }

        /// <summary>Bleibende Verformung (dreht sich mit) neu rechnen.</summary>
        void RadFormen(int i)
        {
            float R = car.wheelRadius / Mathf.Max(0.01f, car.wheels[i].visual ? car.wheels[i].visual.lossyScale.y : 1);
            foreach (var n in Netze(i)) { new Form { p = n.p, aus = n.basis, R = R, s = schlag[i], wo = delle[i], fetzen = zerfetzt[i] ? 1 : 0 }.Schedule(n.p.Length, 1024).Complete(); Auflegen(n, 0, 0, R); }
            spinAlt[i] = 9999;
        }
        void Auflegen(RadNetz n, float spin, float tief, float R)
        {
            new Platt { p = n.basis, aus = n.aus, zu = n.zu, spin = spin, tief = tief, R = R }.Schedule(n.p.Length, 1024).Complete(); n.mesh.SetVertices(n.aus, 0, n.aus.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
        }

        [BurstCompile] struct Form : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> p; [WriteOnly] public NativeArray<float3> aus; public float R, s, wo, fetzen;
            public void Execute(int i)
            {
                float3 q = p[i]; float r = math.length(q.yz); if (r < 1e-4f) { aus[i] = q; return; } float w = math.atan2(q.z, q.y), a = r / R; float2 d = q.yz / r;
                float g = math.cos(w - wo) * 0.5f + 0.5f, dell = math.pow(g, 9), g2 = math.pow(math.cos(w - wo - 2.4f) * 0.5f + 0.5f, 14), k = math.smoothstep(0.3f, 0.95f, a);
                float nr = r * (1 - s * k * (0.17f * dell + 0.08f * g2)); q.x += R * s * a * (0.075f * math.sin(w - wo + 0.6f) + 0.10f * dell * k);                          // Hoehen- und Seitenschlag
                if (fetzen > 0.5f && a > 0.76f) { float n = noise.snoise(new float2(w * 2.2f, wo)); if (n < 0.25f) nr = math.min(nr, R * 0.76f); else { nr *= 1 + 0.10f * n; q.x += R * 0.22f * noise.snoise(new float2(w * 5, 3 + wo)); } }      // nur noch Gummistreifen auf der Felge
                q.yz = d * nr; aus[i] = q;
            }
        }
        /// <summary>Platter Reifen: die Lauffläche liegt flach auf dem Boden, die Flanken quellen heraus. Haengt am Boden, dreht sich also nicht mit.</summary>
        [BurstCompile] struct Platt : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> p; [WriteOnly] public NativeArray<float3> aus; public float4x4 zu; public float spin, tief, R;
            public void Execute(int i)
            {
                float3 q = p[i]; if (tief > 0)
                {
                    float s = math.sin(spin), c = math.cos(spin); float y = q.y * c - q.z * s, z = q.y * s + q.z * c, boden = -(R - tief), r = math.length(q.yz) / R;
                    if (r > 0.70f) { float unten = math.saturate((-y / R - 0.35f) / 0.65f), voll = math.saturate((r - 0.70f) / 0.2f); q.x += math.sign(q.x) * unten * unten * voll * tief * 0.75f; if (y < boden) { z *= 1 + (boden - y) / R * 0.4f; y = boden; } else if (y < 0) y -= unten * voll * 0; }
                    q.y = y * c + z * s; q.z = -y * s + z * c;
                }
                aus[i] = math.transform(zu, q);
            }
        }

        void ReifenLate()
        {
            var kam = CarCamera.Haupt;
            for (int i = 0; i < 4; i++)
            {
                var w = car.wheels[i]; if (w.platt <= 0 || w.ab || !w.visual) continue; float v = car.rb.linearVelocity.magnitude, R = car.wheelRadius / Mathf.Max(0.01f, w.visual.lossyScale.y);
                if (Time.timeScale > 0 && w.grounded && v > 6)
                {
                    // auf der Felge weiterfahren: der Gummi loest sich auf, danach schleift Metall auf Asphalt
                    if (!zerfetzt[i])
                    {
                        fetzen[i] += Time.deltaTime * v / 420f; gummiAcc += Time.deltaTime * v * 0.25f; while (gummiAcc > 1) { gummiAcc -= 1; CrashFx.Gummi(w.contact, car.rb.linearVelocity, 1); }
                        if (fetzen[i] > 1) { zerfetzt[i] = true; if (player) w.platt = 1.4f; RadFormen(i); CrashFx.Gummi(w.contact, car.rb.linearVelocity, 26); }
                    }
                    else CrashFx.Scrape(this, w.contact, car.rb.linearVelocity * 0.6f, Mathf.Min(v, 16f), Time.deltaTime);
                }
                if (car.fern || !kam || (kam.transform.position - w.visual.position).sqrMagnitude > 30 * 30) continue; float dreh = Mathf.Repeat(w.spin, 360); if (Mathf.Abs(dreh - spinAlt[i]) < 0.5f) continue; spinAlt[i] = dreh;
                float tief = (zerfetzt[i] ? 0.02f : 0.062f) * R / 0.34f * Mathf.Clamp01((Time.time - platztAb[i]) * 9f + 0.15f); foreach (var n in Netze(i)) Auflegen(n, dreh * Mathf.Deg2Rad, tief, R);
            }
        }

        void ReifenHeilen(bool alles = false)
        {
            for (int i = 0; i < 4; i++)
            {
                schlag[i] = fetzen[i] = 0; zerfetzt[i] = false; if (car) car.wheels[i].platt = 0; if (radNetz[i] == null) continue;
                foreach (var n in radNetz[i]) { if (n.mf) n.mf.sharedMesh = n.orig; n.p.Dispose(); n.basis.Dispose(); n.aus.Dispose(); if (n.mesh) Destroy(n.mesh); } radNetz[i] = null;
            }
        }
    }
}
