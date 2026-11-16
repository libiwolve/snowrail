using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Read-only framing of retained initial regions along actual rail geometry.
    public static class SettlementJourneyCapture
    {
        const string Output = "../../美术/地区远征-聚落进出站";
        public static void Capture()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供后台取景。");
            CurrentSandbox.Open();
            Directory.CreateDirectory(Output);
            var world = Object.FindObjectOfType<RegionAtlasWorld>();
            var plan = JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field = new RegionAtlasField(plan, world.profile);
            var view = Object.FindObjectOfType<RegionAtlasView>();
            var camera = view.mapCamera;
            var state = EditorJsonUtility.ToJson(camera);
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            var notes = new List<string> { plan.worldId,
                "Static authoring captures along saved rails; no movement, fog verification, generation or scene save." };
            try
            {
                camera.cullingMask &= ~(1 << 31);
                var cases = new[] {
                    new[] { "林业镇", "edge-10", "308305,5732,53500" },
                    new[] { "渔业村", "edge-11", "38105,14009,257000" },
                    new[] { "矿业镇", "edge-4", "225167,10138,269500" }
                };
                foreach (var sample in cases)
                {
                    var edge = plan.railNetwork.edges.Single(e => e.id == sample[1]);
                    var line = AtlasNetworkNavigation.Orient(edge, sample[2]);
                    foreach (float distance in new[] { 0f, 18f, 40f, 70f })
                    {
                        if (distance > RegionAtlasPlan.Length(line)) throw new InvalidDataException("线路过短。");
                        var focus = AtlasRailGeometry.At(line, distance);
                        if (!plan.Coordinates(focus, out int region, out _, out _)
                            || !world.initialRegions.Any(r => r.index == region))
                            throw new InvalidDataException("取景超出已保留地区。");
                        camera.orthographic = true;
                        camera.aspect = 16f / 9;
                        var center = view.FrameSandbox(plan, field, focus, view.nearSize, true);
                        RegionSceneCapture.Capture(camera, Output + "/warmup.png");
                        string file = sample[0] + "-离站" + distance + ".png";
                        RegionSceneCapture.Capture(camera, Output + "/" + file);
                        notes.Add(file + " edge=" + edge.id + " focus=" + focus.ToString("F5")
                            + " center=" + center.ToString("F5") + " region=" + region + " size=" + view.nearSize);
                    }
                }
                File.WriteAllLines(Output + "/capture.txt", notes);
                Debug.Log("SETTLEMENT_JOURNEY_CAPTURED");
            }
            finally
            {
                EditorJsonUtility.FromJsonOverwrite(state, camera);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }
    }
}
