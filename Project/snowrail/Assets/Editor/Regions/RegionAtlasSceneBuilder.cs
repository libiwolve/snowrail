using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Assembles a saved plan into a local scene and meshes. Does not choose or mutate world identity.
    internal static class RegionAtlasSceneBuilder
    {
        const string Art=RegionAtlasScene.Art;
        internal static void Build(RegionAtlasProfile p,RegionAtlasPlan plan,string local,string output,Action captured,string cacheKey=null,bool buildInitialRegions=true)
        {
            p.Validate();
            string folder=local+"/"+plan.worldId+(string.IsNullOrEmpty(cacheKey)?"":"-"+cacheKey);
            Directory.CreateDirectory(output);
            if(File.Exists(folder+"/Expedition.unity")){EditorSceneManager.OpenScene(folder+"/Expedition.unity");File.WriteAllText(local+"/latest.txt",folder+"/Expedition.unity");captured();return;}
            if(Directory.Exists(folder))folder+="-"+DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            File.WriteAllText(folder+"/Atlas.json",JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(folder+"/Atlas.json");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("[PCG] 地区远征 · 四区样段 / 16区骨架");var world=root.AddComponent<RegionAtlasWorld>();world.profile=p;world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/Atlas.json");
            world.fogMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Fog.mat");
            var initial=new List<AtlasInitialRegion>();var field=new RegionAtlasField(plan,p);
            foreach(int index in buildInitialRegions?new[]{0,1,p.regionColumns,p.regionColumns+1}:Array.Empty<int>()){
                var data=field.Generate(index);string path=folder+"/"+plan.regions[index].id+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);
                var regionRoot=new GameObject(plan.regions[index].name+" ["+plan.regions[index].id+"]");regionRoot.transform.SetParent(root.transform,false);
                var build=RegionAtlasVisuals.Build(plan,p,data,field,regionRoot.transform);while(build.MoveNext()){}
                int n=0;foreach(var owner in regionRoot.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    var mesh=owner.GetComponent<MeshFilter>().sharedMesh;AssetDatabase.CreateAsset(mesh,folder+"/Meshes/"+index+"-"+n+++".asset");owner.transient=false;}
                initial.Add(new AtlasInitialRegion{index=index,document=AssetDatabase.LoadAssetAtPath<TextAsset>(path),visual=regionRoot});
                Debug.Log("已生成地区 "+index+" / 初始四区");
            }
            world.initialRegions=initial.ToArray();
            var journey=new GameObject("远征列车").AddComponent<RegionAtlasJourney>();journey.transform.SetParent(root.transform,false);journey.world=world;journey.cars=Cars(journey.transform,p.landscape,folder);
            var map=new GameObject("沙盘主相机").AddComponent<Camera>();map.tag="MainCamera";map.orthographic=true;map.farClipPlane=4000;map.clearFlags=CameraClearFlags.SolidColor;map.backgroundColor=new Color(.64f,.72f,.77f);
            var window=new GameObject("实时车窗预览").AddComponent<Camera>();window.rect=new Rect(.73f,.02f,.26f,.27f);window.depth=1;window.nearClipPlane=.03f;window.farClipPlane=500;window.fieldOfView=65;window.cullingMask=~(1<<31);window.clearFlags=CameraClearFlags.SolidColor;window.backgroundColor=map.backgroundColor;
            var view=map.gameObject.AddComponent<RegionAtlasView>();view.journey=journey;view.mapCamera=map;view.windowCamera=window;
            if(p.enableRailNetwork)SandboxPlayTools.Attach(journey);
            var sun=new GameObject("工作日光").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.05f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-35,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
            var startLine=plan.UsesRailNetwork?AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),p.routeRules.stopBeforeGap).points:plan.legs[0].approach;
            float head=plan.UsesRailNetwork?journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1:7;
            for(int i=0;i<journey.cars.Length;i++){float arc=head-i*journey.spacing;var position=AtlasRailGeometry.At(startLine,arc);
                var heading=AtlasRailGeometry.At(startLine,arc+.1f)-AtlasRailGeometry.At(startLine,arc-.1f);
                position.y+=.06f;journey.cars[i].SetPositionAndRotation(position,Quaternion.LookRotation(heading));}
            if(p.enableRailNetwork)view.FrameSandbox(plan,field,journey.cars[0].position,view.nearSize,true);
            else Frame(map,p);
            window.transform.SetPositionAndRotation(journey.cars[0].position+Vector3.up*.85f,journey.cars[0].rotation);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),folder+"/Expedition.unity"))throw new IOException("无法保存地区场景："+folder);
            File.WriteAllText(local+"/latest.txt",folder+"/Expedition.unity");
            File.WriteAllText(Path.Combine(output,"build.txt"),$"scene={folder}/Expedition.unity\nworld={plan.worldId}\nregions={plan.regions.Length}\ninitialRegions=0,1,{p.regionColumns},{p.regionColumns+1}\ninitialCells={4*plan.cellColumns*plan.cellRows}\nplanSites={plan.sites.Length}\n");
            captured();
        }
        internal static void Frame(Camera camera,RegionAtlasProfile p)=>RegionSceneCapture.Frame(camera,new Vector3(p.Width,4,p.Depth),Mathf.Max(p.Width/(16f/9),p.Depth*.87f)*1.08f);
        static Transform[] Cars(Transform root,RegionExpeditionProfile art,string folder)
        {
            var cars=new Transform[3];var mat=AssetDatabase.LoadAssetAtPath<Material>(RegionSceneCapture.Art+"/TrainBody.mat");
            for(int i=0;i<3;i++){var car=new GameObject(i==0?"头车":"车厢 "+i).transform;car.SetParent(root,false);cars[i]=car;
                var body=new RegionMesh();body.Box(new Vector3(0,.43f,0),new Vector3(.68f,.65f,1.45f),Quaternion.identity);body.Save("Body",car,mat,folder+"/Meshes/Car"+i+".asset");
                var roof=new RegionMesh();roof.Box(new Vector3(0,.79f,0),new Vector3(.72f,.08f,1.5f),Quaternion.identity);roof.Save("覆雪车顶",car,art.snow,folder+"/Meshes/Roof"+i+".asset");
                foreach(float z in new[]{-.6f,.6f}){var t=new GameObject(z<0?"Bogie_R":"Bogie_F").transform;t.SetParent(car,false);t.localPosition=new Vector3(0,0,z);}}
            return cars;
        }
    }
}
