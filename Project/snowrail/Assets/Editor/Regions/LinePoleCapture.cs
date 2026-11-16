using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class LinePoleCapture
    {
        const string Folder="../../美术/地区远征-沿轨通信杆";
        public static bool OnlyPoles{get;private set;}
        public static void Build(){OnlyPoles=true;try{RegionAtlasScene.Build();}finally{OnlyPoles=false;}}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            After(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void After(RegionAtlasWorld world,RegionAtlasPlan p,Camera camera){
            var field=new RegionAtlasField(p,world.profile);
            if(p.linePoles.Length==0)throw new InvalidDataException("未生成沿轨通信杆");
            var seen=new System.Collections.Generic.List<Vector3>();
            foreach(var pole in p.linePoles){
                if(!p.Coordinates(pole.foot,out int ri,out int c,out int r)||ri!=pole.regionIndex)throw new InvalidDataException("杆脚地区错误");
                var cell=field.Sample(ri,c,r);
                if(cell.water||cell.tree||Mathf.Abs(cell.groundHeight-pole.foot.y)>.001f)throw new InvalidDataException("杆脚与实际支撑不符");
                if(seen.Any(pos=>Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(pole.rail.x,pole.rail.z))<world.profile.linePoles.spacing*.42f))
                    throw new InvalidDataException("通信杆共轨重复");
                seen.Add(pole.rail);
            }
            var initial=p.linePoles.Where(x=>world.initialRegions.Any(r=>r.index==x.regionIndex)).ToArray();
            var focus=JsonUtility.FromJson<Vector3>(File.ReadAllText(Folder+"/position.json"));var folder=Folder+"/"+p.worldId;Directory.CreateDirectory(folder);
            Shot(camera,focus,folder+"/杆脚.png");
            var pick=initial.Where(x=>x.fallen).OrderByDescending(x=>p.sites.Min(s=>(s.position-x.foot).sqrMagnitude)).FirstOrDefault();
            if(pick!=null){RegionSceneCapture.Frame(camera,(pick.foot+pick.fallenTip)*.5f,3);RegionSceneCapture.Capture(camera,folder+"/坡地倒杆.png");RegionSceneCapture.Frame(camera,pick.foot,16);RegionSceneCapture.Capture(camera,folder+"/沿轨远景.png");}
            File.WriteAllText(folder+"/result.txt",$"world={p.worldId} full={p.linePoles.Length} fallen={p.linePoles.Count(x=>x.fallen)} initial={initial.Length} initialFallen={initial.Count(x=>x.fallen)} initialFocus={pick?.foot}; dry ground and spacing checked.");
        }
        public static void Before(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(p,world.profile);int total=0,wet=0,floating=0,overlap=0;
            var seen=new System.Collections.Generic.List<Vector3>();var points=new System.Collections.Generic.List<Vector3>();
            foreach(var b in world.initialRegions){
                var g=b.visual.transform.Find("电线杆");if(!g)continue;
                var vertices=g.GetComponent<MeshFilter>().sharedMesh.vertices;
                for(int i=0;i<vertices.Length;i+=72){ // old renderer: one 36-vertex box each for upright and crossarm
                    var bounds=new Bounds(vertices[i],Vector3.zero);
                    for(int v=i+1;v<i+36;v++)bounds.Encapsulate(vertices[v]);
                    var pos=g.TransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
                    if(!p.Coordinates(pos,out int ri,out int c,out int r))continue;
                    var cell=field.Sample(ri,c,r);total++;if(cell.water)wet++;
                    if(seen.Any(q=>(q-pos).sqrMagnitude<.01f))overlap++;seen.Add(pos);
                    if(!cell.water&&pos.y-cell.height>.4f){floating++;if(pos.y-cell.height<1.5f)points.Add(pos);}
                }
            }
            if(points.Count==0)throw new InvalidDataException("没有浮杆样本");
            var start=p.legs[0].fork;var pick=points.OrderBy(q=>(q-start).sqrMagnitude).First();
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/position.json",JsonUtility.ToJson(pick));
            string folder=Folder+"/"+p.worldId;Directory.CreateDirectory(folder);Shot(Camera.main,pick,folder+"/杆脚.png");
            File.WriteAllText(folder+"/result.txt",$"original poles={total} wet={wet} floatingDryOver0.4={floating} nearlyIdenticalCenters={overlap} focus={pick}");
        }
        internal static void Shot(Camera camera,Vector3 point,string path){
            var focus=point+Vector3.up*.95f;camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=4.5f;
            camera.transform.position=focus+new Vector3(4,3.3f,-8);camera.transform.LookAt(focus);RegionSceneCapture.Capture(camera,path);
        }
    }
}
