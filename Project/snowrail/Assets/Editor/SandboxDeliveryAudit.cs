using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;

public static class SandboxDeliveryAudit
{
    public const string Output="E:/Desktop/my-project/snowrail/美术/沙盘轻量交付-v01";
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/SandboxMap.unity");
        var roots=scene.GetRootGameObjects();
        var pcg=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
        var lines=roots.Select(g=>"ROOT "+g.name+" components="+string.Join(",",g.GetComponents<Component>().Select(c=>c?c.GetType().Name:"MISSING"))).ToList();
        lines.Add("PCG "+pcg.position.ToString("R")+" / "+pcg.localScale.ToString("R"));
        lines.AddRange(pcg.Cast<Transform>().Select(t=>"CHILD "+t.name+" transforms="+t.GetComponentsInChildren<Transform>(true).Length));
        var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings/PcgSettings.asset");
        var deps=AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(settings),true);
        lines.AddRange(deps.Where(File.Exists).OrderByDescending(p=>new FileInfo(p).Length).Take(15).Select(p=>new FileInfo(p).Length+" "+p));
        File.WriteAllLines(Output+"/audit.txt",lines);
        File.WriteAllLines(Output+"/settings-dependencies.txt",deps);
        Debug.Log("SANDBOX_DELIVERY_AUDIT_COMPLETE");
    }
}
