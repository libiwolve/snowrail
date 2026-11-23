using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class FrozenReachCapture
    {
        public static bool OnlyReach{get;private set;}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            Capture(Object.FindObjectOfType<RegionAtlasWorld>(),Camera.main);
        }
        public static void Build(){
            OnlyReach=true;try{RegionAtlasScene.Build();}finally{OnlyReach=false;}
        }
        internal static void Capture(RegionAtlasWorld world,Camera camera){
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            // Current seed: the river under the first northern route. Same original ground point in both versions.
            if(!plan.Coordinates(new Vector3(417.9f,0,200.25f),out int ri,out int c,out int r))
                throw new InvalidDataException("河段不在地图内");
            var block=world.initialRegions.Single(b=>b.index==ri);
            var data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);
            var cell=data.cells[r*plan.cellColumns+c];
            if(!cell.frozen||!cell.river)throw new InvalidDataException("该机位未命中实际冻河");
            var focus=plan.CellPosition(ri,c,r,cell.height);
            string folder="../../美术/地区远征-冻河冰阶/"+plan.worldId;Directory.CreateDirectory(folder);
            camera.orthographic=true;camera.orthographicSize=3.7f;camera.aspect=16f/9;
            camera.transform.position=focus+new Vector3(5,4,-9);camera.transform.LookAt(focus);
            RegionSceneCapture.Capture(camera,Path.Combine(folder,"河床近景.png"));
            RegionSceneCapture.Frame(camera,focus,17);RegionSceneCapture.Capture(camera,Path.Combine(folder,"沿线河段.png"));
            int edges=0;
            foreach(var b in world.initialRegions)
                foreach(var m in b.visual.GetComponentsInChildren<MeshFilter>())
                    if(m.name.StartsWith("冻河冰层断面 "))edges+=m.sharedMesh.triangles.Length/6;
            if(OnlyReach&&edges==0)throw new InvalidDataException("初始四区没有生成冻河冰层断面");
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+" region="+ri+" col="+c+" row="+r+" source="+cell.natureCell+" position="+focus+" iceEdges="+edges);
            if(world.profile.scenery.riverSurfaceFrost)CaptureSurface(world,plan,camera,focus);
        }
        static void CaptureSurface(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera,Vector3 bridge){
            string folder="../../美术/地区远征-冻河表面/"+plan.worldId;Directory.CreateDirectory(folder);
            var surfaces=world.initialRegions.SelectMany(b=>b.visual.GetComponentsInChildren<MeshFilter>())
                .Where(m=>m.name.StartsWith("冻河岸霜与冰纹 ")).ToArray();
            if(surfaces.Length==0)throw new InvalidDataException("实际冻河没有表面霜纹");
            var facts=world.initialRegions.ToDictionary(b=>b.index,b=>JsonUtility.FromJson<AtlasRegionData>(b.document.text));
            int triangles=0;
            foreach(var m in surfaces){
                var vertices=m.sharedMesh.vertices;var indices=m.sharedMesh.triangles;
                for(int i=0;i<indices.Length;i+=3){
                    var p=m.transform.TransformPoint((vertices[indices[i]]+vertices[indices[i+1]]+vertices[indices[i+2]])/3);
                    if(!plan.Coordinates(p,out int region,out int c,out int r)||!facts.TryGetValue(region,out var d)||
                        !AtlasRiverFrost.Applies(d.cells[r*plan.cellColumns+c]))throw new InvalidDataException("霜纹越出冻河："+p);
                    triangles++;
                }
            }
            var field=new RegionAtlasField(plan,world.profile);
            var wide=facts.SelectMany(k=>k.Value.cells.Where(c=>AtlasRiverFrost.Applies(c))
                .Select(c=>new{cell=c,position=plan.CellPosition(k.Key,c.column,c.row,c.height)}))
                .Where(x=>x.position.x>55&&x.position.x<2*plan.Width-55&&x.position.z>55&&x.position.z<2*plan.Depth-55&&field.RailDistance(x.position)<25)
                .OrderByDescending(x=>plan.nature.cells[x.cell.natureCell].channelWidth).First();
            try{
                Shot("桥下近景",bridge,7);Shot("宽河旅途",wide.position,23);
                void Shot(string name,Vector3 focus,float size){
                    RegionSceneCapture.Frame(camera,focus,size);
                    foreach(var m in surfaces)m.gameObject.SetActive(false);
                    RegionSceneCapture.Capture(camera,folder+"/"+name+"-之前.png");
                    foreach(var m in surfaces)m.gameObject.SetActive(true);
                    RegionSceneCapture.Capture(camera,folder+"/"+name+"-之后.png");
                }
            }finally{foreach(var m in surfaces)m.gameObject.SetActive(true);}
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\nFrozen river surface triangles="+triangles+
                "\nAll triangle centres lie on actual frozen river cells; lakes, open water and land excluded.\nbridge="+bridge+
                "\nwide="+wide.position+"\nStatic camera comparison with the surface layer hidden/shown; no journey replay.");
        }
    }
}
