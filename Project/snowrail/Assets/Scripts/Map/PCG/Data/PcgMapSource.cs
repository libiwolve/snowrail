using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Replaceable logical map input. Rendering and layout remain separate consumers.</summary>
    public abstract class PcgMapSource : ScriptableObject
    {
        public abstract MapData Load();
        public abstract string Revision { get; }
        public virtual Vector3 RootOffset => Vector3.zero;
    }
}
