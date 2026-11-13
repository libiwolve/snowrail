using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Replaceable source of settlement and transport data; contains no scene objects.</summary>
    public abstract class PcgLayoutSource : ScriptableObject
    {
        public abstract PcgWorldLayout Read(MapData map);
    }
}
