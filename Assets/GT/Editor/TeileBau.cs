using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT.EditorTools
{
    /// <summary>
    /// Macht aus der geschlossenen Karosserie weitere Teile zum Abreissen (CarModel.zonen): Tueren, Kotfluegel, Hauben und Scheiben werden an geraden
    /// Linien ins Blech geschnitten, bleiben aber im selben Netz - ein heiles Auto kostet dadurch keinen Zeichenaufruf mehr. Darunter liegt der
    /// "Rohbau" (Motor, Kuehler, Radhaeuser, Tuerrahmen, CarModel.rohbau), der erst sichtbar wird, wenn etwas fehlt.
    /// </summary>
    public static class TeileBau
    {
        // Autos mit eigenem Motor im Modell
        static readonly HashSet<string> Eigen = new HashSet<string> { "Knirps", "Drift", "Muscle", "MuscleS", "MuscleGT4", "Rallye", "KompaktCup", "Limousine", "Sport", "Zenit", "Goldrausch", "Volt" };
        static readonly HashSet<string> Vorn = new HashSet<string> { "Kompakt", "Mieze", "Phoenix", "Tuner", "Coupe", "Limousine", "Titan", "Kaiju", "TunerGT4", "Knirps", "Drift", "Muscle", "MuscleS", "MuscleGT4", "Rallye", "KompaktCup", "Isar",
            "Bison", "Kondor", "Kojote", "Stachel", "Sperber", "Tornado", "Taifun", "Kurzoval", "Keiler", "Alpino", "Nordlicht", "Fiora", "Taiga" };
        const float R = 0.05f;      // Raster der Aussenhaut

        class Netz
        {
            public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector4> t = new List<Vector4>(); public List<Vector2> a = new List<Vector2>(), b = new List<Vector2>(); public List<Color> c = new List<Color>();
            public List<int>[] tri;
            public Netz(Mesh m)
            {
                m.GetVertices(v); m.GetNormals(n); m.GetTangents(t); m.GetUVs(0, a); m.GetUVs(1, b); m.GetColors(c); tri = new List<int>[m.subMeshCount];
                for (int s = 0; s < tri.Length; s++) tri[s] = new List<int>(m.GetTriangles(s));
            }
            int Mitte(int i, int j, float f, Dictionary<(int, int), int> schon)
            {
                var k = i < j ? (i, j) : (j, i); if (schon.TryGetValue(k, out int e)) return e;
                schon[k] = e = v.Count; v.Add(Vector3.Lerp(v[i], v[j], f));
                if (n.Count > i && n.Count == e) n.Add(Vector3.Lerp(n[i], n[j], f).normalized);
                if (t.Count == e) { var q = Vector4.Lerp(t[i], t[j], f); q.w = t[i].w; t.Add(q); }
                if (a.Count == e) a.Add(Vector2.Lerp(a[i], a[j], f)); if (b.Count == e) b.Add(Vector2.Lerp(b[i], b[j], f)); if (c.Count == e) c.Add(Color.Lerp(c[i], c[j], f));
                return e;
            }
            /// <summary>Alle Dreiecke in der Naehe des Kastens entlang der Ebene (Achse x/y/z = wert) teilen.</summary>
            public void Schneide(int achse, float wert, Bounds nah)
            {
                var schon = new Dictionary<(int, int), int>();
                foreach (var l in tri)
                {
                    int ende = l.Count;
                    for (int k = 0; k < ende; k += 3)
                    {
                        int i0 = l[k], i1 = l[k + 1], i2 = l[k + 2]; float d0 = v[i0][achse] - wert, d1 = v[i1][achse] - wert, d2 = v[i2][achse] - wert;
                        const float E = 0.0008f; bool p = d0 > E || d1 > E || d2 > E, m = d0 < -E || d1 < -E || d2 < -E; if (!p || !m) continue;
                        var bb = new Bounds(v[i0], Vector3.zero); bb.Encapsulate(v[i1]); bb.Encapsulate(v[i2]); if (!bb.Intersects(nah)) continue;
                        // so drehen, dass die erste Ecke allein auf ihrer Seite liegt (oder die Ebene genau durch eine Ecke geht)
                        for (int r = 0; r < 3; r++)
                        {
                            bool allein = Mathf.Abs(d0) > E && (d1 * d0 <= 0 || Mathf.Abs(d1) <= E) && (d2 * d0 <= 0 || Mathf.Abs(d2) <= E); if (allein && (Mathf.Abs(d1) > E || Mathf.Abs(d2) > E)) break;
                            (i0, i1, i2, d0, d1, d2) = (i1, i2, i0, d1, d2, d0);
                        }
                        int A = Mathf.Abs(d1) <= E ? i1 : Mitte(i0, i1, d0 / (d0 - d1), schon), B = Mathf.Abs(d2) <= E ? i2 : Mitte(i0, i2, d0 / (d0 - d2), schon);
                        l[k] = i0; l[k + 1] = A; l[k + 2] = B;
                        if (A != i1) { l.Add(A); l.Add(i1); l.Add(i2); if (B != i2) { l.Add(A); l.Add(i2); l.Add(B); } } else if (B != i2) { l.Add(i1); l.Add(i2); l.Add(B); }
                    }
                }
            }
            public void In(Mesh m)
            {
                m.Clear(); m.indexFormat = IndexFormat.UInt32; m.SetVertices(v); if (n.Count == v.Count) m.SetNormals(n); if (t.Count == v.Count) m.SetTangents(t);
                if (a.Count == v.Count) m.SetUVs(0, a); if (b.Count == v.Count) m.SetUVs(1, b); if (c.Count == v.Count) m.SetColors(c);
                m.subMeshCount = tri.Length; for (int s = 0; s < tri.Length; s++) m.SetTriangles(tri[s], s, false); m.RecalculateBounds(); m.UploadMeshData(false);
            }
        }

        static bool Glas(Material m) { string n = m ? m.name : ""; return n.StartsWith("UCB_Lights_and_Glass_T") || n.StartsWith("Glas") || n.StartsWith("EXT_Windows"); }

        public static void Baue(GameObject root, GT.CarModel m, string dir, string id)
        {
            string art = id.Replace("_KI", ""); var spec = GT.CarSpecs.Get(art);
            var mf = root.transform.Find("Karosserie").GetComponent<MeshFilter>(); var mats = mf.GetComponent<Renderer>().sharedMaterials; var netz = new Netz(mf.sharedMesh);
            var b = m.body; float zf = m.wheelCenters[0].z, zr = m.wheelCenters[2].z, r = m.wheelRadius, spur = Mathf.Abs(m.wheelCenters[1].x), hw = b.extents.x;
            bool formel = spec.Offen, katze = art == "Maunz", vorn = Vorn.Contains(art), eigen = Eigen.Contains(art);
            GT.CarModel.Piece Teil(string n) => System.Array.Find(m.pieces, p => p.name == n);
            var haube = Teil("Haube"); var klappe = Teil("Klappe"); bool haubeVorn = haube != null && haube.b.center.z > 0;

            // Breite der Karosserie ohne Spiegel, Lage der Frontscheibe
            float glasV = -9; float breit = 0;
            for (int s = 0; s < netz.tri.Length; s++) { bool g = Glas(mats[s]); foreach (int i in netz.tri[s]) { var p = netz.v[i]; if (g && Mathf.Abs(p.x - b.center.x) < 0.2f && p.y > b.min.y + b.size.y * 0.5f && p.z > m.eye.z) glasV = Mathf.Max(glasV, p.z); if (p.y < b.min.y + b.size.y * 0.55f) breit = Mathf.Max(breit, Mathf.Abs(p.x)); } }
            if (glasV < -5) glasV = zf - r * 1.3f; breit = Mathf.Min(breit, spur + 0.16f);
            float schott = Mathf.Min(m.eye.z - 0.62f, zr + 0.95f), heck = b.min.z + 0.24f, bug = b.max.z - 0.3f;       // Trennwand hinter den Sitzen, Heck- und Bugkante

            var zonen = new List<(string name, Bounds b, int achse)>();      // achse: 1 von oben, 0 von der Seite, 2 beides
            Bounds K(float x0, float x1, float y0, float y1, float z0, float z1) { var q = new Bounds(); q.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); return q; }
            float unten = b.min.y + 0.17f, oben = b.max.y + 0.1f;
            if (!katze)
            {
                if (haubeVorn) { if (!eigen || !vorn) zonen.Add(("+Haube", K(haube.b.min.x + 0.02f, haube.b.max.x - 0.02f, haube.b.min.y - 0.16f, oben, haube.b.min.z + 0.03f, haube.b.max.z - 0.05f), 1)); }
                else if (!formel) { float h = Mathf.Min(breit * 0.7f, 0.68f); zonen.Add((haube == null ? "Haube" : "HaubeV", K(-h, h, b.min.y + 0.25f, oben, glasV + 0.05f, bug), 1)); }
                if (!vorn && !eigen)
                {
                    var deckel = klappe ?? (haube != null && !haubeVorn ? haube : null);
                    if (deckel != null) zonen.Add(("+" + deckel.name, K(deckel.b.min.x + 0.02f, deckel.b.max.x - 0.02f, deckel.b.min.y - 0.16f, oben, deckel.b.min.z + 0.03f, deckel.b.max.z - 0.03f), 1));
                    else { float h = formel ? 0.4f : Mathf.Min(breit * 0.62f, 0.6f); zonen.Add(("Motorhaube", K(-h, h, b.min.y + 0.3f, oben, heck, schott), 1)); }
                }
                if (!formel)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        string lr = s < 0 ? "L" : "R"; float x0 = s < 0 ? -hw - 0.1f : breit * 0.62f, x1 = s < 0 ? -breit * 0.62f : hw + 0.1f;
                        zonen.Add(("Kotfl" + lr, K(x0, x1, m.wheelCenters[0].y + 0.02f, oben, zf - r * 1.32f, zf + r * 1.25f), 2));
                        if (Teil("Tuer" + lr) == null) { float z1 = zf - r * 1.32f, z0 = Mathf.Max(zr + r * 1.35f, z1 - 1.25f); zonen.Add(("Tuer" + lr, K(x0, x1, unten, Mathf.Min(m.eye.y - 0.12f, b.min.y + b.size.y * 0.66f), z0, z1), 0)); }
                    }
            }
            foreach (var z in zonen)
                for (int a = 0; a < 3; a++)
                    foreach (float w in new[] { z.b.min[a], z.b.max[a] }) if (w > b.min[a] + 0.01f && w < b.max[a] - 0.01f) netz.Schneide(a, w, z.b);

            // Aussenhaut: hoechste Stelle je Rasterfeld von oben, aeusserste je Rasterfeld von beiden Seiten
            var top = new Dictionary<(int, int), float>(); var seite = new Dictionary<(int, int, int), float>(); int Q(float f) => Mathf.FloorToInt(f / R);
            void Haut(Vector3 p) { var k = (Q(p.x), Q(p.z)); if (!top.TryGetValue(k, out float y) || p.y > y) top[k] = p.y; var l = (p.x < 0 ? 0 : 1, Q(p.y), Q(p.z)); float ax = Mathf.Abs(p.x); if (!seite.TryGetValue(l, out float x) || ax > x) seite[l] = ax; }
            void Raster(Vector3 p, Vector3 q, Vector3 o)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((p - q).magnitude, Mathf.Max((q - o).magnitude, (o - p).magnitude)) / (R * 0.7f)), 1, 60);
                for (int i = 0; i <= n; i++) for (int j = 0; j <= n - i; j++) Haut(p + (q - p) * (i / (float)n) + (o - p) * (j / (float)n));
            }
            foreach (var l in netz.tri) for (int k = 0; k < l.Count; k += 3) Raster(netz.v[l[k]], netz.v[l[k + 1]], netz.v[l[k + 2]]);

            var res = new List<GT.CarModel.Zone>(); var vergeben = new HashSet<int>(); string info = "";
            void Dazu(string name, System.Func<int, Vector3, Vector3, bool> will)
            {
                var liste = new List<int>(); Bounds zb = default;
                for (int s = 0; s < netz.tri.Length; s++) for (int k = 0; k < netz.tri[s].Count; k += 3)
                {
                    int id0 = k + (s << GT.CarModel.Bit); if (vergeben.Contains(id0)) continue;
                    Vector3 p = netz.v[netz.tri[s][k]], q = netz.v[netz.tri[s][k + 1]], o = netz.v[netz.tri[s][k + 2]], c = (p + q + o) / 3;
                    if (!will(s, c, Vector3.Cross(q - p, o - p).normalized)) continue;
                    if (liste.Count == 0) zb = new Bounds(c, Vector3.zero); zb.Encapsulate(p); zb.Encapsulate(q); zb.Encapsulate(o); liste.Add(id0); vergeben.Add(id0);
                }
                if (liste.Count < 4) return;
                res.Add(new GT.CarModel.Zone { name = name, b = zb, tris = liste.ToArray() }); info += $" {name}({liste.Count})";
            }
            // Scheiben zuerst: sie zersplittern, statt mit dem Blech abzufallen
            float dachV = m.eye.z, gy = Mathf.Min(m.eye.y - 0.33f, b.min.y + b.size.y * 0.62f);
            if (!katze) foreach (string g in new[] { "GlasL", "GlasR", "GlasV", "GlasH" })
                Dazu(g, (s, c, n) =>
                {
                    if (!Glas(mats[s]) || c.y < gy) return false; bool flanke = Mathf.Abs(n.x) > 0.6f && Mathf.Abs(c.x) > breit * 0.3f;
                    if (g == "GlasL") return flanke && c.x < 0; if (g == "GlasR") return flanke; return g == "GlasV" ? c.z > dachV : c.z <= dachV;
                });
            foreach (var z in zonen)
                Dazu(z.name, (s, c, n) =>
                {
                    if (!z.b.Contains(c)) return false;
                    // schraege Flaechen aendern ihre Hoehe schon innerhalb eines Rasterfelds: dort mehr Spielraum
                    float Schraeg(float f) { f = Mathf.Max(Mathf.Abs(f), 0.2f); return R * 1.6f * Mathf.Sqrt(Mathf.Max(0, 1 - f * f)) / f; }
                    bool oberseite = Mathf.Abs(n.y) > 0.2f && top.TryGetValue((Q(c.x), Q(c.z)), out float y) && c.y > y - (z.name[0] == '+' ? 0.12f : 0.05f) - Schraeg(n.y);
                    bool flanke = Mathf.Abs(n.x) > 0.2f && seite.TryGetValue((c.x < 0 ? 0 : 1, Q(c.y), Q(c.z)), out float x) && Mathf.Abs(c.x) > x - 0.07f - Schraeg(n.x);
                    return z.achse == 1 ? oberseite : z.achse == 0 ? flanke : oberseite || flanke;
                });
            netz.In(mf.sharedMesh); EditorUtility.SetDirty(mf.sharedMesh); m.zonen = res.ToArray();

            // ---- Rohbau: Hoehe unter dem Blech (auch unter eigenen Hauben) ----
            foreach (var p in m.pieces) if (p.name.StartsWith("Haube") || p.name.StartsWith("Klappe"))
            {
                var me = p.t.GetComponent<MeshFilter>().sharedMesh; var v = me.vertices; var tr = me.triangles;
                for (int k = 0; k < tr.Length; k += 3) Raster(v[tr[k]], v[tr[k + 1]], v[tr[k + 2]]);
            }
            float Decke(float x, float z) { float y = 9; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (top.TryGetValue((Q(x) + i, Q(z) + j), out float h)) y = Mathf.Min(y, h); return y > 5 ? b.min.y + 0.35f : y - 0.045f; }
            if (katze) { m.rohbau = null; Debug.Log($"[Auto] {id}: Teile:{info}"); return; }
            var bau = new Rohling(); float boden = b.min.y + 0.11f, haubenEnde = haubeVorn ? haube.b.min.z : glasV + 0.05f, haubenBug = haubeVorn ? haube.b.max.z : bug;
            float Seite(int s, float y, float z) { float w = 9; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (seite.TryGetValue((s < 0 ? 0 : 1, Q(y) + i, Q(z) + j), out float h)) w = Mathf.Min(w, h); return w > 5 ? breit * 0.6f : w - 0.03f; }
            bau.decke = Decke; bau.seite = Seite; float bugInnen = Mathf.Min(haubenBug, b.max.z - 0.38f), nabe = m.wheelCenters[0].y;      // vor den Raedern nicht unter die Stossstange
            float innen = Mathf.Max(spur - 0.36f, 0.3f);
            if (!formel)
            {
                // Radhaeuser, Spritzwand, Boden, Kuehler vorn
                if (!(eigen && vorn)) { bau.Wanne(innen, boden, haubenEnde + 0.03f, Mathf.Min(bugInnen, zf + r), true); bau.Kuehler(0, nabe - 0.06f, Mathf.Max(bugInnen - 0.05f, zf + 0.2f), innen * 1.5f, 0.38f); }
                bau.Federbein(-innen + 0.02f, zf, boden); bau.Federbein(innen - 0.02f, zf, boden);
            }
            if (!eigen)
            {
                if (vorn) { float zm = Mathf.Clamp((haubenEnde + haubenBug) * 0.5f - 0.02f, haubenEnde + 0.42f, haubenBug - 0.42f); bau.Motor(spec.cyl, zm, boden, innen, spec.drive <= 0.5f && spec.cyl == 4, id); bau.Batterie(innen - 0.2f, boden, haubenEnde + 0.2f); }
                else
                {
                    float z1 = klappe != null ? Mathf.Max(klappe.b.max.z, zr + 0.35f) : haube != null && !haubeVorn ? haube.b.max.z : schott, z0 = klappe != null ? klappe.b.min.z : haube != null && !haubeVorn ? haube.b.min.z : heck;
                    float bi = formel ? 0.3f : innen; if (!formel) bau.Wanne(bi, boden, z1, z0, true); else bau.Kasten(new Vector3(0, boden + 0.02f, (z0 + z1) / 2), new Vector3(0.6f, 0.04f, z1 - z0), Rohling.Dunkel);
                    float zm = art.StartsWith("Porsche992") ? zr - 0.3f : Mathf.Clamp(zr + 0.28f, z0 + 0.45f, z1 - 0.4f); bau.Motor(spec.cyl, zm, boden, bi, false, id);
                    bau.Getriebe(zm, zr, boden, art.StartsWith("Porsche992"));
                }
            }
            if (!vorn && !formel) { bau.Batterie(innen - 0.22f, boden, haubenEnde + 0.25f); bau.Behaelter(-innen + 0.18f, boden, haubenEnde + 0.3f); bau.Tank(0, boden, Mathf.Lerp(haubenEnde, haubenBug, 0.45f)); }
            bau.Ende();
            if (!formel) { bau.Tuerrahmen(-1, breit - 0.17f, unten, Mathf.Min(m.eye.y - 0.14f, b.min.y + b.size.y * 0.64f), zr + r * 1.2f, zf - r * 1.25f); bau.Ende(); bau.Tuerrahmen(1, breit - 0.17f, unten, Mathf.Min(m.eye.y - 0.14f, b.min.y + b.size.y * 0.64f), zr + r * 1.2f, zf - r * 1.25f); bau.Ende(); }
            var mesh = bau.Fertig(id + "_rohbau"); AssetDatabase.CreateAsset(mesh, $"{dir}/{id}_rohbau.asset");
            var go = new GameObject("Rohbau"); go.transform.SetParent(root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>();
            var fern = AssetDatabase.LoadAssetAtPath<Material>("Assets/GT/Resources/ShaderRefs/Fern.mat"); var ms = new Material[mesh.subMeshCount]; for (int i = 0; i < ms.Length; i++) ms[i] = fern; mr.sharedMaterials = ms; mr.enabled = false;
            m.rohbau = mr; m.motorDa = true; m.motorVorn = vorn;
            Debug.Log($"[Auto] {id}: Teile:{info}; Rohbau {mesh.vertexCount} Punkte{(eigen ? ", eigener Motor" : "")}, Karosserie {netz.v.Count} Punkte");
        }
    }

    /// <summary>Kleiner Baukasten fuer Motoren und Rohbau: Kaesten, Rohre und Zylinder mit Punktfarben (Shader GT/Fern). Alles bleibt unter dem Blech (decke).</summary>
    class Rohling
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<int> tri = new List<int>(); readonly List<int> enden = new List<int>();
        public System.Func<float, float, float> decke; public System.Func<int, float, float, float> seite;
        // Farben als sichtbarer Farbton, Alpha = Glanz
        public static readonly Color Dunkel = new Color(0.10f, 0.10f, 0.11f, 0.2f), Blech = new Color(0.24f, 0.25f, 0.27f, 0.35f), Alu = new Color(0.66f, 0.68f, 0.70f, 0.6f), Guss = new Color(0.40f, 0.41f, 0.43f, 0.4f), Schwarz = new Color(0.07f, 0.07f, 0.075f, 0.45f),
            Rot = new Color(0.62f, 0.09f, 0.07f, 0.6f), Kupfer = new Color(0.50f, 0.34f, 0.22f, 0.5f), Gelb = new Color(0.66f, 0.52f, 0.10f, 0.4f), Blau = new Color(0.13f, 0.25f, 0.52f, 0.5f), Weiss = new Color(0.66f, 0.67f, 0.64f, 0.5f);

        void Punkt(Vector3 p, Vector3 no, Color f) { v.Add(p); n.Add(no); c.Add(f); }
        void Viereck(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Color f)
        {
            Vector3 no = Vector3.Cross(q - p, r - p).normalized; int i = v.Count; Punkt(p, no, f); Punkt(q, no, f); Punkt(r, no, f); Punkt(s, no, f); tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        public void Kasten(Vector3 m, Vector3 g, Color f, Quaternion? dreh = null)
        {
            var q = dreh ?? Quaternion.identity; Vector3 E(int x, int y, int z) => m + q * new Vector3(x * g.x / 2, y * g.y / 2, z * g.z / 2);
            Viereck(E(-1, 1, -1), E(-1, 1, 1), E(1, 1, 1), E(1, 1, -1), f); Viereck(E(-1, -1, 1), E(-1, -1, -1), E(1, -1, -1), E(1, -1, 1), f);
            Viereck(E(-1, -1, -1), E(-1, 1, -1), E(1, 1, -1), E(1, -1, -1), f); Viereck(E(1, -1, 1), E(1, 1, 1), E(-1, 1, 1), E(-1, -1, 1), f);
            Viereck(E(-1, -1, 1), E(-1, 1, 1), E(-1, 1, -1), E(-1, -1, -1), f); Viereck(E(1, -1, -1), E(1, 1, -1), E(1, 1, 1), E(1, -1, 1), f);
        }
        public void Rohr(Color f, float r, params Vector3[] w) => Rohr(f, r, 8, w);
        public void Rohr(Color f, float r, int ecken, params Vector3[] w)
        {
            int start = v.Count; Vector3 seit = Vector3.zero;
            for (int k = 0; k < w.Length; k++)
            {
                Vector3 d = (w[Mathf.Min(k + 1, w.Length - 1)] - w[Mathf.Max(k - 1, 0)]).normalized; if (seit == Vector3.zero) seit = Vector3.Cross(d, Mathf.Abs(d.y) < 0.8f ? Vector3.up : Vector3.right).normalized; else seit = Vector3.ProjectOnPlane(seit, d).normalized;
                Vector3 h = Vector3.Cross(d, seit); for (int e = 0; e < ecken; e++) { float a = e * Mathf.PI * 2 / ecken; var o = seit * Mathf.Cos(a) + h * Mathf.Sin(a); Punkt(w[k] + o * r, o, f); }
            }
            for (int k = 0; k + 1 < w.Length; k++) for (int e = 0; e < ecken; e++) { int a = start + k * ecken + e, b = start + k * ecken + (e + 1) % ecken; tri.AddRange(new[] { a, b, b + ecken, a, b + ecken, a + ecken }); }
            foreach (int k in new[] { 0, w.Length - 1 })
            {
                Vector3 no = (k == 0 ? w[0] - w[1] : w[k] - w[k - 1]).normalized; int m = v.Count; Punkt(w[k], no, f); for (int e = 0; e < ecken; e++) Punkt(v[start + k * ecken + e], no, f);
                for (int e = 0; e < ecken; e++) { tri.Add(m); tri.Add(m + 1 + (k == 0 ? (e + 1) % ecken : e)); tri.Add(m + 1 + (k == 0 ? e : (e + 1) % ecken)); }
            }
        }
        public void Ende() => enden.Add(tri.Count);
        public Mesh Fertig(string name)
        {
            // Tuerrahmen hinter die Aussenhaut schieben
            for (int s = 1; s < enden.Count; s++) { var tz = new HashSet<int>(); for (int i = enden[s - 1]; i < enden[s]; i++) tz.Add(tri[i]); foreach (int i in tz) { var p = v[i]; int sg = p.x < 0 ? -1 : 1; p.x = sg * Mathf.Min(Mathf.Abs(p.x), seite(sg, p.y, p.z)); v[i] = p; } }
            // unter das Blech druecken: was zu hoch steht, wird flacher (Hauben sind oft niedrig)
            int teil1 = enden[0]; var zu = new HashSet<int>(); for (int i = 0; i < teil1; i++) zu.Add(tri[i]);
            foreach (int i in zu) { var p = v[i]; p.y = Mathf.Min(p.y, Mathf.Max(decke(p.x, p.z), 0.1f)); v[i] = p; }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.subMeshCount = enden.Count;
            for (int s = 0, von = 0; s < enden.Count; von = enden[s++]) m.SetTriangles(tri.GetRange(von, enden[s] - von), s); m.RecalculateBounds(); return m;
        }

        // ---------------- Baugruppen ----------------
        /// <summary>Dunkle Wanne zwischen den Radhaeusern, damit man nicht durchs Auto schaut. hinten = Trennwand zum Innenraum, vorne = anderes Ende.</summary>
        public void Wanne(float x, float y, float wand, float ende, bool boden)
        {
            float z0 = Mathf.Min(wand, ende), z1 = Mathf.Max(wand, ende), l = z1 - z0;
            if (boden) Kasten(new Vector3(0, y, (z0 + z1) / 2), new Vector3(x * 2, 0.03f, l), Dunkel);
            const int N = 6; for (int s = -1; s <= 1; s += 2) for (int k = 0; k < N; k++) Kasten(new Vector3(s * x, y + 0.35f, z0 + (k + 0.5f) * l / N), new Vector3(0.02f, 0.7f, l / N), Dunkel);       // in Stuecken: jede Ecke folgt der Haube
            if (boden) for (int k = 0; k < N; k++) Kasten(new Vector3((k + 0.5f) / N * x * 2 - x, y + 0.4f, wand), new Vector3(x * 2 / N, 0.8f, 0.02f), Blech);
        }
        public void Kuehler(float x, float y, float z, float b, float h)
        {
            Kasten(new Vector3(x, y + h / 2, z), new Vector3(b, h, 0.05f), Schwarz); Kasten(new Vector3(x, y + h, z), new Vector3(b, 0.05f, 0.08f), Alu);
            for (int s = -1; s <= 1; s += 2) { Kasten(new Vector3(x + s * b / 2, y + h / 2, z), new Vector3(0.05f, h, 0.08f), Alu); Rohr(Schwarz, 0.13f, 12, new Vector3(x + s * b / 4, y + h * 0.5f, z - 0.05f), new Vector3(x + s * b / 4, y + h * 0.5f, z - 0.09f)); }
        }
        public void Federbein(float x, float z, float y)
        {
            Rohr(Blech, 0.075f, 12, new Vector3(x, y + 0.1f, z), new Vector3(x, y + 0.52f, z)); Rohr(Rot, 0.05f, 10, new Vector3(x, y + 0.3f, z), new Vector3(x, y + 0.5f, z)); Rohr(Alu, 0.03f, 8, new Vector3(x, y + 0.5f, z), new Vector3(x, y + 0.57f, z));
        }
        public void Batterie(float x, float y, float z)
        {
            Kasten(new Vector3(x, y + 0.28f, z), new Vector3(0.17f, 0.19f, 0.25f), Schwarz); Kasten(new Vector3(x, y + 0.385f, z), new Vector3(0.175f, 0.025f, 0.255f), Gelb);
            Rohr(Rot, 0.018f, new Vector3(x - 0.04f, y + 0.4f, z + 0.08f), new Vector3(x - 0.04f, y + 0.44f, z + 0.06f), new Vector3(x - 0.2f, y + 0.4f, z)); Rohr(Alu, 0.018f, new Vector3(x + 0.04f, y + 0.4f, z + 0.08f), new Vector3(x + 0.04f, y + 0.43f, z + 0.08f));
        }
        public void Behaelter(float x, float y, float z) { Kasten(new Vector3(x, y + 0.3f, z), new Vector3(0.16f, 0.2f, 0.2f), Weiss); Rohr(Blau, 0.035f, 10, new Vector3(x, y + 0.4f, z), new Vector3(x, y + 0.44f, z)); }
        public void Tank(float x, float y, float z) { Kasten(new Vector3(x, y + 0.17f, z), new Vector3(0.5f, 0.24f, 0.36f), Blech); Rohr(Alu, 0.05f, 12, new Vector3(x, y + 0.29f, z), new Vector3(x, y + 0.33f, z)); for (int s = -1; s <= 1; s += 2) Kasten(new Vector3(x + s * 0.15f, y + 0.295f, z), new Vector3(0.03f, 0.012f, 0.37f), Rot); }
        public void Getriebe(float zm, float zr, float y, bool davor)
        {
            float e = davor ? zr + 0.55f : zr - 0.35f; Rohr(Guss, 0.15f, 10, new Vector3(0, y + 0.2f, zm), new Vector3(0, y + 0.2f, zr), new Vector3(0, y + 0.2f, e)); Rohr(Blech, 0.03f, 8, new Vector3(-0.5f, y + 0.2f, zr), new Vector3(0.5f, y + 0.2f, zr));
        }
        /// <summary>Motorblock mit Koepfen, Ansaugung, Kruemmern, Riementrieb und Schlaeuchen; bank = Winkel der Zylinderreihen.</summary>
        public void Motor(int zyl, float z, float y, float platz, bool quer, string id)
        {
            Color kopf = (id.GetHashCodeStabil() % 4) switch { 0 => Rot, 1 => Schwarz, 2 => Blau, _ => Alu };
            bool boxer = zyl == 6 && (id.StartsWith("Boxer") || id.StartsWith("Porsche992")), reihe = zyl == 4 || id == "Coupe" || id == "Kaiju"; int reihen = reihe ? 1 : 2, je = zyl / reihen; float l = Mathf.Min(je * 0.105f + 0.1f, 0.68f), s0 = v.Count;
            int anfang = v.Count; float w = boxer ? 80 : reihe ? 8 : 40;
            Kasten(new Vector3(0, y + 0.13f, 0), new Vector3(0.34f, 0.12f, l), Guss); Kasten(new Vector3(0, y + 0.25f, 0), new Vector3(boxer ? 0.4f : 0.28f, 0.2f, l), Blech);
            for (int b = 0; b < reihen; b++)
            {
                float s = b == 0 ? 1 : -1; var q = Quaternion.Euler(0, 0, -s * w); Vector3 achse = q * Vector3.up, querR = q * Vector3.right * s, fuss = new Vector3(0, y + 0.24f, 0); float h = boxer ? 0.26f : reihe ? 0.2f : 0.22f;
                Kasten(fuss + achse * h * 0.6f, new Vector3(0.19f, h, l), Guss, q); Kasten(fuss + achse * (h + 0.035f), new Vector3(0.21f, 0.07f, l), Alu, q); Kasten(fuss + achse * (h + 0.09f), new Vector3(0.17f, 0.05f, l * 0.96f), kopf, q); Kasten(fuss + achse * (h + 0.12f), new Vector3(0.09f, 0.02f, l * 0.88f), kopf * 0.8f, q);
                for (int k = 0; k < je; k++)
                {
                    float zk = (k - (je - 1) / 2f) * (l - 0.08f) / je; Vector3 an = fuss + achse * (h + 0.02f) + Vector3.forward * zk;
                    // Zuendkerzenstecker, Ansaugrohr nach innen/oben, Kruemmer nach aussen/unten
                    Rohr(Schwarz, 0.014f, 6, fuss + achse * (h + 0.13f) + Vector3.forward * zk, fuss + achse * (h + 0.155f) + Vector3.forward * zk);
                    Vector3 sammler = reihe ? new Vector3(-0.25f, y + 0.4f, zk) : new Vector3(s * 0.05f, y + (boxer ? 0.42f : 0.5f), zk);
                    Rohr(Alu, 0.021f, 7, an - querR * 0.09f, Vector3.Lerp(an - querR * 0.09f, sammler, 0.5f) + Vector3.up * 0.045f, sammler);
                    Vector3 aus = an + querR * 0.09f, unten = new Vector3((reihe ? 1 : s) * (boxer ? 0.36f : 0.31f), y + 0.12f, zk * 0.45f - 0.05f); Rohr(Kupfer, 0.019f, 7, aus, aus + querR * 0.06f + Vector3.down * 0.02f, Vector3.Lerp(aus, unten, 0.6f) + Vector3.right * s * 0.05f, unten);
                }
                Rohr(Kupfer, 0.034f, 9, new Vector3((reihe ? 1 : s) * (boxer ? 0.36f : 0.31f), y + 0.12f, l * 0.25f), new Vector3((reihe ? 1 : s) * (boxer ? 0.36f : 0.31f), y + 0.1f, -l * 0.6f));
            }
            // Ansaugkasten mit Luftfilter
            if (reihe) { Rohr(Alu, 0.055f, 10, new Vector3(-0.26f, y + 0.41f, -l * 0.45f), new Vector3(-0.26f, y + 0.41f, l * 0.5f)); Rohr(Schwarz, 0.04f, 9, new Vector3(-0.26f, y + 0.41f, l * 0.5f), new Vector3(-0.24f, y + 0.42f, l * 0.5f + 0.12f), new Vector3(-0.05f, y + 0.4f, l * 0.5f + 0.17f)); Rohr(Rot, 0.075f, 12, new Vector3(-0.05f, y + 0.4f, l * 0.5f + 0.12f), new Vector3(0.12f, y + 0.4f, l * 0.5f + 0.12f)); }
            else { float yk = y + (boxer ? 0.44f : 0.53f); Kasten(new Vector3(0, yk, 0), new Vector3(0.2f, 0.09f, l * 0.92f), Schwarz); Kasten(new Vector3(0, yk + 0.055f, 0), new Vector3(0.1f, 0.025f, l * 0.8f), Alu); for (int s = -1; s <= 1; s += 2) { Rohr(Schwarz, 0.045f, 9, new Vector3(s * 0.06f, yk, l * 0.46f), new Vector3(s * 0.1f, yk, l * 0.46f + 0.1f), new Vector3(s * 0.22f, yk - 0.04f, l * 0.46f + 0.13f)); Rohr(Rot, 0.07f, 12, new Vector3(s * 0.2f, yk - 0.04f, l * 0.46f + 0.13f), new Vector3(s * 0.34f, yk - 0.05f, l * 0.46f + 0.13f)); } }
            // Riementrieb und Lichtmaschine
            float zv = l / 2 + 0.03f; Rohr(Guss, 0.075f, 14, new Vector3(0, y + 0.16f, zv), new Vector3(0, y + 0.16f, zv + 0.03f)); Rohr(Alu, 0.05f, 12, new Vector3(0.13f, y + 0.32f, zv - 0.08f), new Vector3(0.13f, y + 0.32f, zv + 0.03f)); Rohr(Guss, 0.045f, 12, new Vector3(-0.12f, y + 0.31f, zv), new Vector3(-0.12f, y + 0.31f, zv + 0.03f));
            Vector3[] rm = { new Vector3(0.07f, y + 0.14f, zv + 0.02f), new Vector3(0.18f, y + 0.33f, zv + 0.02f), new Vector3(0.12f, y + 0.375f, zv + 0.02f), new Vector3(-0.13f, y + 0.36f, zv + 0.02f), new Vector3(-0.165f, y + 0.3f, zv + 0.02f), new Vector3(-0.07f, y + 0.13f, zv + 0.02f), new Vector3(0, y + 0.085f, zv + 0.02f), new Vector3(0.07f, y + 0.14f, zv + 0.02f) }; Rohr(Schwarz, 0.009f, 5, rm);
            // Turbolader und Kuehlschlaeuche
            if (reihe || zyl == 6) { var t = new Vector3(0.36f, y + 0.24f, l * 0.2f); Rohr(Alu, 0.075f, 14, t, t + Vector3.forward * 0.06f); Rohr(Kupfer, 0.06f, 12, t - Vector3.forward * 0.08f, t); Rohr(Blau, 0.032f, 9, t + new Vector3(0, 0.05f, 0.06f), t + new Vector3(0.02f, 0.16f, 0.1f), t + new Vector3(-0.12f, 0.22f, 0.16f), new Vector3(0.05f, y + 0.42f, l * 0.5f + 0.14f)); }
            Rohr(Schwarz, 0.024f, 8, new Vector3(-0.1f, y + 0.33f, zv), new Vector3(-0.18f, y + 0.38f, zv + 0.12f), new Vector3(-0.24f, y + 0.34f, zv + 0.24f)); Rohr(Schwarz, 0.024f, 8, new Vector3(0.16f, y + 0.2f, zv), new Vector3(0.24f, y + 0.18f, zv + 0.12f), new Vector3(0.26f, y + 0.18f, zv + 0.24f));
            // einbauen: quer oder laengs, passend zum Platz
            float enge = Mathf.Min(1.08f, platz / (quer ? l * 0.5f + 0.2f : boxer ? 0.52f : 0.44f)); var dreh = Quaternion.Euler(0, quer ? 90 : 0, 0);
            for (int i = anfang; i < v.Count; i++) { var p = v[i]; p.y -= y; p = dreh * p * enge; v[i] = p + new Vector3(0, y, z); n[i] = dreh * n[i]; }
            // Domstrebe
            float yd = y + 0.55f; Rohr(Rot, 0.017f, 8, new Vector3(-platz + 0.04f, yd, z - 0.02f), new Vector3(-platz * 0.5f, yd + 0.03f, z - 0.02f), new Vector3(platz * 0.5f, yd + 0.03f, z - 0.02f), new Vector3(platz - 0.04f, yd, z - 0.02f));
        }
        /// <summary>Blick hinter die Tuer: Innenblech mit Flankenschutz-Rohren.</summary>
        public void Tuerrahmen(int s, float x, float y0, float y1, float z0, float z1)
        {
            Kasten(new Vector3(s * x, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(0.015f, y1 - y0, z1 - z0), Dunkel); float xa = s * (x + 0.045f);
            foreach (float f in new[] { 0.2f, 0.5f, 0.8f }) Rohr(Alu, 0.02f, 8, new Vector3(xa, Mathf.Lerp(y0, y1, f), z0 + 0.03f), new Vector3(xa, Mathf.Lerp(y0, y1, f), z1 - 0.03f));
            Rohr(Alu, 0.018f, 8, new Vector3(xa, y0 + 0.04f, z0 + 0.05f), new Vector3(xa, y1 - 0.04f, z1 - 0.05f)); Rohr(Alu, 0.018f, 8, new Vector3(xa, y1 - 0.04f, z0 + 0.05f), new Vector3(xa, y0 + 0.04f, z1 - 0.05f));
        }
    }

    static class Fest { public static int GetHashCodeStabil(this string s) { int h = 7; foreach (char c in s) h = (h * 31 + c) & 0xFFFFFF; return h; } }
}
