using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GT.EditorTools
{
    /// <summary>
    /// Misst am Lack jedes Autos, wo er zuerst abplatzt und wo Dreck liegen bleibt, und legt das in Mesh.uv2.x ab (liest GT/Lack):
    /// +1 scharfe Aussenkante, +0,55 Blechrand an einer Fuge, 0 Flaeche, -1 enge Innenecke. Andere Materialien behalten ihr uv2.
    /// </summary>
    public static class MaskenBau
    {
        public static void Baue(GameObject root, GT.CarModel model, string id)
        {
            if (string.IsNullOrEmpty(model.paintMaterial)) return; int punkte = 0, kante = 0, ecke = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var me = mf.sharedMesh; var ms = mf.GetComponent<Renderer>().sharedMaterials; if (!me) continue;
                var tr = new List<int>(); for (int s = 0; s < me.subMeshCount; s++) { var m = ms[Mathf.Min(s, ms.Length - 1)]; if (m && m.name.StartsWith(model.paintMaterial)) tr.AddRange(me.GetTriangles(s)); }
                if (tr.Count == 0) continue;
                var w = Masken(me.vertices, me.normals, tr); var uv = new List<Vector2>(); me.GetUVs(1, uv); if (uv.Count != me.vertexCount) { uv.Clear(); for (int i = 0; i < me.vertexCount; i++) uv.Add(Vector2.zero); }
                foreach (var kv in w) { uv[kv.Key] = new Vector2(kv.Value, 0); punkte++; if (kv.Value > 0.3f) kante++; if (kv.Value < -0.3f) ecke++; }
                me.SetUVs(1, uv); EditorUtility.SetDirty(me);
            }
            Debug.Log($"[Auto] {id}: Masken fuer {punkte} Lackpunkte, {100f * kante / Mathf.Max(1, punkte):0} % Kanten, {100f * ecke / Mathf.Max(1, punkte):0} % Ecken");
        }

        static Dictionary<int, float> Masken(Vector3[] v, Vector3[] n, List<int> tr)
        {
            // Punkte gleicher Lage zusammenfassen: harte Kanten haben dort mehrere Normalen
            var ort = new Dictionary<Vector3Int, int>(); var zu = new Dictionary<int, int>(); var p = new List<Vector3>(); var no = new List<Vector3>();
            foreach (int i in tr)
            {
                if (zu.ContainsKey(i)) continue; var q = v[i] * 5000f; var k = new Vector3Int(Mathf.RoundToInt(q.x), Mathf.RoundToInt(q.y), Mathf.RoundToInt(q.z));
                if (!ort.TryGetValue(k, out int j)) { ort[k] = j = p.Count; p.Add(v[i]); no.Add(Vector3.zero); }
                zu[i] = j;
            }
            int N = p.Count; var fn = new Vector3[tr.Count / 3]; var seiten = new Dictionary<long, (int a, int b, int zahl)>();
            for (int t = 0; t < fn.Length; t++)
            {
                int a = zu[tr[t * 3]], b = zu[tr[t * 3 + 1]], c = zu[tr[t * 3 + 2]]; fn[t] = Vector3.Cross(p[b] - p[a], p[c] - p[a]); no[a] += fn[t]; no[b] += fn[t]; no[c] += fn[t];
                void S(int x, int y) { if (x == y) return; long k = ((long)Mathf.Min(x, y) << 32) | (uint)Mathf.Max(x, y); seiten[k] = seiten.TryGetValue(k, out var e) ? (e.a, t, e.zahl + 1) : (t, -1, 1); }
                S(a, b); S(b, c); S(c, a);
            }
            var krumm = new float[N]; var gew = new float[N]; var spitz = new float[N]; var rand = new bool[N];
            for (int i = 0; i < N; i++) no[i] = no[i].normalized;
            foreach (var kv in seiten)
            {
                int x = (int)(kv.Key >> 32), y = (int)(kv.Key & 0xffffffff); var d = p[y] - p[x]; float l = d.magnitude; if (l < 1e-6f) continue;
                if (kv.Value.zahl == 1) { rand[x] = rand[y] = true; continue; }
                float k = Vector3.Dot(no[y] - no[x], d) / (l * l); krumm[x] += k * l; krumm[y] += k * l; gew[x] += l; gew[y] += l;      // 1/m, positiv = nach aussen gewoelbt
                // Knick ueber diese Seite: Winkel zwischen den beiden Dreiecken
                if (kv.Value.zahl == 2)
                {
                    Vector3 na = fn[kv.Value.a].normalized, nb = fn[kv.Value.b].normalized; float w = Vector3.Angle(na, nb); if (w < 25 || w > 170) continue;
                    Vector3 Mitte(int t) => (p[zu[tr[t * 3]]] + p[zu[tr[t * 3 + 1]]] + p[zu[tr[t * 3 + 2]]]) / 3; float vz = Vector3.Dot(na, Mitte(kv.Value.b) - Mitte(kv.Value.a)) < 0 ? 1 : -1, s = vz * Mathf.InverseLerp(25, 70, w);
                    if (Mathf.Abs(s) > Mathf.Abs(spitz[x])) spitz[x] = s; if (Mathf.Abs(s) > Mathf.Abs(spitz[y])) spitz[y] = s;
                }
            }
            var aus = new Dictionary<int, float>();
            foreach (var kv in zu)
            {
                int j = kv.Value; float k = gew[j] > 0 ? krumm[j] / gew[j] : 0, w = k > 0 ? Mathf.InverseLerp(12, 60, k) : -Mathf.InverseLerp(8, 45, -k);
                if (Mathf.Abs(spitz[j]) > Mathf.Abs(w)) w = spitz[j]; if (rand[j] && w > -0.3f) w = Mathf.Max(w, 0.55f); aus[kv.Key] = Mathf.Clamp(w, -1, 1);
            }
            return aus;
        }
    }

    /// <summary>Materialbilder (Tools/material) sind Messwerte, keine Farben: linear, kachelnd, auf dem Handy 512 Punkte.</summary>
    class MaterialBilder : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/GT/Resources/Material/")) return; var t = (TextureImporter)assetImporter; t.sRGBTexture = false; t.wrapMode = TextureWrapMode.Repeat; t.mipmapEnabled = true; t.anisoLevel = 4; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_4x4 });
        }
    }
}
