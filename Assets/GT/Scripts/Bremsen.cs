using UnityEngine;

namespace GT
{
    /// <summary>Gelochte Bremsscheiben und Saettel hinter den Felgen. Die Scheiben heizen sich mit der Bremsarbeit auf und gluehen; nur in der Naehe der Kamera sichtbar.</summary>
    public class Bremsen : MonoBehaviour
    {
        RaceCar car; readonly Renderer[] scheibe = new Renderer[4], sattel = new Renderer[4]; public readonly float[] hitze = new float[4]; float naechste; bool an = true;
        static Mesh mScheibe, mSattel; static MaterialPropertyBlock mpb; static readonly int Hitze = Shader.PropertyToID("_Hitze");

        public static Bremsen An(RaceCar car, CarModel model)
        {
            var mat = Resources.Load<Material>("ShaderRefs/Bremse"); if (!mat || !model || model.wheels == null) return null;
            if (!mScheibe) Netze(); var b = car.gameObject.AddComponent<Bremsen>(); b.car = car; var spec = CarSpecs.Get(model.name.Replace("(Clone)", "").Replace("_KI", ""));
            var ms = new Material(mat); ms.SetFloat("_Radius", 1); ms.SetFloat("_Teil", 0); var mk = new Material(mat); mk.SetFloat("_Teil", 1); mk.SetColor("_Color", spec != null ? Color.Lerp(CarSpecs.Class(spec.cls).color, Color.black, 0.15f) : Color.red);
            for (int i = 0; i < 4; i++)
            {
                var w = model.wheels[i]; if (!w) continue; float R = car.wheelRadius * 0.57f;
                b.scheibe[i] = Teil(w, "Bremsscheibe", mScheibe, ms, new Vector3(R, R, R)); b.sattel[i] = Teil(w, "Bremssattel", mSattel, mk, new Vector3(R, R, R));
            }
            return b;
        }
        static Renderer Teil(Transform w, string n, Mesh m, Material mat, Vector3 mass)
        {
            var g = new GameObject(n) { layer = 2 }; var t = g.transform; t.SetParent(w, false); var l = w.lossyScale; t.localScale = new Vector3(mass.x / l.x, mass.y / l.y, mass.z / l.z);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return r;
        }
        static void Netze()
        {
            // Scheibe: Radius 1, Achse x
            const int n = 40; var v = new System.Collections.Generic.List<Vector3>(); var no = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            void Ring(float x0, float r0, float x1, float r1, Vector2 nn)
            {
                int k = v.Count; for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; Vector3 d = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)); v.Add(d * r0 + Vector3.right * x0); v.Add(d * r1 + Vector3.right * x1); var q = d * nn.y + Vector3.right * nn.x; no.Add(q); no.Add(q); }
                for (int i = 0; i < n; i++) { int a = k + i * 2; var g = Vector3.Cross(v[a + 1] - v[a], v[a + 2] - v[a]); if (Vector3.Dot(g, no[a]) > 0) t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); else t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            foreach (float s in new[] { -1f, 1f }) { Ring(s * 0.06f, 0.57f, s * 0.06f, 1, new Vector2(s, 0)); Ring(s * 0.10f, 0.02f, s * 0.10f, 0.50f, new Vector2(s, 0)); Ring(s * 0.10f, 0.50f, s * 0.06f, 0.57f, new Vector2(s * 0.8f, 0.6f)); }
            Ring(-0.06f, 1, 0.06f, 1, new Vector2(0, 1)); mScheibe = Fertig("Scheibe", v, no, t);
            // Sattel: gerundeter Bogen ueber dem Rand, hinten oben
            v.Clear(); no.Clear(); t.Clear(); const int m = 10; float[,] prof = { { -0.20f, 0.66f }, { -0.20f, 1.02f }, { -0.13f, 1.10f }, { 0.13f, 1.10f }, { 0.20f, 1.02f }, { 0.20f, 0.66f }, { 0.08f, 0.66f }, { 0.08f, 1.03f }, { -0.08f, 1.03f }, { -0.08f, 0.66f } };
            for (int i = 0; i <= m; i++) { float a = Mathf.Lerp(150, 215, i / (float)m) * Mathf.Deg2Rad, e = i == 0 || i == m ? 0.96f : 1; for (int j = 0; j < 10; j++) v.Add(new Vector3(prof[j, 0] * e, Mathf.Sin(a) * prof[j, 1] * e, Mathf.Cos(a) * prof[j, 1] * e)); }
            for (int i = 0; i < m; i++) for (int j = 0; j < 10; j++) { int a = i * 10 + j, b = i * 10 + (j + 1) % 10; t.AddRange(new[] { a, a + 10, b, b, a + 10, b + 10 }); }
            var me = new Mesh { name = "Sattel" }; var ve = new Vector3[t.Count]; var te = new int[t.Count]; for (int i = 0; i < t.Count; i++) { ve[i] = v[t[i]]; te[i] = i; } me.vertices = ve; me.triangles = te; me.RecalculateNormals();
            var c = me.normals; float aussen = 0; for (int i = 0; i < ve.Length; i++) if (new Vector2(ve[i].y, ve[i].z).magnitude > 1.05f) aussen += Vector3.Dot(c[i], new Vector3(0, ve[i].y, ve[i].z)); if (aussen < 0) { System.Array.Reverse(te); me.triangles = te; me.RecalculateNormals(); }
            me.RecalculateBounds(); mSattel = me;
        }
        static Mesh Fertig(string n, System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> no, System.Collections.Generic.List<int> t) { var m = new Mesh { name = n }; m.SetVertices(v); m.SetNormals(no); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (!car || dt <= 0) return; var c = CarCamera.Haupt;
            if (Time.time > naechste) { naechste = Time.time + 0.25f; bool nah = c && (c.transform.position - transform.position).sqrMagnitude < 35 * 35; if (nah != an) { an = nah; for (int i = 0; i < 4; i++) { if (scheibe[i]) scheibe[i].forceRenderingOff = !an; if (sattel[i]) sattel[i].forceRenderingOff = !an; } } }
            if (mpb == null) mpb = new MaterialPropertyBlock(); float v = Mathf.Abs(car.speedKmh) / 3.6f;
            for (int i = 0; i < 4; i++)
            {
                var w = car.wheels[i]; float zu = w.brake / Mathf.Max(1, car.brakeTorqueMax) * v * (i < 2 ? 0.0095f : 0.013f); hitze[i] = Mathf.Clamp01(hitze[i] + dt * (zu - hitze[i] * (0.10f + v * 0.004f)));
                if (!an || !scheibe[i]) continue; mpb.SetFloat(Hitze, hitze[i]); scheibe[i].SetPropertyBlock(mpb);
                if (sattel[i]) { sattel[i].enabled = !w.ab; var p = sattel[i].transform.parent; var achse = p.right; sattel[i].transform.rotation = Quaternion.LookRotation(Vector3.Cross(achse, transform.up), Vector3.Cross(Vector3.Cross(achse, transform.up), achse)); }
            }
        }
    }
}
