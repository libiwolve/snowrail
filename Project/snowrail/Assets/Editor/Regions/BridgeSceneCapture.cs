using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;
using Snowrail.Train;
namespace Snowrail.ArtTools.Regions
{
    public static class BridgeSceneCapture
    {
        public static bool OnlyBridges{get;private set;}
        public static void InstallAndBuild(){
            string folder=RegionAtlasScene.Art+"/Bridges";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasBridgeProfile>(folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasBridgeProfile>();
                Material Mat(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;}
                cfg.steel=Mat("WeatheredBridgeSteel",new Color(.25f,.29f,.28f));cfg.concrete=Mat("RiverPier",new Color(.40f,.43f,.44f));
                AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");
            }
            p.bridges=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyBridges=true;try{RegionAtlasScene.Build();}finally{OnlyBridges=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var field=new RegionAtlasField(plan,world.profile);var candidates=new List<(Vector3 p,Vector3 tangent,float span)>();
            float actualLength=0;int runs=0;
            foreach(var line in plan.RailLines()){
                var spline=new TrainRailSpline(line,1,1,0,0,0);float start=-1;
                for(float arc=0;arc<=spline.Length+1;arc+=1){
                    spline.Sample(Mathf.Min(arc,spline.Length),out var p,out var d);
                    bool wet=arc<=spline.Length&&AtlasBridgeView.WaterAt(plan,field,p,out _);
                    if(wet&&start<0)start=arc;
                    if(!wet&&start>=0){
                        float length=arc-start;runs++;actualLength+=length;spline.Sample((start+arc)*.5f,out var mid,out var tangent);
                        if(plan.Coordinates(mid,out int ri,out _,out _)&&world.initialRegions.Any(r=>r.index==ri)&&length>=7)
                            candidates.Add((mid,tangent,length));start=-1;
                    }
                }
            }
            string folder="../../美术/地区远征-跨河桥架/"+plan.worldId;Directory.CreateDirectory(folder);
            var pos=camera.transform.position;var rot=camera.transform.rotation;float size=camera.orthographicSize;bool ortho=camera.orthographic;
            float fov=camera.fieldOfView;
            try{
                int n=0;foreach(var candidate in candidates.OrderByDescending(c=>c.span).Take(2)){
                    var p=candidate.p;var right=Vector3.Cross(Vector3.up,candidate.tangent).normalized;
                    camera.orthographic=true;camera.orthographicSize=9;camera.transform.position=p+right*19+Vector3.up*14;camera.transform.LookAt(p);
                    RegionSceneCapture.Capture(camera,Path.Combine(folder,(++n)+"-跨河桥架.png"));
                    if(n==1){camera.orthographic=false;camera.fieldOfView=62;camera.transform.position=p-candidate.tangent*5+Vector3.up*.95f;camera.transform.LookAt(p+candidate.tangent*6+Vector3.up*.85f);RegionSceneCapture.Capture(camera,Path.Combine(folder,"3-轨面视角.png"));}
                }
            }finally{camera.orthographic=ortho;camera.fieldOfView=fov;camera.orthographicSize=size;camera.transform.SetPositionAndRotation(pos,rot);}
            int actual=world.initialRegions.Count(r=>r.visual.transform.Find("跨河桁架与横撑"));
            if(candidates.Count>0&&actual==0)throw new InvalidDataException("桥梁条件命中但场景无桥架。");
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}\nwaterRunsAlongRailLines={runs}; sampledLength={actualLength:F1}; initialBridgeRegions={actual}\n"+string.Join("\n",candidates.OrderByDescending(c=>c.span).Take(2).Select(c=>$"photoPosition={c.p}; wetSpan={c.span:F1}"))+"\nNo changed rail positions, motion, water facts, load-bearing physics or exploration collisions. Authoring views, not full convoy replay.");
        }
    }
}
