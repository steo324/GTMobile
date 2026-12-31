using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Traggitter der Karosserie: Knoten (Nodes), verbunden durch Streben (Beams). Ein Aufprall drueckt eine Ebene ins Gitter;
    /// Streben, die ueber ihre Streckgrenze gestaucht oder gedehnt werden, behalten die neue Laenge (plastisch), der Rest federt zurueck.
    /// Der Fahrgastraum ist verankert und steifer (Sicherheitszelle), Front und Heck sind Knautschzonen. Rechnet in Autokoordinaten.
    /// </summary>
    public class DamageLattice : System.IDisposable
    {
        public const int NX = 5, NY = 4, NZ = 11, Count = NX * NY * NZ;

        public struct Beam { public int a, b; public float rest, rest0, stiff, yield; }

        /// <summary>Eindringende Ebene. n zeigt ins Auto hinein.</summary>
        public struct Press { public float3 n, c; public float support, depth, done, radius, age, minSupport; }

        public NativeArray<float3> rest, pos, vel, disp;
        NativeArray<byte> anchored;
        NativeArray<Beam> beams;
        NativeArray<Press> presses;
        int pressCount;
        public readonly float3 min, size;
        float4 verzugZiel, verzug;             // Rahmen: Banane quer, Durchhang, Verdrehung, Schiebung
        public float Verzogen => math.cmax(math.abs(verzug));
        public float awake;                    // Restzeit, in der gerechnet wird

        public static int Index(int x, int y, int z) => (z * NY + y) * NX + x;

        public DamageLattice(Bounds b)
        {
            min = b.min; size = b.size;
            rest = new NativeArray<float3>(Count, Allocator.Persistent);
            pos = new NativeArray<float3>(Count, Allocator.Persistent);
            vel = new NativeArray<float3>(Count, Allocator.Persistent);
            disp = new NativeArray<float3>(Count, Allocator.Persistent);
            anchored = new NativeArray<byte>(Count, Allocator.Persistent);
            presses = new NativeArray<Press>(8, Allocator.Persistent);
            var list = new System.Collections.Generic.List<Beam>();
            for (int z = 0; z < NZ; z++) for (int y = 0; y < NY; y++) for (int x = 0; x < NX; x++)
            {
                int i = Index(x, y, z);
                rest[i] = pos[i] = min + size * new float3(x / (NX - 1f), y / (NY - 1f), z / (NZ - 1f));
                // Bodengruppe/Zelle zwischen den Achsen
                anchored[i] = (byte)(x > 0 && x < NX - 1 && y < NY - 1 && z >= 3 && z <= 7 ? 1 : 0);
            }
            // Streben zu den Nachbarn: Kanten, Flaechen- und Raumdiagonalen (jede einmal)
            for (int z = 0; z < NZ; z++) for (int y = 0; y < NY; y++) for (int x = 0; x < NX; x++)
                for (int dz = 0; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dz == 0 && (dy < 0 || dy == 0 && dx <= 0)) continue;
                    int X = x + dx, Y = y + dy, Z = z + dz;
                    if (X < 0 || Y < 0 || X >= NX || Y >= NY || Z >= NZ) continue;
                    int a = Index(x, y, z), b2 = Index(X, Y, Z);
                    if (anchored[a] == 1 && anchored[b2] == 1) continue;
                    float mid = (z + Z) * 0.5f;
                    bool cell = mid >= 2.5f && mid <= 7.5f;
                    float l = math.distance(rest[a], rest[b2]);
                    list.Add(new Beam { a = a, b = b2, rest = l, rest0 = l, stiff = cell ? 0.85f : 0.45f, yield = cell ? 0.05f : 0.015f });
                }
            beams = new NativeArray<Beam>(list.ToArray(), Allocator.Persistent);
        }

        public int BeamCount => beams.Length;

        public void Dispose()
        {
            if (!rest.IsCreated) return;
            rest.Dispose(); pos.Dispose(); vel.Dispose(); disp.Dispose(); anchored.Dispose(); beams.Dispose(); presses.Dispose();
        }

        public void Repair()
        {
            pressCount = 0; awake = 0; verzug = verzugZiel = 0;
            for (int i = 0; i < Count; i++) { pos[i] = rest[i]; vel[i] = disp[i] = 0; }
            for (int i = 0; i < beams.Length; i++) { var b = beams[i]; b.rest = b.rest0; beams[i] = b; }
        }

        static float Falloff(float3 p, in Press q)
        {
            float3 d = p - q.c; d -= q.n * math.dot(d, q.n);
            float r = math.max(0, math.length(d) - q.radius);
            return r * r * 1.4f;
        }

        /// <summary>Aufprall: Punkt und Richtung in Autokoordinaten, Tiefe in m; radius gross = flache Wand.</summary>
        public void Hit(float3 point, float3 inward, float depth, float radius)
        {
            awake = 0.5f;
            // Der ganze Rahmen gibt nach: seitlich wird er krumm, frontal knickt der Boden, ein Treffer an der Ecke verdreht ihn
            {
                float hart = depth / 0.028f - 7f; if (hart > 0)
                {
                    float3 mit = min + size * 0.5f; float zn = math.clamp((point.z - mit.z) / (size.z * 0.5f), -1, 1), rand = math.abs(zn), xn = math.clamp((point.x - mit.x) / (size.x * 0.5f), -1, 1), laengs = math.abs(inward.z), quer = inward.x;
                    verzugZiel += new float4(-quer * 0.013f * hart * (1 - rand), laengs * 0.0045f * hart, laengs * xn * 0.0045f * hart * math.sign(point.z - mit.z), quer * 0.009f * hart * rand * math.sign(zn));
                    float4 g = new float4(0.30f, 0.12f, 0.15f, 0.20f); verzugZiel = math.clamp(verzugZiel, -g, g);
                }
            }
            float tief = math.lerp(0.6f, 0.95f, math.saturate((depth - 0.95f) / 0.7f));      // weit jenseits von 120 km/h gibt auch der Vorbau vor der Zelle nach
            // laufender Aufprall aus derselben Richtung: tiefer druecken statt neu ansetzen
            for (int i = 0; i < pressCount; i++)
            {
                var o = presses[i];
                if (o.age < 0.25f && math.dot(o.n, inward) > 0.9f && (radius > 3f || math.distance(o.c, point) < 0.8f))
                { o.depth = math.min(math.max(tief, o.depth), o.depth + depth); o.age = 0; presses[i] = o; return; }
            }
            if (pressCount >= presses.Length) return;
            var q = new Press { n = inward, c = point, radius = radius, depth = math.min(tief, depth), support = -1e9f };
            for (int i = 0; i < Count; i++) q.support = math.max(q.support, math.dot(pos[i], -inward) - Falloff(pos[i], q));
            // weiter als bis hier gibt die Karosserie nie nach
            float3 ctr = min + size * 0.5f, a = math.abs(inward);
            q.minSupport = math.dot(ctr, -inward) + math.dot(a, size * 0.5f * new float3(0.72f, 0.72f, math.lerp(0.74f, 0.58f, (tief - 0.6f) / 0.35f)));
            presses[pressCount++] = q;
        }

        /// <summary>Einen Physikschritt rechnen; true = es hat sich etwas bewegt.</summary>
        public bool Step(float dt)
        {
            if (awake <= 0) return false;
            awake -= dt;
            int teile = Mathf.CeilToInt(dt / 0.0085f);      // im Replay im Zeitraffer sind die Physikschritte laenger
            for (int k = 0; k < teile; k++) new Solve { rest = rest, pos = pos, vel = vel, disp = disp, anchored = anchored, beams = beams, presses = presses, pressCount = pressCount, dt = dt / teile }.Run();
            verzug = awake <= 0 ? verzugZiel : verzug + (verzugZiel - verzug) * math.min(1, dt * 14f);
            if (math.any(verzug != 0))
            {
                float3 mit = min + size * 0.5f; for (int i = 0; i < Count; i++)
                {
                    float3 r = rest[i] - mit; float z = r.z / (size.z * 0.5f), c = z * z - 0.33f; disp[i] += new float3(verzug.x * c + verzug.w * z * math.abs(z) - verzug.z * z * r.y, verzug.y * c + verzug.z * z * r.x, 0);
                }
            }
            int n = 0;
            for (int i = 0; i < pressCount; i++) if (presses[i].age < 0.25f) presses[n++] = presses[i];
            pressCount = n;
            if (awake <= 0) for (int i = 0; i < Count; i++) vel[i] = 0;
            return true;
        }

        [BurstCompile]
        struct Solve : IJob
        {
            [ReadOnly] public NativeArray<float3> rest;
            public NativeArray<float3> pos, vel, disp;
            [ReadOnly] public NativeArray<byte> anchored;
            public NativeArray<Beam> beams;
            public NativeArray<Press> presses;
            public int pressCount;
            public float dt;

            public void Execute()
            {
                const int Sub = 3, Iter = 3;
                float h = dt / Sub, damp = math.exp(-14f * h);
                var prev = new NativeArray<float3>(pos.Length, Allocator.Temp);
                for (int s = 0; s < Sub; s++)
                {
                    for (int i = 0; i < pos.Length; i++)
                    {
                        prev[i] = pos[i];
                        if (anchored[i] == 0) pos[i] += vel[i] * h;
                    }
                    for (int k = 0; k < pressCount; k++)
                    {
                        var q = presses[k];
                        q.age += h;
                        q.done = math.min(q.depth, q.done + math.max(q.depth, 0.08f) / 0.07f * h);
                        presses[k] = q;
                    }
                    for (int it = 0; it < Iter; it++)
                    {
                        for (int b = 0; b < beams.Length; b++)
                        {
                            var m = beams[b];
                            float3 d = pos[m.b] - pos[m.a];
                            float l = math.length(d);
                            if (l < 1e-4f) continue;
                            float wa = 1 - anchored[m.a], wb = 1 - anchored[m.b];
                            float3 c = d * ((l - m.rest) / l * m.stiff / (wa + wb));
                            pos[m.a] += c * wa; pos[m.b] -= c * wb;
                        }
                        for (int k = 0; k < pressCount; k++)
                        {
                            var q = presses[k];
                            if (q.age > 0.12f && q.done >= q.depth) continue;   // Hindernis wieder weg
                            float lim = math.max(q.support - q.done, math.min(q.support, q.minSupport));
                            for (int i = 0; i < pos.Length; i++)
                            {
                                if (anchored[i] == 1) continue;
                                float over = math.dot(pos[i], -q.n) - lim - Falloff(pos[i], q);
                                if (over > 0) pos[i] += q.n * over;
                            }
                        }
                    }
                    // Streckgrenze: bleibende Laengenaenderung
                    for (int b = 0; b < beams.Length; b++)
                    {
                        var m = beams[b];
                        float l = math.distance(pos[m.b], pos[m.a]);
                        if (l < m.rest * (1 - m.yield)) m.rest = math.max(l / (1 - m.yield), m.rest0 * 0.25f);
                        else if (l > m.rest * (1 + m.yield)) m.rest = math.min(l / (1 + m.yield), m.rest0 * 1.35f);
                        else continue;
                        beams[b] = m;
                    }
                    for (int i = 0; i < pos.Length; i++)
                    {
                        float3 v = (pos[i] - prev[i]) / h * damp;
                        float sp = math.length(v);
                        vel[i] = sp > 12f ? v * (12f / sp) : v;
                    }
                }
                for (int i = 0; i < pos.Length; i++) disp[i] = pos[i] - rest[i];
            }
        }

        /// <summary>Verschiebung an einer Stelle (Autokoordinaten im Ruhezustand).</summary>
        public float3 Sample(float3 p)
        {
            Cell(p, min, size, out int i, out float3 f);
            return Tri(disp, i, f);
        }

        static void Cell(float3 p, float3 min, float3 size, out int i, out float3 f)
        {
            float3 g = math.clamp((p - min) / size, 0f, 1f) * new float3(NX - 1, NY - 1, NZ - 1);
            int3 c = math.min((int3)g, new int3(NX - 2, NY - 2, NZ - 2));
            f = g - c; i = Index(c.x, c.y, c.z);
        }

        static float3 Tri(NativeArray<float3> d, int i, float3 f)
        {
            const int Y = NX, Z = NX * NY;
            return math.lerp(math.lerp(math.lerp(d[i], d[i + 1], f.x), math.lerp(d[i + Y], d[i + Y + 1], f.x), f.y),
                             math.lerp(math.lerp(d[i + Z], d[i + Z + 1], f.x), math.lerp(d[i + Z + Y], d[i + Z + Y + 1], f.x), f.y), f.z);
        }

        /// <summary>Karosserieblech dem Gitter nachfuehren: Lage, Normalen und Knitterwert je Eckpunkt.</summary>
        [BurstCompile]
        public struct Skin : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> disp;
            [ReadOnly] public NativeArray<Vector3> srcPos, srcNormal;
            [WriteOnly] public NativeArray<Vector3> outPos, outNormal;
            [WriteOnly] public NativeArray<Vector4> outRest;
            public float3 min, size;

            public void Execute(int v)
            {
                const int Y = NX, Z = NX * NY;
                float3 p = srcPos[v], n = srcNormal[v];
                Cell(p, min, size, out int i, out float3 f);
                float3 d = Tri(disp, i, f);
                float3 cell = size / new float3(NX - 1, NY - 1, NZ - 1);
                // Gradient der Verschiebung
                float3 e = 1 - f;
                float3 gx = ((disp[i + 1] - disp[i]) * e.y * e.z + (disp[i + Y + 1] - disp[i + Y]) * f.y * e.z
                    + (disp[i + Z + 1] - disp[i + Z]) * e.y * f.z + (disp[i + Z + Y + 1] - disp[i + Z + Y]) * f.y * f.z) / cell.x;
                float3 gy = ((disp[i + Y] - disp[i]) * e.x * e.z + (disp[i + Y + 1] - disp[i + 1]) * f.x * e.z
                    + (disp[i + Z + Y] - disp[i + Z]) * e.x * f.z + (disp[i + Z + Y + 1] - disp[i + Z + 1]) * f.x * f.z) / cell.y;
                float3 gz = ((disp[i + Z] - disp[i]) * e.x * e.y + (disp[i + Z + 1] - disp[i + 1]) * f.x * e.y
                    + (disp[i + Z + Y] - disp[i + Y]) * e.x * f.y + (disp[i + Z + Y + 1] - disp[i + Y + 1]) * f.x * f.y) / cell.z;
                float strain = math.sqrt(math.lengthsq(gx) + math.lengthsq(gy) + math.lengthsq(gz));
                float crumple = math.saturate((strain - 0.03f) * 1.7f);
                if (crumple > 0)
                {
                    // Beulen; nur von der Lage abhaengig, damit an harten Kanten keine Risse entstehen
                    float3 q = p * 4.2f;
                    d += new float3(noise.snoise(q), noise.snoise(q + 31.4f), noise.snoise(q + 71.7f)) * (crumple * 0.036f);
                    n -= new float3(math.dot(gx, n), math.dot(gy, n), math.dot(gz, n)) * 0.8f;
                    n = math.normalizesafe(n, srcNormal[v]);
                }
                outPos[v] = p + d;
                outNormal[v] = n;
                outRest[v] = new float4((p - min) / size, crumple);
            }
        }
    }
}
