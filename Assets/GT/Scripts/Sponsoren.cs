using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Sponsoren-Lackierungen (Nummern ab 12): Muster und Farben rechnet Shader GT/Lack aus der Lage am Auto, Logos und Startnummern kommen
    /// aus Resources/Sponsoren/s0..s9 (gezeichnet von Tools/sponsoren/bauen.sh). Alle Marken sind erfunden.
    /// </summary>
    public static class Sponsoren
    {
        public class Def { public string name; public int muster; public Color a, b, c; }
        public const int Erste = 12;
        static Color C(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        static Def D(string n, int m, int a, int b, int c) => new Def { name = n, muster = m, a = C(a), b = C(b), c = C(c) };

        // Muster: 1 Diagonale, 2 Rennstreifen, 3 Bauchbinde, 4 Schwung, 5 Pfeile, 6 Pixel
        public static readonly Def[] Alle =
        {
            D("Kraxo Reifen", 1, 0xF2F2F2, 0xD8121C, 0x151515),
            D("Brizzl Energy", 4, 0x101312, 0x37C414, 0xE8FFE0),
            D("Flupp Cola", 4, 0xC30F1F, 0xF4F4F4, 0x7A0712),
            D("Donnergummi", 3, 0xFFC800, 0x141414, 0xFFFFFF),
            D("Moosberg Bremsen", 2, 0x0E4A2C, 0xD8AE45, 0xF3E6BE),
            D("Quarzo Uhren", 1, 0xC9D2DC, 0x12265C, 0x2FA8E0),
            D("Knurps Chips", 5, 0x6A1BA8, 0xFFD21F, 0xFF7A1A),
            D("Pixelhorn Spiele", 6, 0x4617B8, 0x18D0E8, 0xFF4FC3),
            D("Wumms Audio", 5, 0xE0187F, 0x16121A, 0xFFFFFF),
            D("Turbolino Motoröl", 2, 0x10307E, 0xF4F4F4, 0xE01A24),
        };
        public static int Gesamt => Erste + Alle.Length;
        public static Def Von(int livery) => livery >= Erste && livery < Gesamt ? Alle[livery - Erste] : null;

        /// <summary>Lackmaterial des Modells als GT/Lack (gleiche Farbe, gleicher Glanz); ohne Schaden rechnet der Shader mit der Lage im Modell.</summary>
        public static Material Lack(Material m, Bounds body)
        {
            Schmutz.Laden(); if (m.shader.name == "GT/Lack") return new Material(m);
            var k = new Material(Resources.Load<Material>("ShaderRefs/Lack")) { name = m.name };
            k.SetColor("_Color", m.GetColor("baseColorFactor"));
            k.SetFloat("_Metallic", m.HasProperty("metallicFactor") ? m.GetFloat("metallicFactor") : 0);
            k.SetFloat("_Glossiness", 1f - (m.HasProperty("roughnessFactor") ? m.GetFloat("roughnessFactor") : 0.4f));
            if (m.HasProperty("_CullMode")) k.SetFloat("_CullMode", m.GetFloat("_CullMode"));
            k.SetVector("_BodySize", body.size); k.SetVector("_BodyMin", body.min); k.SetFloat("_Heil", 1);
            return k;
        }

        public static void Anwenden(CarModel model, int livery)
        {
            var d = Von(livery); if (d == null || string.IsNullOrEmpty(model.paintMaterial)) return;
            var neu = new Dictionary<Material, Material>();
            float zh = 1e9f, zv = -1e9f; foreach (var w in model.wheelCenters) { zh = Mathf.Min(zh, w.z); zv = Mathf.Max(zv, w.z); }
            var achsen = new Vector4((zh - model.body.min.z) / model.body.size.z, (zv - model.body.min.z) / model.body.size.z);
            var bild = Resources.Load<Texture2D>("Sponsoren/s" + (livery - Erste));
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (!m || !m.name.StartsWith(model.paintMaterial)) continue;
                    if (!neu.TryGetValue(m, out var k))
                    {
                        neu[m] = k = Lack(m, model.body);
                        k.EnableKeyword("SPONSOR"); k.SetColor("_Color", d.a); k.SetColor("_Farbe2", d.b); k.SetColor("_Farbe3", d.c);
                        if (achsen.x > 0.02f && achsen.y < 0.98f && achsen.y > achsen.x) k.SetVector("_Achsen", achsen);
                        k.SetFloat("_Muster", d.muster); k.SetTexture("_Aufkleber", bild);
                    }
                    ms[i] = k; ch = true;
                }
                if (ch) r.sharedMaterials = ms;
            }
        }
    }
}
