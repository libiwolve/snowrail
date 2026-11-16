using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RailTunnelStudy
    {
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("此选址工具仅用于后台局部研究，不在已打开的编辑器里切换场景。");
            EditorSceneManager.OpenScene(File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,p);var lines=plan.RailLines().ToArray();var results=new List<(float score,int line,float arc,Vector3 point,float left,float right,float cover)>();
            for(int l=0;l<lines.Length;l++){
                var line=lines[l];float length=RegionAtlasPlan.Length(line);
                for(float arc=18;arc<length-18;arc+=6){
                    var center=AtlasRailGeometry.At(line,arc);var a=AtlasRailGeometry.At(line,arc-10);var b=AtlasRailGeometry.At(line,arc+10);
                    if(!plan.Coordinates(center,out int ri,out _,out _)||!plan.Coordinates(a,out int ra,out _,out _)||!plan.Coordinates(b,out int rb,out _,out _)||ra!=ri||rb!=ri)continue;
                    if(plan.sites.Any(s=>AtlasTracePlanner.Horizontal(s.position,center)<s.radius+24)||plan.traces.Any(t=>AtlasTracePlanner.Horizontal(t.position,center)<t.radius+15)||plan.impacts.Any(t=>AtlasTracePlanner.Horizontal(t.position,center)<t.radius+20)||plan.sanctuaries.Any(s=>s.regionIndex==ri))continue;
                    if(Vector3.Angle(center-a,b-center)>10||Mathf.Abs(a.y-b.y)>2.5f||plan.InRailGap(center)||plan.nature.At(center).Wet)continue;
                    var right=Vector3.Cross(Vector3.up,b-a).normalized;
                    float left=field.HeightAt(center-right*5)-center.y,rightHeight=field.HeightAt(center+right*5)-center.y,cover=plan.nature.Height(center)-center.y;
                    float score=Mathf.Min(left,rightHeight)+Mathf.Min(4,cover)*.3f;
                    results.Add((score,l,arc,center,left,rightHeight,cover));
                }
            }
            string output="../../美术/地区远征-隧道选址/"+plan.worldId;Directory.CreateDirectory(output);
            var best=results.OrderByDescending(v=>v.score).Take(12).ToArray();
            File.WriteAllLines(output+"/candidates.txt",best.Select(v=>$"score={v.score:F2} line={v.line} arc={v.arc:F1} point={v.point:F2} left={v.left:F2} right={v.right:F2} cover={v.cover:F2}"));
            if(best.Length==0)throw new InvalidDataException("没有短直线候选。");
            var target=best[0];plan.Coordinates(target.point,out int region,out _,out _);GameObject temp=null;
            try{
                if(!world.initialRegions.Any(r=>r.index==region)){temp=new GameObject("实际隧道候选地区");var build=RegionAtlasVisuals.Build(plan,p,field.Generate(region),field,temp.transform);while(build.MoveNext()){}}
                var cam=Camera.main;cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,target.point,22);RegionSceneCapture.Capture(cam,output+"/候选山口.png");
            }finally{
                if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
            }
            Debug.Log("TUNNEL_STUDY_COMPLETE "+output);
        }
    }
}
