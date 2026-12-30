#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GT
{
    /// <summary>
    /// Update am PC: das gepruefte Paket neben dem Spiel entpacken, die neue GTRennen.exe unsichtbar starten, das Spiel beenden. Die neue Fassung wartet auf das
    /// Ende der alten, kopiert sich an deren Stelle und startet sie. Ohne Skripte oder Fremdprogramme.
    /// </summary>
    public partial class GameUpdater
    {
        const string Neu = "update_neu", Exe = "GTRennen.exe", Meldung = "update_fehler.txt";
        static string Ordner => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public void Install() { if (step != Step.Installiert) StartCoroutine(InstallRun(FilePath)); }
        public void OpenPermission() { }

        public IEnumerator InstallRun(string zip)
        {
            step = Step.Installiert; string ziel = Ordner, neu = Path.Combine(ziel, Neu);
            var t = Task.Run(() =>
            {
                Weg(neu); Directory.CreateDirectory(neu); ZipFile.ExtractToDirectory(zip, neu);      // lehnt Pfade ausserhalb des Ordners selbst ab
                if (!File.Exists(Path.Combine(neu, Exe)) || !Directory.Exists(Path.Combine(neu, "GTRennen_Data"))) throw new InvalidDataException("Paket unvollstaendig");
            });
            while (!t.IsCompleted) yield return null;
            if (t.IsFaulted)
            {
                var e = t.Exception.GetBaseException(); Debug.LogWarning("Update: " + e); try { Weg(neu); } catch (Exception) { }
                Fail(e is UnauthorizedAccessException ? "Der Spielordner ist schreibgeschützt. Verschiebe das Spiel z. B. auf den Desktop oder lade die neue Version im Browser." : e is InvalidDataException ? "Das Paket ist beschädigt. Bitte noch einmal laden." : "Entpacken ging nicht. Reicht der freie Speicher (etwa 1,5 GB)?"); yield break;
            }
            try
            {
                Process.Start(new ProcessStartInfo { FileName = Path.Combine(neu, Exe), WorkingDirectory = neu, UseShellExecute = false, Arguments = $"-batchmode -nographics -einspielen {Process.GetCurrentProcess().Id} -nolog {startArgumente}" });
            }
            catch (Exception e) { Debug.LogException(e); Fail("Die Installation konnte nicht starten."); yield break; }
            PlayerPrefs.Save(); Application.Quit();
        }

        static void Weg(string d) { if (Directory.Exists(d)) Directory.Delete(d, true); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start0()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-einspielen");
            if (i >= 0) { Einspielen(a, i); Process.GetCurrentProcess().Kill(); return; }
            // nach einem Update aufraeumen, sobald der Helfer beendet ist
            string neu = Path.Combine(Ordner, Neu); if (Directory.Exists(neu)) Task.Run(() => { for (int k = 0; k < 20; k++) { Thread.Sleep(1000); try { Weg(neu); return; } catch (Exception) { } } });
        }

        static void Einspielen(string[] a, int i)
        {
            // laeuft in <Spiel>/update_neu; nur dieser Aufbau wird akzeptiert
            string von = Ordner, ziel = Path.GetFullPath(Path.Combine(von, "..")); if (Path.GetFileName(von) != Neu || !File.Exists(Path.Combine(ziel, Exe))) return;
            string alt = Path.Combine(von, "vorher");
            try
            {
                if (i + 1 < a.Length && int.TryParse(a[i + 1], out int pid)) try { using var p = Process.GetProcessById(pid); p.WaitForExit(30000); } catch (ArgumentException) { }
                var teile = new System.Collections.Generic.List<string>(); foreach (var f in Directory.GetFiles(von, "*", SearchOption.AllDirectories)) { string r = f.Substring(von.Length + 1); teile.Add(r); }
                // erst alles Alte beiseite legen (Umbenennen, schnell), dann das Neue an seine Stelle; bei einem Fehler zurueck
                var weg = new System.Collections.Generic.List<string>(); var da = new System.Collections.Generic.List<string>();
                try
                {
                    foreach (var r in teile) { string z = Path.Combine(ziel, r); if (!File.Exists(z)) continue; string s = Path.Combine(alt, r); Directory.CreateDirectory(Path.GetDirectoryName(s)); Versuch(() => File.Move(z, s)); weg.Add(r); }
                    foreach (var r in teile) { string z = Path.Combine(ziel, r); Directory.CreateDirectory(Path.GetDirectoryName(z)); da.Add(r); Versuch(() => File.Copy(Path.Combine(von, r), z, true)); }
                }
                catch (Exception)
                {
                    foreach (var r in da) try { File.Delete(Path.Combine(ziel, r)); } catch (Exception) { }
                    foreach (var r in weg) Versuch(() => File.Move(Path.Combine(alt, r), Path.Combine(ziel, r))); throw;
                }
                try { File.Delete(Path.Combine(ziel, Meldung)); } catch (Exception) { }
            }
            catch (Exception e) { Debug.LogException(e); try { File.WriteAllText(Path.Combine(ziel, Meldung), e.Message); } catch (Exception) { } }
            var rest = new System.Text.StringBuilder(); int k = Array.IndexOf(a, "-danach"); for (k++; k > 0 && k < a.Length; k++) rest.Append(a[k]).Append(' ');
            Process.Start(new ProcessStartInfo { FileName = Path.Combine(ziel, Exe), WorkingDirectory = ziel, UseShellExecute = false, Arguments = rest.ToString() });
        }
        /// <summary>Virenscanner halten frische Dateien gern kurz fest: bis zu 10 s lang neu versuchen.</summary>
        static void Versuch(Action a) { for (int k = 0; ; k++) try { a(); return; } catch (Exception e) when (k < 40 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(250); } }

        /// <summary>Beim Start: ist das letzte Update gescheitert?</summary>
        public void LetzterFehler() { string f = Path.Combine(Ordner, Meldung); try { if (!File.Exists(f)) return; File.Delete(f); Fail("Das letzte Update ging nicht, die alte Version läuft weiter. Lade die neue im Browser."); } catch (Exception) { } }
    }
}
#endif
