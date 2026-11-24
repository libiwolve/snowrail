using System;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools.Regions
{
    public static partial class SandboxStationModelBuilder
    {
        [MenuItem("Snowrail/沙盘/两站演示/更新湖岸翻扣木船")]
        public static void BuildShoreBoat()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play。");
            materials = Array.ConvertAll(new[] { "DarkWood", "WornWood", "Iron", "Ochre", "Snow", "Canvas" },
                n => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + n + ".mat"));
            if (Array.Exists(materials, m => !m)) throw new InvalidOperationException("两站公共材质缺失。");
            Save("ShoreBoat", ShoreBoat);
        }

        static void ShoreBoat(Shape s)
        {
            // An overturned hull on dry land. No rod, supplies, ice hole or interaction.
            float[] xs = { -1.3f, -.94f, -.45f, .25f, .85f, 1.3f };
            float[] widths = { .025f, .34f, .48f, .48f, .34f, .025f };
            float[] heights = { .25f, .49f, .59f, .61f, .51f, .28f };
            foreach (float x in new[] { -.65f, .65f })
                s.Box(0, new Vector3(x, .07f, 0), new Vector3(.16f, .14f, 1.12f));
            for (int i = 1; i < xs.Length; i++)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    var a = new Vector3(xs[i - 1], .16f, side * widths[i - 1]);
                    var b = new Vector3(xs[i - 1], heights[i - 1], 0);
                    var c = new Vector3(xs[i], heights[i], 0);
                    var d = new Vector3(xs[i], .16f, side * widths[i]);
                    var shoulderA = Vector3.Lerp(a, b, .48f); shoulderA.z *= 1.25f;
                    var shoulderB = Vector3.Lerp(d, c, .48f); shoulderB.z *= 1.25f;
                    if (side < 0)
                    {
                        s.meshes[1].Quad(a, shoulderA, shoulderB, d);
                        s.meshes[i % 2].Quad(shoulderA, b, c, shoulderB);
                    }
                    else
                    {
                        s.meshes[1].Quad(d, shoulderB, shoulderA, a);
                        s.meshes[i % 2].Quad(shoulderB, c, b, shoulderA);
                    }
                    s.Beam(0, a, d, .035f);
                    if (side > 0 && i > 1 && i < xs.Length - 1)
                    {
                        // A broken snow cap leaves the hull shape and wood legible.
                        var sa = Vector3.Lerp(b, shoulderA, .68f) + Vector3.up * .025f;
                        var sb = Vector3.Lerp(c, shoulderB, .82f) + Vector3.up * .025f;
                        s.meshes[4].Quad(sb, c + Vector3.up * .025f, b + Vector3.up * .025f, sa);
                    }
                }
                s.Beam(0, new Vector3(xs[i - 1], heights[i - 1] + .02f, 0),
                    new Vector3(xs[i], heights[i] + .02f, 0), .045f);
            }
        }
    }
}
