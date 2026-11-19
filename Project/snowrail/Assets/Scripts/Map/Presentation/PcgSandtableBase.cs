using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Decorative support only. No collider, map transform, event region or exploration cells.</summary>
    public sealed class PcgSandtableBase : MonoBehaviour
    {
        public PcgSandtableBaseProfile profile;
        public Bounds WorldBounds;
        public bool Visible=>profile&&profile.show&&gameObject.activeInHierarchy;
        void Awake()
        {
            if(!profile){Debug.LogError("沙盘托板缺少配置。",this);gameObject.SetActive(false);return;}
            try{profile.Validate();gameObject.SetActive(profile.show);}
            catch(System.Exception e){Debug.LogError(e.Message,this);gameObject.SetActive(false);}
        }
    }
}
