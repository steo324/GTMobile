using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Erzeugt Rennwagen aus dem aufbereiteten Modell (Resources/Cars/&lt;id&gt;) mit Physik; Ersatz: Grundkoerper-Auto.</summary>
    public static class CarSpawner
    {

        public static int LiveryCount(string id)
        {
            var p = Resources.Load<GameObject>("Cars/" + id);
            var m = p ? p.GetComponent<CarModel>() : null;
            return m ? m.LiveryCount : 1;
        }

        /// <summary>Lackierung eines KI-Gegners: Rennklassen fahren mit Sponsoren, Strassenautos nur jedes dritte.</summary>
        public static int KiLivery(string id, int spieler, int ai)
        {
            string c = CarSpecs.Get(id).cls;
            if (c == "strasse" || c == "muscle" || c == "sport" ? ai % 3 == 1 : true)
            {
                int n = Sponsoren.Alle.Length, eigen = spieler - Sponsoren.Erste, s = (ai * 3 + 1) % n;     // 3 teilt 10 nicht: erst nach 10 Gegnern doppelt
                return Sponsoren.Erste + (s == eigen ? (9 * 3 + 1) % n : s);
            }
            return (spieler + 1 + ai) % 12;
        }

        /// <summary>Farbe fuer Minimap/Tabelle je Lackierung (grob passend zur Farbverschiebung).</summary>
        public static Color LiveryColor(string id, int livery)
        {
            if (Sponsoren.Von(livery) is Sponsoren.Def d) return d.a;
            if (livery % 12 == 0) return CarSpecs.Get(id).color;   // Werkslackierung
            float[] hues = { 0.40f, 0.58f, 0.0f, 0.08f, 0.13f, 0.75f, 0.52f, 0.92f, 0.66f, 0.30f, 0.02f, 0.47f };
            return Color.HSVToRGB(hues[((livery % hues.Length) + hues.Length) % hues.Length], 0.8f, 0.95f);
        }

        /// <summary>Nur die Optik (Fahrzeugauswahl), ohne Physik.</summary>
        public static GameObject BuildVisual(string id, int livery, Transform parent, Lackwahl lack = default)
        {
            var prefab = Resources.Load<GameObject>("Cars/" + id);
            if (!prefab) return null;
            var g = Object.Instantiate(prefab, parent, false);
            Paint(g.GetComponent<CarModel>(), id, livery); Klarlack.An(g.GetComponent<CarModel>()); lack.Auf(g.GetComponent<CarModel>());
            foreach (var tr in g.GetComponentsInChildren<Transform>()) tr.gameObject.layer = 2;
            return g;
        }

        static void Paint(CarModel m, string id, int livery)
        {
            if (Sponsoren.Von(livery) != null) { Sponsoren.Anwenden(m, livery); return; }
            // Werkslackierung: die eigenen Modelle teilen sich ein Lackmaterial namens "Lack"
            if (livery % 12 == 0 && m.paintMaterial == "Lack") m.SetPaint(CarSpecs.Get(id).color);
            else m.SetLivery(livery);
        }

        /// <summary>slim: vereinfachtes Modell fuer Gegner, falls vorhanden (&lt;id&gt;_KI).</summary>
        public static RaceCar Build(string id, int livery, string name, bool slim = false, Lackwahl lack = default)
        {
            var prefab = slim ? Resources.Load<GameObject>("Cars/" + id + "_KI") : null;
            if (!prefab) prefab = Resources.Load<GameObject>("Cars/" + id);
            RaceCar car;
            if (prefab && prefab.GetComponent<CarModel>()) car = FromModel(prefab, id, livery, lack);
            else { Debug.LogError("Auto-Modell fehlt: " + id); car = Fallback(LiveryColor(id, livery)); }
            car.gameObject.name = name;
            foreach (var tr in car.GetComponentsInChildren<Transform>()) tr.gameObject.layer = 2;   // Ignore Raycast
            return car;
        }

        static RaceCar FromModel(GameObject prefab, string id, int livery, Lackwahl lack)
        {
            var root = new GameObject("Auto");
            root.layer = 2;
            root.AddComponent<Rigidbody>();
            var inst = Object.Instantiate(prefab, root.transform, false);
            inst.name = "Optik";
            var model = inst.GetComponent<CarModel>();
            Paint(model, id, livery); Klarlack.An(model); lack.Auf(model);
            var car = root.AddComponent<RaceCar>();
            car.ApplyModel(model);
            car.ApplySpec(CarSpecs.Get(id), model);

            var b = model.body;
            float bottom = Mathf.Max(b.min.y, 0.12f), top = b.max.y;
            float split = bottom + (top - bottom) * 0.55f;
            var pm = new PhysicsMaterial("Karosserie") { dynamicFriction = 0.25f, staticFriction = 0.3f, bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(b.center.x, (bottom + split) * 0.5f, b.center.z);
            col.size = new Vector3(b.size.x * 0.96f, split - bottom, b.size.z * 0.97f);
            var roof = root.AddComponent<BoxCollider>();
            roof.center = new Vector3(b.center.x, (split + top) * 0.5f, b.center.z - b.size.z * 0.05f);
            roof.size = new Vector3(b.size.x * 0.7f, top - split, b.size.z * 0.45f);
            col.sharedMaterial = pm; roof.sharedMaterial = pm;
            car.damage = root.AddComponent<CarDamage>();
            car.damage.Init(car, model, col, roof); car.damage.schmutz = root.AddComponent<Schmutz>(); car.damage.schmutz.car = car;
            car.damage.lichter = Lichter.An(car, id);

            for (int i = 0; i < 4; i++)
            {
                car.wheels[i].visual = model.wheels[i];
                car.wheels[i].knuckle = model.knuckles[i];
            }
            Bremsen.An(car, model);
            if (model.steeringWheel) model.steeringWheel.gameObject.AddComponent<SteeringWheelVisual>().axis = model.steerAxis;
            return car;
        }

        static RaceCar Fallback(Color paint)
        {
            var root = new GameObject("Auto");
            root.layer = 2;
            root.AddComponent<Rigidbody>();
            var body = Mats.Paint(paint, 0.75f, 0.2f);
            var dark = Mats.Paint(new Color(0.08f, 0.08f, 0.09f), 0.3f);
            var glass = Mats.Paint(new Color(0.12f, 0.16f, 0.2f), 0.95f);
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.55f, 0); col.size = new Vector3(1.95f, 0.6f, 4.5f);
            var vis = new GameObject("Optik").transform; vis.SetParent(root.transform, false);
            Box(vis, new Vector3(0, 0.55f, 0), new Vector3(1.95f, 0.5f, 4.5f), body);
            Box(vis, new Vector3(0, 0.98f, -0.3f), new Vector3(1.4f, 0.4f, 1.8f), glass);
            Box(vis, new Vector3(0, 1.15f, -2.05f), new Vector3(1.9f, 0.06f, 0.4f), dark);
            var car = root.AddComponent<RaceCar>();
            var tyre = Mats.Paint(new Color(0.06f, 0.06f, 0.06f), 0.15f);
            foreach (var w in car.wheels)
            {
                var wt = new GameObject("Rad").transform; wt.SetParent(root.transform, false);
                var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(t.GetComponent<Collider>());
                t.transform.SetParent(wt, false);
                t.transform.localRotation = Quaternion.Euler(0, 0, 90);
                t.transform.localScale = new Vector3(car.wheelRadius * 2, 0.15f, car.wheelRadius * 2);
                t.GetComponent<Renderer>().sharedMaterial = tyre;
                w.visual = wt;
            }
            return car;
        }

        static void Box(Transform p, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        public static string Credits()
        {
            if (credits != null) return credits;
            var sb = new System.Text.StringBuilder();
            string many = "";   // Autos mit gleichem Urheber und gleicher Lizenz zusammenfassen: "Titel" von ...
            foreach (var s in CarSpecs.All)
            {
                var p = Resources.Load<GameObject>("Cars/" + s.id);
                var m = p ? p.GetComponent<CarModel>() : null;
                if (!m) continue;
                int cut = m.credit.IndexOf(ZhabCredit);
                if (cut > 0) many += (many == "" ? "" : ", ") + s.name + " (" + m.credit.Substring(0, cut).Trim() + ")";
                else sb.Append($"\n\n• {s.name}: {m.credit}");
            }
            return credits = "\n• " + many + ": Modelle" + ZhabCredit + " (sketchfab.com/DanielZhabotinsky), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), verändert" + sb;
        }
        const string ZhabCredit = " von Daniel Zhabotinsky";
        static string credits;
    }

    /// <summary>Dreht das Lenkrad im Cockpit mit dem Lenkeinschlag.</summary>
    public class SteeringWheelVisual : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        Quaternion baseRot;
        RaceCar car;
        void Start() { baseRot = transform.localRotation; car = GetComponentInParent<RaceCar>(); if (axis.z < 0) axis = -axis; }   // Achse nach vorn: negativer Winkel = im Uhrzeigersinn aus Fahrersicht
        void LateUpdate()
        {
            if (!car) return;
            transform.localRotation = Quaternion.AngleAxis(-car.LenkGrad, axis) * baseRot;
        }
    }
}
