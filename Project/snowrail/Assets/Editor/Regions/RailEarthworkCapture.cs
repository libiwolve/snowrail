using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class RailEarthworkCapture
    {
        public static bool OnlyEarthworks{get;private set;}
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            string path=RegionAtlasScene.Art+"/RailEarthworks.asset";
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasRailEarthworkProfile>(path);
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasRailEarthworkProfile>();AssetDatabase.CreateAsset(cfg,path);}
            p.railEarthworks=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyEarthworks=true;try{RegionAtlasScene.Build();}finally{OnlyEarthworks=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-轨面净空/"+plan.worldId;Directory.CreateDirectory(folder);
            var line=plan.legs[0].north;var field=new RegionAtlasField(plan,world.profile);
            string beforeFolder=RegionAtlasScene.Local+"/atlas-v6-A4DBA98D67AE";
            var prior=world.initialRegions.ToDictionary(r=>r.index,r=>JsonUtility.FromJson<AtlasRegionData>(
                File.ReadAllText(beforeFolder+"/"+plan.regions[r.index].id+".json")));
            int before=0,after=0,probes=0;float worst=0;
            for(float arc=0;arc<32;arc+=.2f){
                var p=AtlasRailGeometry.At(line,arc);var direction=(AtlasRailGeometry.At(line,arc+.1f)-p).normalized;
                var right=Vector3.Cross(Vector3.up,direction).normalized;
                foreach(float side in new[]{-.6f,0,.6f}){
                    var q=p+right*side;if(!plan.Coordinates(q,out int ri,out int c,out int r)||!prior.ContainsKey(ri))continue;
                    var old=prior[ri].cells[r*plan.cellColumns+c];var next=field.Sample(ri,c,r);
                    if(old.water||plan.InRailGap(q))continue;
                    probes++;if(old.height>p.y+.02f)before++;
                    if(next.height>p.y+.02f){after++;worst=Mathf.Max(worst,next.height-p.y);}
                }
            }
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}\nfirstNorthArc=32; three lateral samples every .2 arc units\nprobes={probes}; buriedBefore={before}; buriedAfter={after}; worstAfter={worst}\n");
            if(after>0)throw new InvalidDataException("首段轨面仍有雪格遮挡："+after);
            RegionSceneCapture.Frame(camera,plan.legs[0].fork,13);RegionSceneCapture.Capture(camera,Path.Combine(folder,"主岔口.png"));
            var focus=AtlasRailGeometry.At(line,10);
            camera.orthographic=true;camera.orthographicSize=8;camera.transform.position=focus+new Vector3(15,18,-12);camera.transform.LookAt(focus);
            RegionSceneCapture.Capture(camera,Path.Combine(folder,"爬坡轨道.png"));
        }
    }
}
