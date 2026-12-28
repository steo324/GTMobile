using UnityEngine;

namespace GT
{
    /// <summary>Totalschaden im Rennen: KI-Autos fallen aus und werden geborgen, der Spieler braucht RESET (Schaden "Hart": das Rennen ist vorbei).</summary>
    public partial class RaceGame
    {
        void SchadenAn(Racer r)
        {
            var d = r.car.damage; if (!d || r.remote) return;
            d.player |= r.player;
            d.OnKaputt = g =>
            {
                if (selfTest && !testDrive) L($"      Totalschaden {r.name}: {g}, {r.car.speedKmh:0} km/h");
                if (!r.player) { if (!r.ai.aus) r.ai.Ausfall("Totalschaden: " + g); return; }
                if (testDrive) return;
                bool raus = CarDamage.Level == 3 && mode == 0 && state == State.Racing && !r.finished && !autopilot;
                Msg("TOTALSCHADEN – " + g + (raus ? "\nDein Rennen ist vorbei" : "\nRESET bringt ein repariertes Auto"), 6f);
                if (raus) { r.finishTime = -1; state = State.Finished; resultsTimer = -2f; UpdateOrder(); }
            };
        }

        float bergeZeit; public int geborgen;
        /// <summary>Liegengebliebene Autos nach einer Weile an den Streckenrand stellen, sobald der Spieler nicht in der Naehe ist.</summary>
        void Bergen()
        {
            if (Time.time < bergeZeit && bergeZeit - Time.time < 2 || frei) return; bergeZeit = Time.time + 1;
            foreach (var r in racers)
            {
                if (r.player || r.remote || !r.car || !r.ai || !r.ai.aus) { r.liegt = 0; continue; }
                if (r.car.rb.linearVelocity.sqrMagnitude > 1f || Mathf.Abs(track.Lateral(r.car.transform.position, r.idx)) > track.halfWidth + 2f) { r.liegt = 0; continue; }
                if (++r.liegt < 10 || (r.car.transform.position - me.car.transform.position).sqrMagnitude < 70 * 70) continue;
                int i = r.idx, s = track.wall[0][i] > track.wall[1][i] ? 0 : 1; float quer = (s == 0 ? -1 : 1) * Mathf.Min(track.wall[s][i] - 1.6f, track.halfWidth + 5.5f);
                if (track.wall[s][i] < track.halfWidth + 3f) continue;                                   // kein Platz neben der Strecke
                var p = track.center[i] + track.right[i] * quer + Vector3.up * 8; if (!Physics.Raycast(p, Vector3.down, out var h, 30, ~(1 << 2))) continue;
                bool platz = true; foreach (var o in racers) if (o != r && o.car && (o.car.transform.position - h.point).sqrMagnitude < 36) platz = false; if (!platz) continue;
                var vor = Vector3.ProjectOnPlane(track.center[track.Wrap(i + 1)] - track.center[i], h.normal); var q = Quaternion.LookRotation(vor, h.normal); var rb = r.car.rb;
                rb.position = h.point + h.normal * 0.35f; rb.rotation = q; r.car.transform.SetPositionAndRotation(rb.position, q); rb.linearVelocity = rb.angularVelocity = Vector3.zero; r.liegt = 0; geborgen++;
            }
        }
    }
}
