using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Own only this visual child. Car roots and Bogie_F/Bogie_R remain owned by the mover.
    public sealed class AtlasCarVisual : MonoBehaviour
    {
        public Transform visualRoot;
        public void Apply(SandboxCarAppearance appearance)
        {
            if(appearance==null||!appearance.prefab)return;
            if(visualRoot){visualRoot.gameObject.SetActive(false);if(Application.isPlaying)Destroy(visualRoot.gameObject);else DestroyImmediate(visualRoot.gameObject);}
            foreach(string name in new[]{"Body","覆雪车顶"}){
                var placeholder=transform.Find(name);if(placeholder)placeholder.gameObject.SetActive(false);
            }
            visualRoot=Instantiate(appearance.prefab,transform,false).transform;
            visualRoot.name="Visual · "+appearance.prefab.name;
            visualRoot.localPosition=appearance.offset;
            visualRoot.localRotation=Quaternion.Euler(appearance.rotation);
            visualRoot.localScale=appearance.scale;
        }
    }
}
