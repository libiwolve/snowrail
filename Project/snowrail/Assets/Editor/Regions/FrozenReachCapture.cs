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
        }
    }
}
