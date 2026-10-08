using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class CamSelect : MonoBehaviour
{
    Ray ray;
    public HexTile target;
    private void Update()
    {
        RaycastHit hit;
        ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        Debug.DrawRay(ray.origin, ray.direction * 1000, Color.red);

        // Re-pick every frame: a miss or a non-tile hit clears the selection instead of keeping the old
        // one, so a later click can never fall back onto a tile the cursor only passed over earlier.
        target = null;
        if (Physics.Raycast(ray, out hit) && hit.transform.TryGetComponent<HexTile>(out HexTile hitTile))
        {
            target = hitTile;
            target.OnHightlightTile();
        }

        // A click that lands on UI belongs to the UI, not to the map.
        if (Input.GetMouseButtonDown(0) && !PointerOverUI() && target != null)
        {
            target.OnSelectTile();
        }
    }

    private static bool PointerOverUI()
    {
        // No EventSystem in the scene => no UI to shield, keep the old behaviour.
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
