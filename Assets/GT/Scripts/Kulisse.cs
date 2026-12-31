using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Stimmen am Streckenrand: Publikum auf den Tribuenen und die Boxencrew (Aufnahmen). Nur Quellen in Hoerweite laufen.</summary>
    public class Kulisse : MonoBehaviour
    {
        const float Weit = 190; static AudioClip jubel, crew;
        readonly List<(AudioSource q, float laut)> alle = new List<(AudioSource, float)>(); float bis;
        public int Anzahl => alle.Count; public int Laufend { get { int n = 0; foreach (var a in alle) if (a.q.isPlaying) n++; return n; } }

        public static void Bau(Transform wurzel)
        {
            var orte = new List<Vector3>(); foreach (var p in TrackBuilder.raenge) if (!orte.Exists(o => (o - p).sqrMagnitude < 55 * 55)) orte.Add(p);
            if (orte.Count == 0 && TrackBuilder.boxen == null) return;
            if (!jubel) { jubel = Tonlager.Clip(Tonlager.G.Publikum); crew = Tonlager.Clip(Tonlager.G.Boxen); }
            var go = new GameObject("Kulisse"); go.transform.SetParent(wurzel, false); var k = go.AddComponent<Kulisse>();
            for (int i = 0; i < orte.Count; i++) k.Neu(orte[i], jubel, 0.55f, 14, 0.93f + 0.05f * (i % 4), i * 0.37f % 1);
            if (TrackBuilder.boxen is Vector3 b) k.Neu(b, crew, 0.5f, 7, 1, 0);
        }

        void Neu(Vector3 ort, AudioClip c, float laut, float nah, float ton, float ab)
        {
            var g = new GameObject(c.name); g.transform.SetParent(transform, false); g.transform.position = ort; var a = g.AddComponent<AudioSource>();
            a.playOnAwake = false; a.clip = c; a.loop = true; a.spatialBlend = 1; a.spread = 60; a.dopplerLevel = 0; a.minDistance = nah; a.maxDistance = Weit; a.rolloffMode = AudioRolloffMode.Logarithmic; a.pitch = ton; a.priority = 200; a.volume = 0; a.timeSamples = (int)(ab * (c.samples - 1)); alle.Add((a, laut));
        }

        void Update()
        {
            if (Time.unscaledTime < bis) return; bis = Time.unscaledTime + 0.1f; var cam = Camera.main; if (!cam) return; var p = cam.transform.position; float v = PlayerPrefs.GetFloat("audio.vol", 0.6f) * (CarAudio.innen ? 0.45f : 1);
            foreach (var (q, laut) in alle)
            {
                // am Rand der Hoerweite auf null, damit An- und Abschalten nicht knackt
                float d = Vector3.Distance(p, q.transform.position), r = Mathf.Clamp01((Weit - d) / 60); q.volume = v * laut * r;
                if (r > 0 && !q.isPlaying) q.Play(); else if (r <= 0 && q.isPlaying) q.Pause();
            }
        }
    }
}
