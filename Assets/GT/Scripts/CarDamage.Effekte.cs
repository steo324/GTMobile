using UnityEngine;

namespace GT
{
    /// <summary>Nach dem Unfall: Oel und Kuehlwasser laufen aus, brennende Wracks werfen flackerndes Licht.</summary>
    public partial class CarDamage
    {
        MeshRenderer pfuetze; float pfuetzeGross; Light feuerschein; Vector3 tropf; bool tropft; static Material mOel; static Mesh mPfuetze;

        static Mesh PfuetzenNetz()
        {
            if (mPfuetze) return mPfuetze; const int N = 36; var v = new Vector3[N + 1]; var t = new int[N * 3]; var n = new Vector3[N + 1]; n[N] = Vector3.up;
            for (int i = 0; i < N; i++) { float w = i * Mathf.PI * 2 / N, r = 0.72f + 0.16f * Mathf.Sin(w * 2 + 1) + 0.12f * Mathf.Sin(w * 5) + 0.06f * Mathf.Sin(w * 9 + 2); v[i] = new Vector3(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r); n[i] = Vector3.up; t[i * 3] = N; t[i * 3 + 1] = (i + 1) % N; t[i * 3 + 2] = i; }
            return mPfuetze = new Mesh { name = "Pfuetze", vertices = v, normals = n, triangles = t };
        }

        /// <summary>Beim Rollen eine Tropfspur, im Stand eine wachsende Lache.</summary>
        void Auslaufen()
        {
            if (Level < 2 || car.strom || Time.timeScale == 0 || motor > 0.55f && !gebrochen || car.fern) { tropft = false; return; }
            var b = transform.TransformPoint(new Vector3(0, body.min.y + 0.2f, gebrochen && !model.motorVorn ? schnitt + 0.2f : model.motorVorn ? model.wheelCenters[0].z : model.wheelCenters[2].z + 0.3f)); float v = car.rb.linearVelocity.magnitude;
            if (!Physics.Raycast(b + Vector3.up * 0.3f, Vector3.down, out var h, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { tropft = false; return; }
            if (v > 1.2f)
            {
                if (!tropft) { tropft = true; tropf = h.point; return; } var d = h.point - tropf; if (d.sqrMagnitude < 0.36f) return; if (d.sqrMagnitude < 25f && h.normal.y > 0.8f) { var q = Vector3.Cross(h.normal, d.normalized) * Random.Range(0.03f, 0.10f); var o = h.normal * 0.012f; if (Teilchen.Geht) Teilchen.Spur(tropf - q + o, tropf + q + o, h.point - q + o, h.point + q + o, 0.75f, 0.75f, 0, false); }
                tropf = h.point; return;
            }
            tropft = false; if (v > 0.4f) return;
            if (!pfuetze || (pfuetze.transform.position - h.point).sqrMagnitude > 4)
            {
                if (pfuetze) Destroy(pfuetze.gameObject); var g = new GameObject("Pfuetze") { layer = 1 }; g.AddComponent<MeshFilter>().sharedMesh = PfuetzenNetz(); pfuetze = g.AddComponent<MeshRenderer>(); pfuetze.sharedMaterial = Stoff(ref mOel, new Color(0.012f, 0.011f, 0.010f), 0.1f, 0.94f); pfuetze.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.transform.SetPositionAndRotation(h.point + h.normal * 0.012f, Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(0, Random.Range(0, 360f), 0)); pfuetzeGross = 0.05f;
            }
            pfuetzeGross = Mathf.MoveTowards(pfuetzeGross, 1.25f, Time.deltaTime * 0.16f * (1.4f - pfuetzeGross)); pfuetze.transform.localScale = new Vector3(pfuetzeGross, 1, pfuetzeGross);
        }

        void Schein(bool an, Vector3 p)
        {
            an &= player || Grafik.Stufe >= 2 && !car.fern; if (!an) { if (feuerschein) feuerschein.enabled = false; return; }
            if (!feuerschein) { feuerschein = new GameObject("Feuerschein").AddComponent<Light>(); feuerschein.type = LightType.Point; feuerschein.range = 6.5f; feuerschein.color = new Color(1f, 0.5f, 0.18f); feuerschein.shadows = LightShadows.None; }
            feuerschein.enabled = true; feuerschein.transform.position = p; feuerschein.intensity = 0.9f + 0.8f * Mathf.PerlinNoise(Time.time * 9f, 3) + 0.5f * Mathf.PerlinNoise(Time.time * 23f, 8);
        }
        void EffekteHeilen() { if (pfuetze) Destroy(pfuetze.gameObject); pfuetze = null; pfuetzeGross = 0; tropft = false; if (feuerschein) feuerschein.enabled = false; }
    }
}
