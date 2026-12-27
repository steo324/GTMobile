using UnityEngine;

namespace GT
{
    /// <summary>Verweise auf die Texturen in Assets/GT/Natur (liegen ausserhalb von Resources).</summary>
    public class PflanzenBilder : ScriptableObject
    {
        public Texture2D[] bilder;
        public Texture2D Get(string n) { foreach (var b in bilder) if (b && b.name == n) return b; return null; }
    }
}
