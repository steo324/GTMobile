using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Rechnet in grossen Feldern die Fahrphysik der KI-Autos gemeinsam: alle Federungsstrahlen in einem Stapel, Motor und Reifen
    /// verteilt auf die Nebenkerne. Gleiche Formeln wie einzeln (RaceCar.Schritt), laeuft nach den Fahrern und vor PhysX.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class FahrTakt : MonoBehaviour
    {
        public static bool Aus;                          // Selbsttest: Vergleich mit der Einzelrechnung
        static FahrTakt da;
        static readonly List<RaceCar> alle = new List<RaceCar>(), dran = new List<RaceCar>();
        static float schritt;
        NativeArray<RaycastCommand> strahl; NativeArray<RaycastHit> treffer;

        public static void An(RaceCar c) { if (!alle.Contains(c)) alle.Add(c); if (!da && Application.isPlaying) { da = new GameObject("FahrTakt").AddComponent<FahrTakt>(); DontDestroyOnLoad(da.gameObject); } }
        public static void Ab(RaceCar c) => alle.Remove(c);
        /// <summary>Rechnet der Stapel dieses Auto? Spieler (Simcade, Lenkkraft) und Mehrspieler-Autos rechnen einzeln.</summary>
        public static bool Macht(RaceCar c) => !Aus && da && alle.Count > 12 && c.remote == null && c.abspiel == null && !c.simcade && c.OnPhysicsStep == null;

        struct Rechnen : IJobParallelFor { public void Execute(int i) => dran[i].Rechnen(schritt, true); }

        void FixedUpdate()
        {
            dran.Clear(); foreach (var c in alle) if (Macht(c)) dran.Add(c); int n = dran.Count; if (n == 0) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); schritt = Time.fixedDeltaTime;
            if (!strahl.IsCreated || strahl.Length < n * 4) { Weg(); strahl = new NativeArray<RaycastCommand>(n * 4, Allocator.Persistent); treffer = new NativeArray<RaycastHit>(n * 4, Allocator.Persistent); }
            var art = new QueryParameters(RaceCar.RaycastMask, false, QueryTriggerInteraction.Ignore, false);
            for (int i = 0; i < n; i++) { var c = dran[i]; c.Lage(); for (int k = 0; k < 4; k++) strahl[i * 4 + k] = c.Strahl(k, art); }
            RaycastCommand.ScheduleBatch(strahl.GetSubArray(0, n * 4), treffer.GetSubArray(0, n * 4), 12, 1).Complete();
            for (int i = 0; i < n; i++) for (int k = 0; k < 4; k++) dran[i].Getroffen(k, treffer[i * 4 + k]);
            new Rechnen().Schedule(n, 4).Complete();
            for (int i = 0; i < n; i++) dran[i].Uebergeben();
            Zeiten.auto += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }
        void Weg() { if (strahl.IsCreated) strahl.Dispose(); if (treffer.IsCreated) treffer.Dispose(); }
        void OnDestroy() => Weg();
    }
}
