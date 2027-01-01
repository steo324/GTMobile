using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Autos werden beim Fahren dreckig und bekommen Steinschlag: Staub unten und hinten, Abplatzer vorn und an Kanten. Wo genau, wissen die Masken am Modell
    /// (MaskenBau) und der Shader GT/Lack. Am Start, nach einer Reparatur und im Menue sind alle sauber.
    /// </summary>
    public class Schmutz : MonoBehaviour
    {
        public RaceCar car; public float staub, schlag;
        readonly List<Material> lack = new List<Material>(); readonly List<Renderer> raeder = new List<Renderer>(); MaterialPropertyBlock mpb; float naechstes, gezeigtS = -1, gezeigtK = -1;
        static readonly int StaubId = Shader.PropertyToID("_Schmutz"), SchlagId = Shader.PropertyToID("_Steinschlag"); static bool geladen;

        /// <summary>Materialbilder einmal fuer alle Shader bereitstellen.</summary>
        public static void Laden()
        {
            if (geladen) return; var a = Resources.Load<Texture2D>("Material/Abnutzung"); var s = Resources.Load<Texture2D>("Material/Stoffe"); if (!a || !s) { Debug.LogError("Materialbilder fehlen"); return; }
            geladen = true; Shader.SetGlobalTexture("_GTAbnutzung", a); Shader.SetGlobalTexture("_GTStoffe", s);
        }

        /// <summary>Zuwachs fuer dt Sekunden: auf Asphalt langsam (nach etwa 40 km gut staubig), neben der Strecke schnell; der Lack scheint immer durch.</summary>
        public static void Wachse(ref float staub, ref float schlag, float tempo, float gelaende, float dt)
        {
            float weg = tempo * dt; staub += (1 - staub) * (weg * 0.000025f + Mathf.Min(weg, 40 * dt) * gelaende * 0.0035f); schlag += (1 - schlag) * weg * (0.000010f + 0.00025f * gelaende) * Mathf.InverseLerp(15, 60, tempo);
        }

        void Update()
        {
            if (!car || !car.rb || Time.time < naechstes) return; float dt = 0.25f; naechstes = Time.time + dt + Random.value * 0.05f;
            float g = 0; foreach (var w in car.wheels) if (w.grounded && (w.surface == SurfaceType.Grass || w.surface == SurfaceType.Gravel)) g += w.surface == SurfaceType.Gravel ? 0.35f : 0.2f;
            Wachse(ref staub, ref schlag, car.rb.linearVelocity.magnitude, Mathf.Min(1, g), dt);
            if (Mathf.Abs(staub - gezeigtS) > 0.01f || Mathf.Abs(schlag - gezeigtK) > 0.01f) Zeige();
        }

        public void Sauber() { staub = schlag = 0; Zeige(); }

        public void Zeige()
        {
            gezeigtS = staub; gezeigtK = schlag; lack.Clear(); raeder.Clear();      // Materialien neu suchen: nach dem ersten Treffer hat das Auto andere
            foreach (var r in GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m) { if (m.shader.name == "GT/Lack") { if (!lack.Contains(m)) lack.Add(m); } else if (m.shader.name == "GT/Teile" && !raeder.Contains(r)) raeder.Add(r); }
            foreach (var m in lack) Setze(m, staub, schlag);
            mpb ??= new MaterialPropertyBlock(); foreach (var r in raeder) { r.GetPropertyBlock(mpb); mpb.SetFloat(StaubId, staub); r.SetPropertyBlock(mpb); }
        }
        public static void Setze(Material m, float staub, float schlag) { m.SetFloat(StaubId, staub); m.SetFloat(SchlagId, schlag); }
    }
}
