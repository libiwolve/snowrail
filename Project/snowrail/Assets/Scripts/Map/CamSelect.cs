using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CamSelect : MonoBehaviour
{
    Ray ray;
    public HexTile target;
    private void Update()
    {
        RaycastHit hit;
        ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        Debug.DrawRay(ray.origin, ray.direction * 1000, Color.red);

        if (Physics.Raycast(ray, out hit))
        {
            Transform objectHit = hit.transform;

            if(objectHit.TryGetComponent<HexTile>(out target))
            {
                target.OnHightlightTile();
            }
        }

        if (Input.GetMouseButtonDown(0))
        {
            if(target != null)
            {
                target.OnSelectTile();
            }
        }
    }
}
