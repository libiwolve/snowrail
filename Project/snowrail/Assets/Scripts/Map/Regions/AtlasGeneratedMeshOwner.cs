using UnityEngine;
namespace Snowrail.Map.Regions
{
    public sealed class AtlasGeneratedMeshOwner : MonoBehaviour
    {
        public bool transient=true;
        void OnDestroy(){if(transient){var f=GetComponent<MeshFilter>();if(f&&f.sharedMesh)Destroy(f.sharedMesh);}}
    }
}
