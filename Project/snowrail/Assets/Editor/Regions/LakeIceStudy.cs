using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class LakeIceStudy
    {
        const string Art=RegionAtlasScene.Art+"/WatershedStudy";
        [MenuItem("Snowrail/沙盘/制作工具/更新候选湖冰外观")]
        public static void Refresh(){
            if(Application.isPlaying)throw new InvalidOperationException("请退出运行后更新湖面。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            bool persist=world.persist;world.persist=false;world.Initialize();var plan=world.Plan;
            string original=world.document.text,folder="../../美术/地区远征-湖冰修正/"+plan.worldId;Directory.CreateDirectory(folder);
            var cam=Camera.main;var position=cam.transform.position;var rotation=cam.transform.rotation;float size=cam.orthographicSize;int mask=cam.cullingMask;
            cam.cullingMask&=~(1<<31);
            var owner=plan.sites.Single(s=>s.id==plan.mineSidings.Single().siteId);
            var start=plan.nature.cells.Where(c=>c.lake).OrderBy(c=>(c.position-owner.position).sqrMagnitude).First();
            var lake=new HashSet<int>();var pending=new Queue<int>();pending.Enqueue(start.id);
            while(pending.Count>0){int id=pending.Dequeue();if(!plan.nature.cells[id].lake||!lake.Add(id))continue;foreach(int n in plan.nature.cells[id].neighbours)pending.Enqueue(n);}
            var bounds=new Bounds(start.position,Vector3.zero);foreach(int id in lake)bounds.Encapsulate(plan.nature.cells[id].position);
            var focus=bounds.center;focus.y=start.lakeSurface;float scale=Mathf.Max(25,Mathf.Max(bounds.size.z*.6f,bounds.size.x*.4f)+8);
            var roots=world.initialRegions.ToDictionary(e=>e.index,e=>e.visual);var extras=new List<GameObject>();
            foreach(var region in plan.regions){
                if(roots.ContainsKey(region.index)||region.origin.x>bounds.max.x+35||region.origin.z>bounds.max.z+35||region.origin.x+plan.Width<bounds.min.x-35||region.origin.z+plan.Depth<bounds.min.z-35)continue;
                var root=new GameObject("临时湖区取景");extras.Add(root);roots.Add(region.index,root);
                var draw=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(draw.MoveNext()){}
            }
            Shot("01-湖面之前",focus,scale);Shot("03-矿镇湖岸之前",owner.position+Vector3.right*12,35);
            string backup=scene+".before-lake-surface";if(!File.Exists(backup))File.Copy(scene,backup);
            var scenery=AssetDatabase.LoadAssetAtPath<AtlasSceneryProfile>(Art+"/LakeScenery.asset");
            if(!scenery){scenery=Object.Instantiate(world.profile.scenery);scenery.name="LakeScenery";AssetDatabase.CreateAsset(scenery,Art+"/LakeScenery.asset");}
            var shader=Shader.Find("Snowrail/Quiet Lake Ice");if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("湖冰材质编译失败。");
            var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"/QuietLakeIce.mat");
            if(!material){material=new Material(shader){name="QuietLakeIce"};AssetDatabase.CreateAsset(material,Art+"/QuietLakeIce.mat");}
            material.SetColor("_IceColor",new Color(.64f,.72f,.75f));material.SetColor("_FrostColor",new Color(.86f,.9f,.91f));material.SetFloat("_CloudScale",24);material.SetFloat("_FrostAmount",.85f);
            scenery.lakeSurface=material;scenery.lakeSnowBands=false;scenery.lakeShoreSnowWidth=.65f;
            world.profile.scenery=scenery;EditorUtility.SetDirty(scenery);EditorUtility.SetDirty(material);EditorUtility.SetDirty(world.profile);world.profile.Validate();
            string meshFolder=Path.GetDirectoryName(scene)+"/LakeSurface-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(meshFolder);AssetDatabase.Refresh();
            foreach(var entry in roots){
                var temp=new GameObject("湖冰替换");var data=world.LoadFacts(entry.Key);
                var draw=RegionAtlasVisuals.BuildTerrain(plan,world.profile,data,world.Field,temp.transform);while(draw.MoveNext()){}
                var old=entry.Value.GetComponentsInChildren<MeshFilter>().Where(f=>Surface(f.name)).ToArray();
                foreach(var f in old)Object.DestroyImmediate(f.gameObject);
                int n=0;foreach(var f in temp.GetComponentsInChildren<MeshFilter>().ToArray()){
                    if(!Surface(f.name)){Discard(f.gameObject);continue;}
                    f.transform.SetParent(entry.Value.transform,false);
                    if(!extras.Contains(entry.Value)){AssetDatabase.CreateAsset(f.sharedMesh,meshFolder+"/"+entry.Key+"-"+n+++".asset");f.GetComponent<AtlasGeneratedMeshOwner>().transient=false;}
                }
                Object.DestroyImmediate(temp);
            }
            Shot("02-湖面之后",focus,scale);Shot("04-矿镇湖岸之后",owner.position+Vector3.right*12,35);
            foreach(var extra in extras){foreach(var f in extra.GetComponentsInChildren<MeshFilter>().ToArray())if(f&&f.GetComponent<AtlasGeneratedMeshOwner>()?.transient==true)Discard(f.gameObject);Object.DestroyImmediate(extra);}
            cam.transform.SetPositionAndRotation(position,rotation);cam.orthographicSize=size;cam.cullingMask=mask;world.persist=persist;
            if(world.document.text!=original)throw new InvalidDataException("湖冰外观不应改写自然或行程数据。");
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("湖冰场景保存失败。");
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\nLake source="+start.id+" cells="+lake.Count+"\nNatural/settlement/rail plan unchanged; retained scene water surfaces only refreshed.\nSnow decals removed; shore snow and quiet ice material saved to candidate source assets.\n"+scene);
            Debug.Log("LAKE_ICE_REFRESH_PASS "+plan.worldId+" lakeCells="+lake.Count);
            void Shot(string name,Vector3 p,float s){if(name.Contains("之前")&&File.Exists(folder+"/"+name+".png"))return;RegionSceneCapture.Frame(cam,p,s);RegionSceneCapture.Capture(cam,folder+"/"+name+".png");}
        }
        static bool Surface(string name)=>name.StartsWith("冻结水面 ")||name.StartsWith("冰上风积雪 ")||name.StartsWith("连片湖冰 ");
        static void Discard(GameObject go){var owner=go.GetComponent<AtlasGeneratedMeshOwner>();if(owner){owner.transient=false;Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(go);}
    }
}
