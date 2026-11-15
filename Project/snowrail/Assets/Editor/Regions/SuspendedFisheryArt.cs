using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class SuspendedFisheryArt
    {
        const string Folder=RegionAtlasScene.Art+"/SuspendedSupply";
        const string Output="../../美术/地区远征-停用渔场";
        public static bool OnlySupply{get;private set;}
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(SettlementArtAssets.Folder+"/FishRacksAndSmokehouse.prefab");
            if(!original)throw new InvalidDataException("缺少原渔业生产模板");
            // Retained baseline before installing the new source recipe.
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var old=Object.FindObjectOfType<RegionAtlasWorld>();var previous=p.supplyArt;
            var disabled=ScriptableObject.CreateInstance<AtlasSupplyArtProfile>();disabled.enabledLayer=false;
            try{p.supplyArt=disabled;Photos(old,JsonUtility.FromJson<RegionAtlasPlan>(old.document.text),Camera.main);}
            finally{p.supplyArt=previous;Object.DestroyImmediate(disabled);}
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSupplyArtProfile>(Folder+"/Settings.asset");
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasSupplyArtProfile>();AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");}
            var root=new GameObject("停用鱼架与封闭熏房");
            var wood=new AtlasMesh();var iron=new AtlasMesh();var net=new AtlasMesh();var snow=new AtlasMesh();
            void Box(AtlasMesh mesh,float x,float y,float z,float w,float h,float d,float yaw=0,float roll=0)=>mesh.Box(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.Euler(0,yaw,roll));
            void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float size)=>mesh.Box((a+b)*.5f,new Vector3(size,size,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
            try{
                foreach(float x in new[]{-1.8f,.6f})Box(wood,x,1.15f,0,.13f,2.3f,.13f);
                Box(wood,-.6f,2.15f,0,2.7f,.13f,.14f);
                // Broken top attachments, a sagging intact corner and a folded net below.
                for(int k=0;k<5;k++){
                    float x=-1.7f+k*.45f;float y=.48f+.7f*Mathf.Pow((x+.6f)/1.2f,2);
                    Beam(net,new Vector3(x,2.04f,.01f),new Vector3(x,y,.09f),.022f);
                    if(k<4){float xx=x+.45f,yy=.48f+.7f*Mathf.Pow((xx+.6f)/1.2f,2);Beam(net,new Vector3(x,y,.09f),new Vector3(xx,yy,.09f),.022f);}
                }
                for(int k=0;k<4;k++)Box(net,-.75f,.065f+k*.025f,.62f,1.6f,.025f,.045f,12+k*9);
                Box(wood,1.65f,.6f,0,1.15f,1.2f,1.2f);
                Box(iron,1.95f,1.5f,.25f,.18f,.75f,.18f);Box(iron,1.95f,1.90f,.25f,.29f,.05f,.29f);
                Box(iron,1.65f,.52f,-.615f,.7f,.87f,.035f);
                foreach(float sign in new[]{-1f,1f})Box(wood,1.65f,.59f,-.66f,.10f,1.08f,.07f,0,sign*36);
                Box(snow,1.65f,1.25f,0,1.35f,.1f,1.4f);
                Box(wood,-.8f,.22f,1,.9f,.44f,.65f);Box(snow,-.8f,.46f,1,.8f,.06f,.56f);
                Box(snow,-.6f,2.24f,0,2.5f,.04f,.16f);
                Save(wood,"停用作业木架",p.landscape.timber);Save(iron,"封炉铁件",p.impact.rust);Save(net,"垂网与收网",p.landscape.railSteel);Save(snow,"作业积雪",p.landscape.snow);
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/ClosedFishery.prefab");
                cfg.replacements=(cfg.replacements??Array.Empty<AtlasSupplyArtEntry>()).Where(e=>e.operating!=original)
                    .Concat(new[]{new AtlasSupplyArtEntry{operating=original,suspended=prefab}}).ToArray();
                void Save(AtlasMesh mesh,string name,Material material){
                    var go=mesh.Build(name,root.transform,material);var generated=go.GetComponent<MeshFilter>().sharedMesh;string path=Folder+"/"+name+".asset";
                    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(saved){EditorUtility.CopySerialized(generated,saved);Object.DestroyImmediate(generated);go.GetComponent<MeshFilter>().sharedMesh=saved;EditorUtility.SetDirty(saved);}
                    else AssetDatabase.CreateAsset(generated,path);
                    go.GetComponent<AtlasGeneratedMeshOwner>().transient=false;Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());
                }
                // The closure art stays inside the old module support footprint.
                var a=Bounds(original);var b=Bounds(root);
                if(b.min.x<a.min.x-.08f||b.max.x>a.max.x+.08f||b.min.z<a.min.z-.08f||b.max.z>a.max.z+.08f)throw new InvalidDataException("停用模型扩大占地");
            }finally{Object.DestroyImmediate(root);}
            p.supplyArt=cfg;cfg.Validate();EditorUtility.SetDirty(cfg);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlySupply=true;try{RegionAtlasScene.Build();}finally{OnlySupply=false;}
        }
        static Bounds Bounds(GameObject g){var rs=g.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
        static void Photos(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var s=plan.sites.Single(x=>x.id==plan.fallout.closures.First().siteId);
            var field=new RegionAtlasField(plan,world.profile);var preview=new GameObject("停用渔场后续地区预览");
            try{
                var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(s.regionIndex),field,preview.transform);while(build.MoveNext()){}
                string folder=Output+"/"+plan.worldId;Directory.CreateDirectory(folder);
                RegionSceneCapture.Frame(camera,s.position,7);RegionSceneCapture.Capture(camera,folder+"/住户与生产.png");
                RegionSceneCapture.Frame(camera,s.position+new Vector3(-1,0,-.8f),2.7f);RegionSceneCapture.Capture(camera,folder+"/鱼架与熏房.png");
            }finally{Object.DestroyImmediate(preview);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var cfg=world.profile.supplyArt;int replaced=0;cfg.Validate();
            foreach(var s in plan.sites)foreach(var m in world.profile.Template(s.scale,s.livelihood,s.natureCell).modules){
                bool change=cfg.Resolve(plan,s,m.prefab)!=m.prefab;
                if(change&&AtlasFalloutRules.Closure(plan,s.id)==null)throw new InvalidDataException("正常聚落被停用");
                if(change)replaced++;
            }
            if(replaced!=1)throw new InvalidDataException("本种子预期仅替换一处失效渔业生产模块");
            Photos(world,plan,camera);
            File.WriteAllText(Output+"/"+plan.worldId+"/result.txt",plan.worldId+" replacedProductionModules="+replaced+"; source bounds and closure-only resolution checked. Residential modules unchanged; no population claim.");
        }
    }
}
