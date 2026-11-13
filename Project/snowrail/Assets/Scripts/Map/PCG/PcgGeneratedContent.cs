using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Owns only newly generated meshes, never prefab/asset meshes. Survives editor reloads.</summary>
    public sealed class PcgGeneratedContent : MonoBehaviour
    {
        [SerializeField, HideInInspector] private List<Mesh> meshes = new List<Mesh>();

        public void Own(Mesh mesh)
        {
            mesh.hideFlags = HideFlags.DontSave;
            meshes.Add(mesh);
        }

        public void Release()
        {
            foreach (var mesh in meshes)
                if (mesh)
                {
                    if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
                }
            meshes.Clear();
        }

        /// <summary>Transfer mesh lifetime to the saved local scene, including across Play sessions.</summary>
        public void KeepInScene()
        {
            gameObject.hideFlags = HideFlags.None;
            foreach (var mesh in meshes) if (mesh) mesh.hideFlags = HideFlags.None;
            meshes.Clear();
        }

        void OnDestroy() { Release(); }
    }
}
