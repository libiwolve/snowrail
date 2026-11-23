using System;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools.Regions
{
    // Shared miniature palette; independent props do not change the original station buildings.
    public static partial class SandboxStationModelBuilder
    {
        [MenuItem("Snowrail/探险/更新工业厂院模型")]
        public static void BuildIndustrialDistrict()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play。");
            materials = Array.ConvertAll(new[] { "DarkWood", "WornWood", "Iron", "Ochre", "Snow", "Canvas" },
                n => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + n + ".mat"));
            if (Array.Exists(materials, m => !m)) throw new InvalidOperationException("缺少两站共用材质。");
            Save("IndustrialPallets", Pallets);
            Save("IndustrialPipeRack", PipeRack);
            Save("IndustrialServiceHut", ServiceHut);
            Save("IndustrialLivingBench", LivingBench);
            Save("IndustrialYardFence", YardFence);
            Save("IndustrialWorkBench", WorkBench);
            Save("IndustrialYardLamp", YardLamp);
            FinishLamp();
            FinishHutWindow();
        }

        static void Pallets(Shape s)
        {
            for (int row = 0; row < 2; row++)
            {
                float x = -.48f + row * .96f;
                for (int i = -1; i <= 1; i++) s.Box(0, new Vector3(x + i * .32f, .08f, 0), new Vector3(.11f, .16f, 1));
                for (int i = 0; i < 5; i++) s.Box(1, new Vector3(x, .19f, -.4f + i * .2f), new Vector3(.91f, .07f, .16f));
                s.Crate(new Vector3(x, .24f, -.12f));
                s.Crate(new Vector3(x, .80f, -.12f));
            }
            s.Box(5, new Vector3(0, 1.40f, .02f), new Vector3(1.84f, .07f, .77f));
            s.Box(4, new Vector3(.16f, 1.45f, .12f), new Vector3(1.32f, .035f, .48f));
        }

        static void PipeRack(Shape s)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(2, new Vector3(side * .95f, .72f, .32f), new Vector3(.11f, 1.44f, .11f));
                foreach (float y in new[] { .28f, .93f })
                    s.Box(2, new Vector3(side * .95f, y, 0), new Vector3(.13f, .12f, 1));
            }
            foreach (float y in new[] { .45f, 1.10f }) for (int i = 0; i < 3; i++)
                s.Cylinder(2, new Vector3(0, y, -.32f + i * .28f), .12f, 2.55f, Vector3.right);
            s.Box(4, new Vector3(.05f, 1.25f, .15f), new Vector3(2.3f, .06f, .36f));
            s.Box(3, new Vector3(-1.05f, .79f, -.47f), new Vector3(.30f, .27f, .04f));
        }

        static void ServiceHut(Shape s)
        {
            // Wide utility annex with a stove flue, insulated window and stacked fuel.
            House(s, 2.6f, 1.7f, 1.65f, false);
            s.Box(2, new Vector3(.85f, 1.04f, -.90f), new Vector3(.58f, .65f, .05f));
            s.Box(3, new Vector3(.85f, 1.04f, -.94f), new Vector3(.46f, .51f, .04f));
            s.Box(1, new Vector3(.85f, 1.04f, -.98f), new Vector3(.04f, .54f, .04f));
            for (int i = 0; i < 4; i++) s.Cylinder(1, new Vector3(-.85f + i * .23f, .24f, -1.12f), .12f, .50f, Vector3.forward);
            s.Box(3, new Vector3(-.65f, 1.37f, -.93f), new Vector3(.65f, .20f, .04f));
        }

        static void LivingBench(Shape s)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(0, new Vector3(side * .58f, .26f, 0), new Vector3(.12f, .52f, .52f));
                s.Box(0, new Vector3(side * .58f, .67f, .24f), new Vector3(.09f, .75f, .09f));
            }
            s.Box(1, new Vector3(0, .54f, 0), new Vector3(1.45f, .10f, .50f));
            s.Box(1, new Vector3(0, .92f, .24f), new Vector3(1.45f, .23f, .07f));
            s.Box(5, new Vector3(-.38f, .62f, -.03f), new Vector3(.42f, .08f, .40f));
            s.Cylinder(2, new Vector3(.99f, .25f, 0), .22f, .50f, Vector3.up);
            s.Beam(2, new Vector3(.78f, .49f, 0), new Vector3(.99f, .76f, 0), .025f);
            s.Beam(2, new Vector3(.99f, .76f, 0), new Vector3(1.2f, .49f, 0), .025f);
            for (int i = 0; i < 3; i++) s.Cylinder(1, new Vector3(-.4f + i * .32f, .18f, 0), .14f, .48f, Vector3.forward);
        }

        static void YardFence(Shape s)
        {
            foreach (float x in new[] { -1.25f, 0, 1.25f })
                s.Box(2, new Vector3(x, .53f, 0), new Vector3(.10f, 1.06f, .12f));
            foreach (float y in new[] { .34f, .83f }) s.Box(1, new Vector3(0, y, 0), new Vector3(2.6f, .13f, .09f));
            s.Box(4, new Vector3(0, .92f, .01f), new Vector3(2.5f, .035f, .11f));
        }

        static void WorkBench(Shape s)
        {
            foreach (float x in new[] { -.70f, .70f }) foreach (float z in new[] { -.30f, .30f })
                s.Box(2, new Vector3(x, .45f, z), new Vector3(.09f, .9f, .09f));
            s.Box(1, new Vector3(0, .91f, 0), new Vector3(1.8f, .14f, .85f));
            s.Box(2, new Vector3(.53f, 1.06f, -.15f), new Vector3(.40f, .22f, .28f));
            s.Beam(2, new Vector3(.53f, 1.04f, -.46f), new Vector3(.53f, 1.26f, -.46f), .04f);
            s.Box(3, new Vector3(-.42f, 1.04f, .05f), new Vector3(.55f, .15f, .34f));
            s.Crate(new Vector3(-.1f, 0, 0));
            s.Box(2, new Vector3(0, 1.35f, .40f), new Vector3(1.7f, .65f, .07f));
            for (int i = 0; i < 5; i++) s.Beam(1, new Vector3(-.64f + i * .29f, 1.22f, .34f), new Vector3(-.64f + i * .29f, 1.56f, .34f), .07f);
        }

        static void YardLamp(Shape s)
        {
            s.Box(2, new Vector3(0, .1f, 0), new Vector3(.42f, .20f, .42f));
            s.Cylinder(2, new Vector3(0, 1.35f, 0), .07f, 2.7f, Vector3.up);
            s.Box(2, new Vector3(0, 2.73f, -.14f), new Vector3(.13f, .1f, .42f));
            s.Box(3, new Vector3(0, 2.53f, -.31f), new Vector3(.30f, .32f, .27f));
            s.Box(2, new Vector3(0, 2.76f, -.31f), new Vector3(.47f, .12f, .43f));
            s.Box(4, new Vector3(.03f, 2.84f, -.28f), new Vector3(.36f, .05f, .32f));
        }

        static void FinishHutWindow()
        {
            string path = Folder + "/IndustrialServiceHut.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(pane.GetComponent<Collider>());
                pane.name = "Warm stove-room window";
                pane.transform.SetParent(root.transform, false);
                pane.transform.localPosition = new Vector3(.85f, 1.04f, -.967f);
                pane.transform.localScale = new Vector3(.43f, .48f, .006f);
                pane.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/IndustrialLampGlass.mat");
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void FinishLamp()
        {
            string materialPath = Folder + "/IndustrialLampGlass.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!mat) { mat = new Material(materials[3]); AssetDatabase.CreateAsset(mat, materialPath); }
            mat.SetColor("_BaseColor", new Color(.63f, .40f, .18f));
            mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(.9f, .43f, .13f) * 1.1f);
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
            string path = Folder + "/IndustrialYardLamp.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.sharedMaterial == materials[3]) renderer.sharedMaterial = mat;
                var bulb = new GameObject("Warm yard light"); bulb.transform.SetParent(root.transform, false);
                bulb.transform.localPosition = new Vector3(0, 2.45f, -.31f);
                var light = bulb.AddComponent<Light>(); light.type = LightType.Point;
                light.color = new Color(1, .67f, .34f); light.intensity = .65f; light.range = 3.2f; light.shadows = LightShadows.None;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
