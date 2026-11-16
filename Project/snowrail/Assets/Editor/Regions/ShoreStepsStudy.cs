using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class ShoreStepsStudy
    {
        public const string Output="../../美术/地区远征-渔村下岸木阶";
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            p.shoreAccess.Validate();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            Directory.CreateDirectory(Output);var notes=new List<string>{plan.worldId};
            foreach(var site in plan.sites.Where(s=>s.scale=="Village"&&s.livelihood=="fishing")){
                var data=field.Generate(site.regionIndex);var path=AtlasShoreAccess.Find(plan,p,data,field,site);
                if(path==null){notes.Add(site.id+" no dry bank connection; retained");continue;}
                var temporary=new GameObject("下岸木阶取景");
                try{
                    var build=RegionAtlasVisuals.Build(plan,p,data,field,temporary.transform);while(build.MoveNext()){}
                    var access=temporary.transform.Find("河岸作业连接")?.gameObject;
                    if(!access)throw new InvalidDataException("下岸路径未生成实际木阶。");
                    int stairs=Enumerable.Range(1,path.Length-1).Count(i=>Mathf.Abs(path[i].y-path[i-1].y)>.26f);
                    float maxRise=Enumerable.Range(1,path.Length-1).Max(i=>Mathf.Abs(path[i].y-path[i-1].y));
                    foreach(var point in path){
                        if(!plan.Coordinates(point,out var ri,out var c,out var r)||ri!=data.index||data.cells[r*plan.cellColumns+c].water)throw new InvalidDataException("路径落入水中。");
                    }
                    float worst=0;int wet=0;
                    foreach(var mf in access.GetComponentsInChildren<MeshFilter>())foreach(var v in mf.sharedMesh.vertices){
                        var q=mf.transform.TransformPoint(v);
                        if(!plan.Coordinates(q,out var ri,out var c,out var r)||ri!=data.index)throw new InvalidDataException("木阶越区。");
                        var cell=data.cells[r*plan.cellColumns+c];if(cell.water)wet++;
                        if(mf.name=="短木阶与扶手")worst=Mathf.Max(worst,cell.height-q.y);
                    }
                    notes.Add(site.id+" cells="+path.Length+" flights="+stairs+" maxTerraceRise="+maxRise+" waterVertices="+wet+" maxTimberPenetration="+worst);
                    if(wet>0||worst>.3f)throw new InvalidDataException("木阶伸入水面或埋入地形。");
                    File.WriteAllLines(Output+"/path.txt",path.Select(q=>q.ToString("F4")));
                    var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                    for(int i=0;i<2;i++){
                        access.SetActive(i==1);string prefix=i==0?"before":"after";
                        RegionSceneCapture.Frame(camera,site.position,23);RegionSceneCapture.Capture(camera,Output+"/"+prefix+"-map.png");
                        RegionSceneCapture.Frame(camera,(path.First()+path.Last())*.5f,8);RegionSceneCapture.Capture(camera,Output+"/"+prefix+"-bank.png");
                        var high=path.Zip(path.Skip(1),(a,b)=>new{a,b,rise=Mathf.Abs(a.y-b.y)}).OrderByDescending(t=>t.rise).First();
                        var focus=(high.a+high.b)*.5f;camera.orthographic=true;camera.orthographicSize=2.7f;
                        var direction=high.a-high.b;direction.y=0;direction.Normalize();var side=Vector3.Cross(Vector3.up,direction);
                        camera.transform.position=focus+side*7+Vector3.up*4;camera.transform.LookAt(focus);
                        RegionSceneCapture.Capture(camera,Output+"/"+prefix+"-steps.png");
                    }
                }finally{foreach(var o in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temporary);}
            }
            File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("SHORE_STEPS_CAPTURED");
        }
    }
}
