using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Small reusable cargo prefabs. Their arrangement stays editable in the production town prefab.</summary>
    public static class PcgFreightKit
    {
        static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/" + name + ".mat");
        static GameObject Box(Transform root, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(root, false);
            go.transform.localPosition = position; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
        }
        static GameObject Save(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PcgPhaseOneAssets.Root + "/" + name + ".prefab"); Object.DestroyImmediate(go); return prefab;
        }
        public static Bounds AddYard(Transform town, Transform pcg, MapData data, Vector3 origin, float yaw)
        {
            var wood = Material("PierTimber"); var iron = Material("RailIron"); var snow = Material("Snow");
            var crate = new GameObject("Banded cargo crate");
            Box(crate.transform, "Timber box", new Vector3(0, .23f, 0), new Vector3(.48f, .46f, .48f), wood);
            foreach (float x in new[] { -.17f, .17f }) Box(crate.transform, "Iron strap", new Vector3(x, .23f, 0), new Vector3(.025f, .48f, .50f), iron);
            Box(crate.transform, "Snow residue", new Vector3(-.04f, .474f, .04f), new Vector3(.35f, .015f, .34f), snow);
            var cratePrefab = Save(crate, "CargoCrate");
            var timber = new GameObject("Covered timber stack");
            for (int row = 0; row < 3; row++) for (int col = 0; col < 4 - row; col++)
                Box(timber.transform, "Timber", new Vector3((col - (3 - row) * .5f) * .17f, .10f + row * .17f, 0), new Vector3(.15f, .15f, 1.1f), wood);
            Box(timber.transform, "Snow on stack", new Vector3(0, .54f, .04f), new Vector3(.35f, .04f, .95f), snow);
            var timberPrefab = Save(timber, "TimberStack");
            var shed = new GameObject("Open loading shelter");
            foreach (float x in new[] { -.8f, .8f }) foreach (float z in new[] { -.5f, .5f })
                Box(shed.transform, "Post", new Vector3(x, .65f, z), new Vector3(.08f, 1.3f, .08f), wood);
            Box(shed.transform, "Roof", new Vector3(0, 1.34f, 0), new Vector3(1.85f, .10f, 1.25f), iron).transform.localRotation = Quaternion.Euler(0, 0, -7);
            Box(shed.transform, "Roof snow", new Vector3(-.04f, 1.40f, 0), new Vector3(1.65f, .04f, 1.15f), snow).transform.localRotation = Quaternion.Euler(0, 0, -7);
            var shedPrefab = Save(shed, "LoadingShelter");

            var q = Quaternion.Euler(0, yaw, 0);
            var center = origin + q * new Vector3(4.0f, 0, -1.8f);
            float baseY = Height(data, center) + .035f;
            var yard = new GameObject("Freight yard - working apron"); yard.transform.SetParent(town, false);
            yard.transform.SetPositionAndRotation(pcg.TransformPoint(new Vector3(center.x, baseY, center.z)), pcg.rotation * q);
            // Thin stepping stones follow each local ground height, rather than a single floating slab.
            for (int i = 0; i < 8; i++)
            {
                var local = new Vector3(-2.2f + i * .45f, 0, -.05f);
                var world = center + q * local; local.y = Height(data, world) + .025f - baseY;
                Box(yard.transform, "Compacted loading path", local, new Vector3(.47f, .035f, .65f), Material("PackedGround"));
            }
            Place(shedPrefab, new Vector3(.4f, 0, .65f), 0);
            Place(timberPrefab, new Vector3(1.15f, 0, -.8f), 90);
            Place(timberPrefab, new Vector3(.25f, 0, -.9f), 90);
            Place(cratePrefab, new Vector3(-.15f, 0, .65f), 0);
            Place(cratePrefab, new Vector3(.45f, 0, .65f), 8);
            Place(cratePrefab, new Vector3(-1.05f, 0, .9f), -12);
            Place(cratePrefab, new Vector3(-1.15f, .47f, .9f), -4);
            for (int i = 0; i < 5; i++)
            {
                var local = new Vector3(-1.3f + i * .65f, 0, 1.5f); var sample = center + q * local;
                local.y = Height(data, sample) - baseY + .35f;
                Box(yard.transform, "Yard fence post", local, new Vector3(.06f, .7f, .06f), wood);
                if (i < 4) Box(yard.transform, "Yard fence rail", local + new Vector3(.325f, .12f, 0), new Vector3(.68f, .045f, .04f), wood);
            }
            var bounds = new Bounds(center, Vector3.zero);
            foreach (var r in yard.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(pcg.InverseTransformPoint(r.bounds.min)); bounds.Encapsulate(pcg.InverseTransformPoint(r.bounds.max));
            }
            bounds.Expand(new Vector3(.5f, 0, .5f)); return bounds;

            void Place(GameObject prefab, Vector3 local, float angle)
            {
                var p = center + q * local; local.y += Height(data, p) - baseY;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); instance.transform.SetParent(yard.transform, false);
                instance.transform.localPosition = local; instance.transform.localRotation = Quaternion.Euler(0, angle, 0);
            }
        }
        static float Height(MapData data, Vector3 p)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(p.z / 1.5f), 0, data.Rows - 1);
            int col = Mathf.Clamp(Mathf.RoundToInt(p.x / data.CellW - (row & 1) * .5f), 0, data.Cols - 1);
            return data.Cells[row * data.Cols + col].Height;
        }
    }
}
