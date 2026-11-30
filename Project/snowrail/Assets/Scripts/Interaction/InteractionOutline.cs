using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Interaction
{
    /// <summary>沿用 FYP：追加／替換／移除描邊材質，不實例化原材質。</summary>
    internal sealed class InteractionOutline
    {
        readonly Dictionary<Renderer, Material> desired = new Dictionary<Renderer, Material>();
        readonly Dictionary<Renderer, Material> applied = new Dictionary<Renderer, Material>();
        readonly List<Renderer> remove = new List<Renderer>();
        readonly HashSet<InteractableBase> visited = new HashSet<InteractableBase>();
        readonly List<Material> materials = new List<Material>();
        Collider[] nearby = new Collider[64];
        IInteractable lastTarget;
        float nextRefresh;

        public void Tick(PlayerInteractor player)
        {
            if (!player.inputEnabled || !player.showOutlines)
            {
                Clear();
                return;
            }
            if (ReferenceEquals(lastTarget, player.Current) && Time.unscaledTime < nextRefresh) return;
            lastTarget = player.Current;
            nextRefresh = Time.unscaledTime + 0.15f;
            desired.Clear();
            visited.Clear();

            if (player.nearbyOutlineMaterial != null && player.nearbyOutlineDistance > 0f)
            {
                QueryTriggerInteraction triggers = player.ignoreTriggers
                    ? QueryTriggerInteraction.Ignore : QueryTriggerInteraction.Collide;
                int count;
                // 密集車廂可能有大量非互動碰撞體：滿了就擴大，不能靜默漏掉物件。
                while (true)
                {
                    count = Physics.OverlapSphereNonAlloc(player.transform.position,
                        player.nearbyOutlineDistance, nearby, player.mask, triggers);
                    if (count < nearby.Length) break;
                    System.Array.Resize(ref nearby, nearby.Length * 2);
                }
                for (int i = 0; i < count; i++)
                {
                    Collider collider = nearby[i];
                    if (player.requireInteractableTag && !player.fallbackToInterface
                        && collider.tag != PlayerInteractor.InteractableTag) continue;
                    InteractableBase item = collider.GetComponent<InteractableBase>();
                    if (item == null && player.lookAtAncestors)
                        item = collider.GetComponentInParent<InteractableBase>();
                    if (item == null || item.HasInteracted || !visited.Add(item)) continue;
                    Add(item, player.nearbyOutlineMaterial);
                }
            }

            // 瞄準優先；互動過也仍可瞄準描邊。
            MonoBehaviour focused = player.Current as MonoBehaviour;
            if (focused != null && player.focusedOutlineMaterial != null)
                Add(focused, player.focusedOutlineMaterial);
            Apply();
        }

        void Add(MonoBehaviour item, Material material)
        {
            if (!item.isActiveAndEnabled) return;
            IInteractable interactable = item as IInteractable;
            if (interactable == null || interactable.IsNotShowOutline()) return;
            InteractableBase baseItem = item as InteractableBase;
            Renderer[] renderers = baseItem != null && baseItem.outlineRenderers != null
                && baseItem.outlineRenderers.Length > 0
                ? baseItem.outlineRenderers : item.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                // 自動搜尋不能把另一個互動物件的模型一起描邊；手動指定時則以設定為準。
                if ((baseItem == null || baseItem.outlineRenderers == null || baseItem.outlineRenderers.Length == 0)
                    && baseItem != null && renderer.GetComponentInParent<InteractableBase>() != baseItem) continue;
                desired[renderer] = material;
            }
        }

        void Apply()
        {
            remove.Clear();
            foreach (var pair in applied)
            {
                Material wanted;
                if (!desired.TryGetValue(pair.Key, out wanted) || wanted != pair.Value)
                {
                    RemoveMaterial(pair.Key, pair.Value);
                    remove.Add(pair.Key);
                }
            }
            for (int i = 0; i < remove.Count; i++) applied.Remove(remove[i]);
            foreach (var pair in desired)
            {
                if (applied.ContainsKey(pair.Key)) continue;
                materials.Clear();
                pair.Key.GetSharedMaterials(materials);
                // 已手動放入的材質不接管、不移除。
                if (materials.Contains(pair.Value)) continue;
                materials.Add(pair.Value);
                pair.Key.SetSharedMaterials(materials);
                applied.Add(pair.Key, pair.Value);
            }
        }

        void RemoveMaterial(Renderer renderer, Material outline)
        {
            if (renderer == null) return;
            materials.Clear();
            renderer.GetSharedMaterials(materials);
            // 只刪本系統追加的最後一個相符材質，保留原有與其他系統後來改的材質。
            int index = materials.LastIndexOf(outline);
            if (index < 0) return;
            materials.RemoveAt(index);
            renderer.SetSharedMaterials(materials);
        }

        public void Clear()
        {
            foreach (var pair in applied) RemoveMaterial(pair.Key, pair.Value);
            applied.Clear();
            desired.Clear();
            lastTarget = null;
            nextRefresh = 0f;
        }
    }
}
