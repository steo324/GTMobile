using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Selbst angemischter Lack: Lackart, drei Regler (Glanz, Metallic, Perleffekt) und zwei freie Farben. Gilt zusaetzlich zur Lackierung,
    /// also auch fuer Sponsoren-Autos. Art 0 und keine eigene Farbe = Lack wie bisher. Den Rest rechnet Shader GT/Lack (Schluesselwort LACKART).
    /// </summary>
    public struct Lackwahl
    {
        public byte art, glanz, metall, perl; public bool eigen; public Color32 farbe, perlfarbe;

        public class Art { public string name; public byte glanz, metall, perl; public float ton; }      // ton: Verschiebung der Perlfarbe im Farbkreis
        static Art A(string n, byte g, byte m, byte p, float t) => new Art { name = n, glanz = g, metall = m, perl = p, ton = t };
        public const int Candy = 5, Chrom = 8, Carbon = 9;
        public static readonly Art[] Arten =
        {
            A("Original", 100, 0, 0, 0), A("Glanz", 100, 0, 0, 0.1f), A("Metallic", 92, 75, 0, 0.1f), A("Perleffekt", 95, 25, 60, 0.13f), A("Flip-Flop", 95, 35, 100, 0.38f),
            A("Candy", 100, 45, 0, 0.1f), A("Seidenmatt", 45, 0, 0, 0.1f), A("Matt", 0, 0, 0, 0.1f), A("Chrom", 100, 0, 0, 0.3f), A("Carbon", 90, 0, 0, 0.3f),
        };

        public bool Leer => art == 0 && !eigen;

        /// <summary>Lackart waehlen: stellt die Regler auf ihre Grundwerte und sucht zur Farbe eine passende Perlfarbe.</summary>
        public void Waehle(int a, Color grund)
        {
            var v = Arten[a]; art = (byte)a; glanz = v.glanz; metall = v.metall; perl = v.perl;
            Color.RGBToHSV(eigen ? (Color)farbe : grund, out var h, out var s, out var w);
            perlfarbe = Color.HSVToRGB(s < 0.12f ? 0.55f + v.ton : Mathf.Repeat(h + v.ton, 1), Mathf.Max(0.55f, s * 0.9f), Mathf.Max(0.75f, w));
        }

        // ---------- Speichern und Uebertragen ----------
        static string Hex(Color32 c) => $"{c.r:x2}{c.g:x2}{c.b:x2}";
        static Color32 Farbe(string s, int i) => new Color32(B(s, i), B(s, i + 2), B(s, i + 4), 255);
        static byte B(string s, int i) => byte.Parse(s.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        public override string ToString() => Leer ? "" : $"{art:x2}{glanz:x2}{metall:x2}{perl:x2}{(eigen ? 1 : 0):x2}{Hex(farbe)}{Hex(perlfarbe)}";
        public static Lackwahl Lies(string s)
        {
            if (s == null || s.Length != 22) return default;
            foreach (char c in s) if (!System.Uri.IsHexDigit(c)) return default;
            return new Lackwahl { art = B(s, 0), glanz = B(s, 2), metall = B(s, 4), perl = B(s, 6), eigen = B(s, 8) != 0, farbe = Farbe(s, 10), perlfarbe = Farbe(s, 16) }.Gueltig();
        }
        Lackwahl Gueltig()
        {
            if (art >= Arten.Length) return default;
            glanz = System.Math.Min(glanz, (byte)100); metall = System.Math.Min(metall, (byte)100); perl = System.Math.Min(perl, (byte)100); return Leer ? default : this;
        }
        public void Schreib(System.IO.BinaryWriter w)
        {
            w.Write(art); w.Write(glanz); w.Write(metall); w.Write(perl); w.Write(eigen);
            w.Write(farbe.r); w.Write(farbe.g); w.Write(farbe.b); w.Write(perlfarbe.r); w.Write(perlfarbe.g); w.Write(perlfarbe.b);
        }
        public static Lackwahl Lies(System.IO.BinaryReader r) => new Lackwahl
        {
            art = r.ReadByte(), glanz = r.ReadByte(), metall = r.ReadByte(), perl = r.ReadByte(), eigen = r.ReadBoolean(),
            farbe = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255), perlfarbe = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255),
        }.Gueltig();
        public bool Gleich(Lackwahl o) => ToString() == o.ToString();

        // ---------- Aufs Auto ----------
        /// <summary>Merkt sich den Lack ab Werk, damit die Vorschau beim Schieben der Regler nur die Werte aendert.</summary>
        class Werk : MonoBehaviour { public readonly List<(Material m, Color c, float metall, float glanz)> l = new List<(Material, Color, float, float)>(); }

        /// <summary>Nach Klarlack.An aufrufen. Liefert die Zahl der lackierten Materialien.</summary>
        public int Auf(CarModel model)
        {
            if (!model) return 0; var w = model.GetComponent<Werk>();
            if (!w)
            {
                if (Leer) return 0; w = model.gameObject.AddComponent<Werk>(); var da = new HashSet<Material>();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials)
                    if (m && m.shader.name == "GT/Lack" && !string.IsNullOrEmpty(model.paintMaterial) && m.name.StartsWith(model.paintMaterial) && da.Add(m)) w.l.Add((m, m.GetColor("_Color"), m.GetFloat("_Metallic"), m.GetFloat("_Glossiness")));
            }
            float g = glanz / 100f, me = metall / 100f, pe = perl / 100f; bool chrom = art == Chrom, carbon = art == Carbon, candy = art == Candy;
            foreach (var (m, c, metall0, glanz0) in w.l)
            {
                m.SetColor("_Color", eigen ? (Color)farbe : c);
                if (art == 0) { m.DisableKeyword("LACKART"); m.SetFloat("_Metallic", metall0); m.SetFloat("_Glossiness", glanz0); continue; }
                m.EnableKeyword("LACKART");
                m.SetFloat("_Metallic", chrom ? 1 : candy ? 0.55f : carbon ? 0.25f : 0.55f * me);
                m.SetFloat("_Glossiness", Mathf.Lerp(0.22f, chrom ? 0.8f : 0.72f, g) * Mathf.Lerp(1, 0.85f, me));
                m.SetFloat("_Metall", me); m.SetFloat("_Perl", pe); m.SetColor("_PerlFarbe", perlfarbe);
                m.SetFloat("_KlarS", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(chrom ? -0.6f : 0.12f, 0.85f, g))); m.SetFloat("_KlarRau", Mathf.Clamp01(1 - g) * 0.8f);
                m.SetFloat("_KlarF0", chrom ? 0.85f : candy ? 0.30f : 0.24f); m.SetFloat("_Chrom", chrom ? 1 : 0); m.SetFloat("_Tief", candy ? 1 : 0); m.SetFloat("_Carbon", carbon ? 1 : 0);
            }
            return w.l.Count;
        }
    }
}
