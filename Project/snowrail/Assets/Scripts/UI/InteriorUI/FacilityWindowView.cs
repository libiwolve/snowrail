using UnityEngine;
using Snowrail.Core;

namespace Snowrail.UI
{
    /// <summary>设施窗口基类。具体内容后续继承。</summary>
    public abstract class FacilityWindowView : MonoBehaviour
    {
        public abstract void Bind(FacilityState state, IFacilitySystem facilities);
        public virtual void Close() => gameObject.SetActive(false);
    }
}
