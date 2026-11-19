using UnityEngine;
namespace Snowrail.Map.Regions
{
    public sealed class AtlasGeneratedMeshOwner : MonoBehaviour
    {
        public bool transient=true;
        public void Release(){if(!transient)return;transient=false;var f=GetComponent<MeshFilter>();if(!f||!f.sharedMesh)return;
#if UNITY_EDITOR
            if(UnityEditor.EditorUtility.IsPersistent(f.sharedMesh))return;
#endif
            if(Application.isPlaying)Destroy(f.sharedMesh);else DestroyImmediate(f.sharedMesh);
        }
        void OnDestroy()=>Release();
    }
}
