using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Scheinwerfer, Rueck- und Bremslichter eines Autos. Ein harter Treffer an der Lampe loescht sie bis zur Reparatur.</summary>
    public class Lichter : MonoBehaviour
    {
        /// <summary>Lampenmitte aus dem Modell: x Abstand zur Mitte, y ueber dem Boden, z ab Radmitte, dann halbe Breite und Hoehe; zuerst vorn, dann hinten.</summary>
        static readonly Dictionary<string, float[]> Orte = new Dictionary<string, float[]>
        {
            ["Kompakt"] = new[] { .53f, .655f, 1.93f, .13f, .07f, .47f, .95f, -1.98f, .26f, .08f }, ["Mieze"] = new[] { .53f, .655f, 1.93f, .13f, .07f, .47f, .95f, -1.98f, .26f, .08f },
            ["Sport"] = new[] { .66f, .75f, 1.75f, .08f, .06f, .68f, .97f, -1.95f, .12f, .08f }, ["KompaktCup"] = new[] { .525f, .645f, 1.89f, .12f, .07f, .66f, .71f, -1.84f, .09f, .11f },
            ["Roadster"] = new[] { .58f, .53f, 1.71f, .10f, .06f, .61f, .69f, -1.64f, .12f, .06f }, ["Muscle"] = new[] { .69f, .635f, 1.95f, .08f, .08f, .57f, .675f, -2.40f, .11f, .07f },
            ["MuscleS"] = new[] { .61f, .655f, 2.31f, .12f, .05f, .52f, .77f, -2.65f, .24f, .025f }, ["Limousine"] = new[] { .50f, .595f, 2.04f, .15f, .045f, .54f, .64f, -2.11f, .20f, .05f },
            ["Coupe"] = new[] { .555f, .645f, 1.99f, .12f, .05f, .52f, .80f, -2.22f, .20f, .06f }, ["Tuner"] = new[] { .58f, .58f, 1.81f, .12f, .05f, .64f, .775f, -2.10f, .10f, .07f },
            ["Mittelmotor"] = new[] { .575f, .615f, 1.83f, .12f, .045f, .50f, .73f, -2.14f, .22f, .05f }, ["Keil"] = new[] { .645f, .425f, 2.17f, .075f, .045f, .40f, .54f, -1.99f, .16f, .05f },
            ["Rosso"] = new[] { .54f, .39f, 2.24f, .14f, .05f, .57f, .69f, -2.14f, .06f, .06f }, ["Klassik"] = new[] { .65f, .565f, 1.62f, .08f, .08f, .56f, .60f, -1.78f, .05f, .05f },
            ["Boxer"] = new[] { .585f, .62f, 1.77f, .11f, .07f, .59f, .72f, -1.79f, .13f, .06f }, ["Phoenix"] = new[] { .555f, .57f, 1.97f, .17f, .04f, .57f, .84f, -2.29f, .22f, .05f },
            ["Rallye"] = new[] { .475f, .585f, 1.96f, .15f, .055f, .59f, .74f, -2.08f, .14f, .07f }, ["Drift"] = new[] { .44f, .545f, 1.85f, .13f, .05f, .46f, .61f, -2.06f, .20f, .05f },
            ["Knirps"] = new[] { .50f, .60f, 1.44f, .075f, .075f, .455f, .535f, -1.48f, .03f, .03f }, ["Porsche992"] = new[] { .66f, .64f, 1.72f, .10f, .06f, .55f, .635f, -2.12f, .24f, .035f },
            ["Citrin"] = new[] { 0.639f, 0.521f, 1.98f, 0.199f, 0.136f, 0.442f, 0.609f, -2.2f, 0.381f, 0.0917f }, ["Hyper"] = new[] { .635f, .655f, 2.10f, .16f, .03f, .57f, .965f, -1.54f, .24f, .025f }, ["Prototyp"] = new[] { 0.851f, 0.323f, 2.11f, 0.0705f, 0.113f, 0.805f, 0.288f, -2.32f, 0.111f, 0.0528f },
            ["Formel"] = new[] { 0.1f, 0.4f, 2.3f, 0.04f, 0.03f, 0.025f, 0.255f, -2.33f, 0.044f, 0.036f }, ["Maunz"] = new[] { 0.79f, 0.56f, 1.5f, 0.0749f, 0.0548f, 0.42f, 0.86f, -1.22f, 0.085f, 0.0599f },
            ["P963"] = new[] { .65f, .41f, 2.39f, .19f, .045f, .95f, .985f, -2.38f, .015f, .15f }, ["Halcyon"] = new[] { 0.853f, 0.415f, 2.31f, 0.0595f, 0.17f, 0.884f, 0.496f, -2.36f, 0.052f, 0.177f }, ["Flauschi"] = new[] { 0.675f, 0.26f, 2.38f, 0.136f, 0.016f, 0.72f, 0.495f, -2.45f, 0.133f, 0.038f }, ["Kometa"] = new[] { 0.831f, 0.35f, 2.37f, 0.115f, 0.0964f, 0.756f, 0.501f, -2.45f, 0.218f, 0.15f },
            ["Lynx"] = new[] { 0.784f, 0.51f, 2.37f, 0.103f, 0.0908f, 0.78f, 0.257f, -2.26f, 0.109f, 0.042f }, ["Nordwind"] = new[] { 0.762f, 0.372f, 2.34f, 0.111f, 0.134f, 0.494f, 0.373f, -2.37f, 0.43f, 0.091f },
            ["Orca"] = new[] { 0.718f, 0.498f, 2.28f, 0.088f, 0.113f, 0.795f, 0.245f, -2.25f, 0.103f, 0.0285f }, ["Raijin"] = new[] { 0.773f, 0.482f, 2.39f, 0.0926f, 0.15f, 0.874f, 0.399f, -2.43f, 0.0815f, 0.169f },
            ["BoxerGT4"] = new[] { .615f, .604f, 1.823f, .113f, .072f, .62f, .707f, -1.844f, .134f, .062f }, ["Falke"] = new[] { .622f, .598f, 1.885f, .124f, .046f, .541f, .717f, -2.204f, .227f, .052f },
            ["Kaiju"] = new[] { .594f, .623f, 2.03f, .122f, .051f, .557f, .781f, -2.264f, .204f, .061f }, ["MuscleGT4"] = new[] { .711f, .6f, 1.95f, .08f, .08f, .587f, .64f, -2.4f, .11f, .07f },
            ["Nova"] = new[] { .597f, .607f, 2.058f, .157f, .029f, .536f, .911f, -1.509f, .235f, .025f }, ["RossoGT4"] = new[] { .551f, .355f, 2.24f, .14f, .05f, .581f, .655f, -2.14f, .06f, .06f },
            ["Titan"] = new[] { .6f, .552f, 1.968f, .175f, .041f, .616f, .83f, -2.288f, .227f, .052f }, ["TunerGT4"] = new[] { .627f, .562f, 1.864f, .124f, .052f, .692f, .763f, -2.163f, .103f, .072f },
            ["Isar"] = new[] { 0.626f, 0.641f, 2.29f, 0.201f, 0.0793f, 0.441f, 0.803f, -2.45f, 0.35f, 0.109f }, ["Cinghiale"] = new[] { 0.69f, 0.55f, 2.2f, 0.163f, 0.0865f, 0.463f, 0.767f, -2.1f, 0.38f, 0.11f },
            ["Neckar"] = new[] { 0.721f, 0.63f, 1.87f, 0.0896f, 0.0555f, 0.467f, 0.697f, -2.2f, 0.401f, 0.0546f }, ["Kea"] = new[] { 0.695f, 0.481f, 2.28f, 0.169f, 0.0935f, 0.489f, 0.729f, -2.2f, 0.429f, 0.034f },
            ["Zenit"] = new[] { .66f, .715f, 1.75f, .08f, .06f, .68f, .935f, -1.95f, .12f, .08f },
            ["Bison"] = new[] { .415f, .497f, 2.207f, .4f, .056f, .389f, .816f, -2.372f, .389f, .072f },
            ["Kondor"] = new[] { .7f, .46f, 2.305f, .15f, .05f, .58f, .5f, -2.7f, .22f, .06f },
            ["Kojote"] = new[] { .62f, .42f, 2.037f, .11f, .06f, .6f, .46f, -2.54f, .18f, .08f },
            ["Stachel"] = new[] { .48f, .53f, 1.871f, .16f, .05f, .542f, .489f, -2.29f, .102f, .038f },
            ["Sperber"] = new[] { .68f, .42f, 2.171f, .12f, .07f, .52f, .55f, -2.48f, .26f, .06f },
            ["Tornado"] = new[] { .7f, .62f, 2.043f, .16f, .045f, .62f, .68f, -2.53f, .15f, .07f },
            ["Taifun"] = new[] { .66f, .6f, 2.042f, .17f, .04f, .62f, .66f, -2.54f, .16f, .06f },
            ["Kurzoval"] = new[] { .66f, .52f, 1.99f, .16f, .06f, .62f, .6f, -2.51f, .18f, .07f },
            ["Vollgas"] = new[] { .1f, .32f, 2.55f, .04f, .03f, .038f, .345f, -2.213f, .038f, .044f },
            ["Argon"] = new[] { .1f, .35f, 2.6f, .04f, .03f, .025f, .33f, -2.49f, .025f, .05f },
            ["Neon"] = new[] { .1f, .35f, 2.85f, .04f, .03f, .02f, .3f, -2.158f, .02f, .05f },
            ["Onyx"] = new[] { .1f, .35f, 2.75f, .04f, .03f, .02f, .253f, -1.978f, .03f, .076f },
            ["Volt"] = new[] { .1f, .4f, 2.45f, .04f, .03f, .014f, .38f, -2.413f, .014f, .032f },
            ["Senator"] = new[] { .1f, .35f, 2.4f, .04f, .03f, .02f, .447f, -1.821f, .03f, .043f },
            ["Goldrausch"] = new[] { .1f, .35f, 2.05f, .04f, .03f, .02f, .35f, -1.9f, .02f, .02f },
            ["Scarlatto"] = new[] { .1f, .35f, 2.45f, .04f, .03f, .022f, .451f, -1.995f, .019f, .059f },
            ["Alpino"] = new[] { .44f, .56f, 1.945f, .24f, .1f, .645f, .704f, -1.771f, .085f, .137f },
            ["Nordlicht"] = new[] { .581f, .6f, 1.928f, .206f, .1f, .295f, .701f, -2.089f, .295f, .046f },
            ["Fiora"] = new[] { .434f, .46f, 1.918f, .202f, .11f, .52f, .685f, -1.949f, .129f, .05f },
            ["Taiga"] = new[] { .514f, .671f, 1.823f, .203f, .084f, .522f, .646f, -1.824f, .21f, .072f },
            ["Zenturio"] = new[] { .792f, .497f, 1.975f, .136f, .231f, .84f, .52f, -1.985f, .09f, .025f },
            ["Mamba"] = new[] { .563f, .322f, 1.975f, .182f, .029f, .626f, .611f, -1.975f, .08f, .08f },
            ["Keiler"] = new[] { .656f, .545f, 1.614f, .03f, .031f, .361f, .57f, -1.9f, .333f, .192f },
            ["Voltaro"] = new[] { .638f, .477f, 1.798f, .228f, .081f, .621f, .739f, -1.739f, .179f, .061f },
        };
        const float Boden = -0.09f;       // Nullpunkt des Autos liegt 9 cm ueber dem Boden

        public static readonly List<Lichter> Alle = new List<Lichter>();
        public RaceCar car; public Vector3 vorn, hinten; public Vector2 massV, massH; public bool kaputtL, kaputtR, hintenWeg; public float brems, abstand;
        Light strahl; readonly List<Material> glas = new List<Material>(), klar = new List<Material>(); int klarStand = -1; float glasAn = -1, glasBr = -1;
        public int GlasDreiecke, KlarDreiecke; public bool renner;
        static readonly HashSet<string> Led = new HashSet<string> { "Citrin", "Isar", "Cinghiale", "Kea", "Prototyp", "Flauschi", "Orca", "Lynx", "Kometa", "Halcyon", "Raijin", "Nordwind", "Zenturio", "Voltaro" };
        /// <summary>Rennwagen fahren auch am Tag mit Licht.</summary>
        static readonly HashSet<string> Renner = new HashSet<string>(Led) { "P963", "Porsche992", "Neckar", "Titan", "Zenit", "Kaiju", "Falke", "Mamba", "Keiler" };
        class Schale { public string pfad; public Mesh netz; public Texture tex; public Vector2 st, so; public bool voll; }
        static readonly Dictionary<string, List<Schale>> schalen = new Dictionary<string, List<Schale>>();

        /// <summary>
        /// Schneidet einmal je Modell die Glasflaechen der Rueckleuchten aus dem Autonetz und legt sie als leuchtende Schicht darueber.
        /// Haengt im Modell, verbiegt sich also bei Unfaellen mit und faellt mit dem Teil ab.
        /// </summary>
        void Glas(CarModel model, string id, bool front)
        {
            var vor = Resources.Load<Material>(front ? "ShaderRefs/Scheinwerfer" : "ShaderRefs/Ruecklicht"); if (!model || !vor) return;
            string key = (front ? "v/" : "h/") + model.gameObject.name + "/" + id + "/" + model.GetComponentsInChildren<MeshFilter>().Length;
            if (!schalen.TryGetValue(key, out var liste))
            {
                schalen[key] = liste = new List<Schale>();
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var ms = mf.sharedMesh; var re = mf.GetComponent<Renderer>(); if (!ms || !re || !ms.isReadable) continue;
                    var mats = re.sharedMaterials; Vector3[] vs = null, ns = null; Vector2[] us = null; var zu = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    for (int u = 0; u < ms.subMeshCount && u < mats.Length; u++)
                    {
                        string n = mats[u] ? mats[u].name : ""; bool ganz = front ? n.StartsWith("Licht") : n.StartsWith("Ruecklicht") || n.Contains("_Rear") && n.Contains("Emissive");
                        if (front && (n.Contains("Headlight") || n.Contains("HEADLIGHT") || n.Contains("Light_Front"))) ganz = true;
                        if (!ganz && !n.Contains("Lights_and_Glass")) continue;
                        vs ??= ms.vertices; ns ??= ms.normals; us ??= ms.uv;
                        var tr = ms.GetTriangles(u); var neu = new Dictionary<int, int>(); var v = new List<Vector3>(); var no = new List<Vector3>(); var uv = new List<Vector2>(); var ort = new List<Vector3>(); var t = new List<int>();
                        for (int k = 0; k < tr.Length; k += 3)
                        {
                            var m = zu.MultiplyPoint3x4((vs[tr[k]] + vs[tr[k + 1]] + vs[tr[k + 2]]) / 3);
                            if (front) { if (m.z < vorn.z - 0.45f || Mathf.Abs(Mathf.Abs(m.x) - vorn.x) > massV.x + (ganz ? 0.12f : 0.035f) || Mathf.Abs(m.y - vorn.y) > massV.y + (ganz ? 0.10f : 0.025f)) continue; }
                            else if (m.z > hinten.z + 0.30f || !ganz && (Mathf.Abs(Mathf.Abs(m.x) - hinten.x) > massH.x + 0.05f || Mathf.Abs(m.y - hinten.y) > massH.y + (id == "Kompakt" || id == "Mieze" ? 0.01f : 0.08f))) continue;
                            for (int e = 0; e < 3; e++)
                            {
                                int a = tr[k + e];
                                if (!neu.TryGetValue(a, out int b))
                                {
                                    neu[a] = b = v.Count; v.Add(vs[a]); no.Add(a < ns.Length ? ns[a] : Vector3.back); uv.Add(a < us.Length ? us[a] : Vector2.zero);
                                    var w = zu.MultiplyPoint3x4(vs[a]); float se = m.x < 0 ? -1 : 1; if (front) ort.Add(new Vector3(w.x * se - vorn.x, w.y - vorn.y, se)); else ort.Add(new Vector2(w.x - (w.x < 0 ? -hinten.x : hinten.x), w.y - hinten.y));
                                }
                                t.Add(b);
                            }
                        }
                        if (t.Count == 0) continue;
                        var netz = new Mesh { name = "Ruecklichtglas" }; if (v.Count > 65000) netz.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        netz.SetVertices(v); netz.SetNormals(no); netz.SetUVs(0, uv); netz.SetUVs(1, ort); netz.SetTriangles(t, 0); netz.RecalculateBounds();
                        bool bild = mats[u].HasProperty("baseColorTexture") && mats[u].GetTexture("baseColorTexture");
                        liste.Add(new Schale { pfad = Pfad(mf.transform, model.transform), netz = netz, voll = ganz || !bild, tex = bild ? mats[u].GetTexture("baseColorTexture") : null, st = bild ? mats[u].GetTextureScale("baseColorTexture") : Vector2.one, so = bild ? mats[u].GetTextureOffset("baseColorTexture") : Vector2.zero });
                    }
                }
            }
            foreach (var s in liste)
            {
                var eltern = s.pfad == "" ? model.transform : model.transform.Find(s.pfad); if (!eltern) continue;
                var g = new GameObject(front ? "Scheinwerferglas" : "Ruecklichtglas"); g.transform.SetParent(eltern, false); g.AddComponent<MeshFilter>().sharedMesh = s.netz; int dn = (int)s.netz.GetIndexCount(0) / 3;
                if (front)
                {
                    KlarDreiecke += dn; var mk = new Material(vor); mk.SetVector("_Halb", new Vector4(massV.x, massV.y, 0, 0)); bool alt = massV.x < massV.y * 1.35f || id == "Klassik" || id == "Knirps" || id == "Muscle" || id == "MuscleGT4"; mk.SetFloat("_Stil", Led.Contains(id) || id == "Porsche992" ? 2 : alt ? 1 : 0); klar.Add(mk);
                    var rk = g.AddComponent<MeshRenderer>(); rk.sharedMaterial = mk; rk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rk.receiveShadows = false; rk.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; continue;
                }
                GlasDreiecke += dn;
                var m = new Material(vor); if (s.tex) { m.mainTexture = s.tex; m.mainTextureScale = s.st; m.mainTextureOffset = s.so; }
                m.SetFloat("_Voll", s.voll ? 1 : 0); m.SetVector("_Halb", new Vector4(massH.x, massH.y, 0, 0)); glas.Add(m);
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }
        static string Pfad(Transform t, Transform wurzel) { string p = ""; for (; t && t != wurzel; t = t.parent) p = p == "" ? t.name : t.name + "/" + p; return p; }
        public void GlasStellen(bool nacht)
        {
            bool tagLicht = !nacht && renner; nacht |= Umwelt.Abend; int st = (nacht ? 1 : 0) + (tagLicht ? 8 : 0) + (kaputtL ? 2 : 0) + (kaputtR ? 4 : 0);
            if (st != klarStand) { klarStand = st; foreach (var m in klar) { m.SetFloat("_An", nacht ? 1 : tagLicht ? 0.75f : 0); m.SetFloat("_Tag", 0.55f); m.SetVector("_Kaputt", new Vector4(kaputtL ? 1 : 0, kaputtR ? 1 : 0, 0, 0)); } }
            float an = nacht ? 0.36f : 0, br = brems * (nacht ? 1.3f : 1.5f); if (an == glasAn && br == glasBr) return;
            glasAn = an; glasBr = br; foreach (var m in glas) { m.SetFloat("_An", an); m.SetFloat("_Bremse", br); }
        }
        void OnDestroy() { foreach (var m in glas) if (m) Destroy(m); foreach (var m in klar) if (m) Destroy(m); }

        public static Lichter An(RaceCar c, string id)
        {
            var l = c.gameObject.AddComponent<Lichter>(); l.car = c;
            if (!Orte.TryGetValue(id, out var o)) o = Orte["Kompakt"];
            l.vorn = new Vector3(o[0], o[1] + Boden, o[2]); l.massV = new Vector2(o[3], o[4]); l.hinten = new Vector3(o[5], o[6] + Boden, o[7]); l.massH = new Vector2(o[8], o[9]); l.renner = Renner.Contains(id); l.Glas(c.GetComponentInChildren<CarModel>(), id, false); l.Glas(c.GetComponentInChildren<CarModel>(), id, true);
            return l;
        }
        public static bool Bekannt(string id) => Orte.ContainsKey(id);
        void OnEnable() => Alle.Add(this);
        void OnDisable() => Alle.Remove(this);

        public void Treffer(Vector3 lp, float dv)
        {
            if (dv < 7f || lp.z < vorn.z - 0.9f) return;
            float reich = Mathf.Min(0.35f + dv * 0.02f, vorn.x * 1.6f);      // eng stehende Lampen: ein Treffer aussen loescht nur eine Seite
            if (Mathf.Abs(lp.x + vorn.x) < reich) kaputtL = true;
            if (Mathf.Abs(lp.x - vorn.x) < reich) kaputtR = true;
        }
        public void Heil() { kaputtL = kaputtR = false; }
        public int Heile => (kaputtL ? 0 : 1) + (kaputtR ? 0 : 1);

        /// <summary>Unitys Lampe beleuchtet nur Autos (Landschaft rechnet selbst, siehe GTLicht.cginc).</summary>
        public void AufAutos(bool an)
        {
            if (an && !strahl)
            {
                var g = new GameObject("Scheinwerfer"); g.transform.SetParent(transform, false); g.transform.localPosition = new Vector3(0, vorn.y, vorn.z + 0.1f); g.transform.localRotation = Quaternion.Euler(1.5f, 0, 0);
                strahl = g.AddComponent<Light>(); strahl.type = LightType.Spot; strahl.range = 55; strahl.spotAngle = 62; strahl.innerSpotAngle = 14; strahl.color = new Color(1f, 0.97f, 0.90f);
                strahl.shadows = LightShadows.None; strahl.renderMode = LightRenderMode.ForcePixel; strahl.cullingMask = 1 << 2;
            }
            if (strahl) { strahl.enabled = an; if (an) strahl.intensity = 0.22f * Heile; }
        }
    }

    /// <summary>Sammelt jedes Bild die Lampen: die naechsten als Lichtquellen fuer Landschaft und Lichtstrahlen, alle als leuchtende Punkte.</summary>
    public class Lichtanlage : MonoBehaviour
    {
        public const int Max = 8, MaxMast = 6;
        public int lampen, masten, punkte;
        readonly Vector4[] p = new Vector4[Max], f = new Vector4[Max], r = new Vector4[Max], mp = new Vector4[MaxMast], mf = new Vector4[MaxMast];
        readonly List<Lichter> nah = new List<Lichter>(); readonly List<Mast> mnah = new List<Mast>();
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Vector4> mass = new List<Vector4>(); readonly List<Color> col = new List<Color>(); readonly List<int> tri = new List<int>();
        Mesh netz; Material mat; Vector3 kam;
        public static List<Mast> Masten = new List<Mast>();
        public struct Mast { public Vector3 kopf, ziel; }

        static readonly System.Comparison<Lichter> Naeher = (a, b) => a.abstand.CompareTo(b.abstand);
        System.Comparison<Mast> mastNaeher;

        void LateUpdate()
        {
            var c = Camera.main; if (!c || !Landschaft.Moeglich) return;
            if (!mat)
            {
                var m = Resources.Load<Material>("ShaderRefs/Schein"); if (!m) return;
                mat = new Material(m); netz = new Mesh { name = "Lampen" }; netz.MarkDynamic(); mastNaeher = (a, b) => (a.kopf - kam).sqrMagnitude.CompareTo((b.kopf - kam).sqrMagnitude);
            }
            kam = c.transform.position; bool nacht = Umwelt.Nacht; v.Clear(); uv.Clear(); mass.Clear(); col.Clear(); tri.Clear(); nah.Clear(); lampen = 0; masten = 0;
            foreach (var l in Lichter.Alle)
            {
                if (!l.car) continue;
                l.abstand = (l.transform.position - kam).sqrMagnitude; if (l.car.damage && l.car.damage.player) l.abstand = -1;
                nah.Add(l); l.brems = Mathf.MoveTowards(l.brems, (l.car.gear < 0 ? l.car.throttleIn : l.car.inputLocked ? 1 : l.car.brakeIn) > 0.04f ? 1 : 0, Time.unscaledDeltaTime * 14);
            }
            nah.Sort(Naeher);
            int stufe = Grafik.Stufe, platz = stufe == 0 ? 4 : stufe == 1 ? 6 : Max, aufAutos = stufe <= 1 ? 1 : stufe == 2 ? 2 : 4;
            for (int i = 0; i < nah.Count; i++)
            {
                var l = nah[i]; var t = l.transform; float d = Mathf.Sqrt(Mathf.Max(0, (t.position - kam).sqrMagnitude));
                if (d > 700) { l.AufAutos(false); continue; }
                l.GlasStellen(nacht); bool ich = l.abstand < 0; Vector3 vor = t.forward, re = t.right;
                if (nacht)
                {
                    l.AufAutos(i < aufAutos && l.Heile > 0);
                    var ziel = (vor - t.up * 0.028f).normalized;
                    // eigenes Auto: zwei getrennte Kegel und rotes Bremslicht auf der Strasse; andere: beide Lampen zusammen
                    if (ich)
                    {
                        if (!l.kaputtL) Lampe(platz, t.TransformPoint(-l.vorn.x, l.vorn.y, l.vorn.z), ziel, re, 1, 1, 0);
                        if (!l.kaputtR) Lampe(platz, t.TransformPoint(l.vorn.x, l.vorn.y, l.vorn.z), ziel, re, 1, 1, 0);
                        if (!l.hintenWeg) Lampe(platz, t.TransformPoint(0, l.hinten.y, l.hinten.z), (-vor - t.up * 0.12f).normalized, -re, 0.012f + 0.045f * l.brems, 3.2f, 1);
                    }
                    else if (l.Heile > 0 && d < 260) Lampe(platz, t.TransformPoint(l.kaputtL ? l.vorn.x : l.kaputtR ? -l.vorn.x : 0, l.vorn.y, l.vorn.z), ziel, re, l.Heile, 1.1f, 0);
                }
                else l.AufAutos(false);
                if (l.car.blinkt != 0 && d < 320 && Mathf.Repeat(Time.time * 1.5f + i * 0.37f, 1) < 0.55f)
                {
                    int bs = l.car.blinkt; var or = new Color(1f, 0.42f, 0.02f); Punkt(t.TransformPoint(bs * l.hinten.x * 1.04f, l.hinten.y, l.hinten.z), -vor, l.massH * 0.7f, or, 2.2f, 0.9f, d); Punkt(t.TransformPoint(bs * l.vorn.x * 1.04f, l.vorn.y, l.vorn.z), vor, l.massH * 0.7f, or, 1.6f, 0.6f, d);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    // Abend und Rennwagen am Tag: Lampen an, aber kein Lichtkegel
                    float hell = nacht ? 1.9f : Umwelt.Abend ? 1.2f : l.renner ? 0.55f : 0;
                    if (hell > 0 && !(s < 0 ? l.kaputtL : l.kaputtR)) Punkt(t.TransformPoint(s * l.vorn.x, l.vorn.y, l.vorn.z), vor, l.massV, new Color(1f, 0.95f, 0.85f), hell, nacht ? 1.5f : 0.8f, d, l.KlarDreiecke > 0 && !l.car.fern ? Mathf.InverseLerp(30, 110, d) : 1);
                    float rot = nacht || Umwelt.Abend ? 0.55f + 1.1f * l.brems : 0.95f * l.brems;
                    // nah leuchtet nur das Glas selbst; erst in der Ferne, wo es kaum noch Bildpunkte hat, hilft ein kleiner Lichtpunkt
                    rot *= l.GlasDreiecke > 0 && !l.car.fern ? Mathf.InverseLerp(30, 110, d) : 1;
                    if (rot > 0.02f && !l.hintenWeg) Punkt(t.TransformPoint(s * l.hinten.x, l.hinten.y, l.hinten.z), -vor, l.massH * 0.6f, new Color(1f, 0.035f, 0.02f), rot, 0.3f, d);
                }
            }
            if (nacht)
            {
                mnah.Clear(); mnah.AddRange(Masten); mnah.Sort(mastNaeher);
                for (int i = 0; i < mnah.Count; i++)
                {
                    var m = mnah[i]; float d = (m.kopf - kam).magnitude; if (d > 1500) break;
                    var zu = (m.ziel - m.kopf).normalized;
                    if (i < MaxMast) { mp[masten] = new Vector4(m.kopf.x, m.kopf.y, m.kopf.z, 1); mf[masten++] = zu; }
                    Punkt(m.kopf, Vector3.Lerp(zu, (kam - m.kopf).normalized, 0.55f), new Vector2(0.75f, 0.32f), new Color(1f, 0.95f, 0.82f), 1.5f, 3.2f, d);
                }
            }
            Shader.SetGlobalVectorArray("_GTLampP", p); Shader.SetGlobalVectorArray("_GTLampF", f); Shader.SetGlobalVectorArray("_GTLampR", r);
            Shader.SetGlobalVectorArray("_GTMastP", mp); Shader.SetGlobalVectorArray("_GTMastF", mf); Shader.SetGlobalVector("_GTLampN", new Vector4(lampen, masten, 0, 0));
            punkte = v.Count / 4; if (punkte == 0) return;
            netz.Clear(); netz.SetVertices(v); netz.SetUVs(0, uv); netz.SetUVs(1, mass); netz.SetColors(col); netz.SetTriangles(tri, 0, false); netz.bounds = new Bounds(kam, Vector3.one * 3000);
            Graphics.RenderMesh(new RenderParams(mat) { worldBounds = netz.bounds, layer = 1 }, netz, 0, Matrix4x4.identity);
        }

        void Lampe(int platz, Vector3 ort, Vector3 vor, Vector3 rechts, float staerke, float breite, float rot)
        {
            if (lampen >= platz) return;
            p[lampen] = new Vector4(ort.x, ort.y, ort.z, staerke); f[lampen] = new Vector4(vor.x, vor.y, vor.z, breite); r[lampen++] = new Vector4(rechts.x, rechts.y, rechts.z, rot);
        }
        /// <summary>Leuchtflaeche in Lampengroesse und runder Schein darum, nur von vorn sichtbar.</summary>
        void Punkt(Vector3 ort, Vector3 vor, Vector2 halb, Color farbe, float hell, float schein, float d, float kern = 1)
        {
            float w = Vector3.Dot((kam - ort).normalized, vor); if (w < 0.05f) return;
            float auf = Mathf.Clamp01(w * 4), blend = w * w * w;
            // kern 0: das Glas des Modells leuchtet selbst, dann nur ein schwacher Schein
            var a = farbe * (hell * auf * kern); a.a = 1; if (kern > 0.01f) Quad(ort, halb.x * Mathf.Lerp(0.5f, 1, w) * 1.5f, halb.y * 1.6f, 0, a);
            // weit weg nicht kleiner als etwa zwei Bildpunkte, ganz nah nicht bildfuellend
            float g = Mathf.Max(Mathf.Min(schein, 0.25f + d * 0.06f) * (0.45f + 0.55f * blend), d * 0.006f); a = farbe * (hell * auf * (0.18f + 0.55f * blend) * (0.4f + 0.6f * kern)); a.a = 1; Quad(ort, g, g, 1, a);
        }
        void Quad(Vector3 ort, float b, float h, float art, Color c)
        {
            int s = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(ort); uv.Add(new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1)); mass.Add(new Vector4(b, h, art, 0)); col.Add(c); }
            tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2);
        }
        void OnDestroy() { if (netz) Destroy(netz); if (mat) Destroy(mat); }
    }
}
