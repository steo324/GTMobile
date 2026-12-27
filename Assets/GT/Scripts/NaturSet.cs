using UnityEngine;

namespace GT
{
    /// <summary>Netze der Baeume, Buesche und Steine (erzeugt von NaturBuild).</summary>
    public class NaturSet : ScriptableObject
    {
        [System.Serializable] public class Teil { public string art, textur; public Mesh mesh; }
        public Teil[] teile;
    }
}
