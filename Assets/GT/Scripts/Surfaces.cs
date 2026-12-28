using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    public enum SurfaceType { Tarmac, Kerb, Grass, Gravel, Concrete }

    public struct SurfaceProps
    {
        public string name;
        public float mu;          // Reibwert (Spitze)
        public float shape;       // Magic-Formula C: hoeher = staerkerer Abfall nach der Spitze
        public float peakSlip;    // Laengsschlupf am Maximum
        public float peakAngle;   // Schraeglauf am Maximum (tan)
        public float rolling;     // Rollwiderstand (Anteil der Radlast)
        public float roughness;   // Unebenheit in Metern (Fahrwerk + FFB)
        public float roughScale;  // Wellenlaenge der Unebenheit
        public Color dust;
        public float dustAmount;
        public bool track;        // zaehlt als Strecke (Track Limits)
    }

    /// <summary>Untergruende auf der Rennstrecke. Slicks: viel Grip auf Asphalt, wenig im Gras, Kiesbett bremst stark.</summary>
    public static class Surfaces
    {
        static SurfaceProps[] tabelle;
        public static ref readonly SurfaceProps Get(SurfaceType t)
        {
            if (tabelle == null) { tabelle = new SurfaceProps[5]; for (int i = 0; i < 5; i++) tabelle[i] = Neu((SurfaceType)i); }
            return ref tabelle[(int)t];
        }
        static SurfaceProps Neu(SurfaceType t)
        {
            switch (t)
            {
                case SurfaceType.Kerb:
                    return new SurfaceProps { name = "Curb", mu = 1.35f, shape = 1.6f, peakSlip = 0.08f, peakAngle = 0.10f, rolling = 0.015f,
                        roughness = 0.006f, roughScale = 0.35f, dust = new Color(0.5f, 0.5f, 0.5f, 0.2f), dustAmount = 0.05f, track = true };
                case SurfaceType.Grass:
                    return new SurfaceProps { name = "Wiese", mu = 0.55f, shape = 1.3f, peakSlip = 0.15f, peakAngle = 0.2f, rolling = 0.05f,
                        roughness = 0.02f, roughScale = 2f, dust = new Color(0.35f, 0.3f, 0.2f, 0.5f), dustAmount = 0.5f };
                case SurfaceType.Gravel:
                    return new SurfaceProps { name = "Kiesbett", mu = 0.6f, shape = 1.25f, peakSlip = 0.2f, peakAngle = 0.25f, rolling = 0.14f,
                        roughness = 0.03f, roughScale = 0.8f, dust = new Color(0.66f, 0.6f, 0.5f, 0.6f), dustAmount = 1.3f };
                case SurfaceType.Concrete:
                    return new SurfaceProps { name = "Beton", mu = 1.2f, shape = 1.6f, peakSlip = 0.09f, peakAngle = 0.11f, rolling = 0.015f,
                        roughness = 0.002f, roughScale = 3f, dust = new Color(0.5f, 0.5f, 0.5f, 0.2f), dustAmount = 0.05f };
                default:
                    return new SurfaceProps { name = "Asphalt", mu = 1.55f, shape = 1.6f, peakSlip = 0.08f, peakAngle = 0.10f, rolling = 0.012f,
                        roughness = 0.0012f, roughScale = 4f, dust = new Color(0.55f, 0.55f, 0.55f, 0.25f), dustAmount = 0.06f, track = true };
            }
        }

        static readonly Dictionary<int, SurfaceType> cache = new Dictionary<int, SurfaceType>();
        public static SurfaceType DefaultOffroad = SurfaceType.Grass;

        public static void ClearCache() => cache.Clear();

        public static SurfaceType Of(Collider c)
        {
            if (c == null) return DefaultOffroad;
            int id = c.GetInstanceID();
            if (cache.TryGetValue(id, out var t)) return t;
            var tag = c.GetComponent<SurfaceTag>();
            t = tag ? tag.type : DefaultOffroad;
            cache[id] = t;
            return t;
        }
    }

    public class SurfaceTag : MonoBehaviour
    {
        public SurfaceType type;
    }
}
