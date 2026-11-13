using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Binary local bake; the editor creates a real asset with the generated meshes as sub-assets.</summary>
    [PreferBinarySerialization]
    public sealed class PcgLocalMeshCache : ScriptableObject
    {
        public Mesh[] meshes;
    }
}
