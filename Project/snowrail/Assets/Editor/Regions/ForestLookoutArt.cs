using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class ForestLookoutArt
    {
        public const string Id="forest-lookout",Folder=AtlasTraceAssets.Folder+"/ForestLookout";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild()
        {
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(Folder+"/Rule.asset");
            if(!rule){
                rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id=Id;rule.displayName="林区旧瞭望塔";
                rule.condition=AtlasTraceCondition.ForestLookout;rule.afterFixedPlaces=true;rule.useRemainingSpace=true;rule.priority=-20;
                rule.minimumForest=.2f;rule.minimumAltitude=18;rule.maximumSlope=.75f;rule.maximumFootprintRelief=3.2f;
                rule.radius=3.2f;rule.railDistance=new Vector2(10,110);rule.settlementDistance=new Vector2(40,170);rule.probability=1;
                rule.scenario="林业聚落附近的高地留着旧瞭望塔。观察台缺了半边顶棚，梯档断落，旧林区索引板还留在台下。这里曾用于巡视林地，后来无人维护。";
                rule.explorationHooks=new[]{"old-forest-index","abandoned-watch-post","missing-patrol-log"};
                rule.variants=new[]{Make(p,0),Make(p,1)};AssetDatabase.CreateAsset(rule,Folder+"/Rule.asset");
            }
            rule.afterSettlements=true;rule.maximumFootprintRelief=3.2f;rule.probability=1;EditorUtility.SetDirty(rule);
            if(!p.traces.rules.Contains(rule)){p.traces.rules=p.traces.rules.Concat(new[]{rule}).ToArray();EditorUtility.SetDirty(p.traces);}
            p.Validate();AssetDatabase.SaveAssets();
            // Preview only this added rule against the retained facts and occupied places.
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim()),"Atlas.json")));
            var rules=p.traces.rules;
            try{p.traces.rules=new[]{rule};AtlasTracePlanner.PopulateAfterSettlements(plan,p);}
            finally{p.traces.rules=rules;}
            int hits=plan.traces.Count(t=>t.ruleId==Id);Debug.Log("FOREST_LOOKOUT_PREVIEW count="+hits);
            if(hits==0)throw new InvalidDataException("现有地图没有符合条件的瞭望塔位置，保留当前场景。");
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        internal static GameObject Make(RegionAtlasProfile p,int variant)
        {
            string stem="旧瞭望塔-"+variant;var root=new GameObject(stem);
            var wood=new AtlasMesh();var metal=new AtlasMesh();var snow=new AtlasMesh();var board=new AtlasMesh();
            Vector3 Ring(int i,float radius,float y){float a=i*Mathf.PI/3;return new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius);}
            try{
                // Six-sided observation platform and splayed braced supports.
                for(int i=0;i<6;i++){
                    int j=(i+1)%6;var foot=Ring(i,1.55f,.08f);var top=Ring(i,1.08f,3.65f);
                    Beam(wood,foot,top,.16f);
                    if(i!=4){Beam(wood,Ring(i,1.48f,.55f),Ring(j,1.15f,3.05f),.09f);Beam(wood,Ring(j,1.48f,.55f),Ring(i,1.15f,3.05f),.09f);}
                    Beam(wood,Ring(i,1.35f,3.60f),Ring(j,1.35f,3.60f),.12f);
                    Beam(wood,Ring(i,1.25f,3.65f),Ring(i,1.25f,i==(variant==0?1:2)?4.16f:4.55f),.10f);
                    if(i!=(variant==0?1:2)&&i!=4){
                        Beam(wood,Ring(i,1.25f,4.5f),Ring(j,1.25f,4.5f),.085f);
                        Beam(wood,Ring(i,1.25f,4.05f),Ring(j,1.25f,4.05f),.065f);
                    }
                    if(i<3){
                        // Half a shallow hexagonal roof survives; the other half is open sky.
                        Beam(wood,Ring(i,1.1f,3.65f),Ring(i,1.1f,5.25f),.10f);
                        metal.Triangle(new Vector3(0,5.68f,0),Ring(j,1.5f,5.22f),Ring(i,1.5f,5.22f));
                        metal.Triangle(new Vector3(0,5.68f,0),Ring(i,1.5f,5.22f),Ring(j,1.5f,5.22f));
                        snow.Triangle(new Vector3(0,5.73f,0),Ring(j,1.44f,5.29f),Ring(i,1.44f,5.29f));
                    }
                    // Exposed rafters retain the hexagonal roof outline where the sheet metal has gone.
                    if(i!=4)Beam(wood,Ring(i,1.1f,5.22f),new Vector3(0,5.68f,0),.075f);
                    metal.Box(Ring(i,1.53f,.25f),new Vector3(.22f,.17f,.22f),Quaternion.Euler(0,-i*60,0));
                }
                LookoutWeatheringGeometry.Add(wood,metal,snow,variant);
                foreach(float x in new[]{-.33f,.33f})Beam(wood,new Vector3(x,.08f,-2.1f),new Vector3(x,3.8f,-1.08f),.09f);
                for(int i=0;i<10;i++)if(i!=(variant==0?3:6)&&i!=(variant==0?7:2)){
                    float t=(i+.4f)/10;Beam(wood,new Vector3(-.33f,.08f+3.72f*t,-2.1f+1.02f*t),new Vector3(.33f,.08f+3.72f*t,-2.1f+1.02f*t),.07f);
                }
                // A faded index board hints at former patrol work, without granting information automatically.
                wood.Box(new Vector3(1.9f,.75f,-.65f),new Vector3(.10f,1.5f,.12f),Quaternion.identity);
                board.Box(new Vector3(1.9f,1.16f,-.68f),new Vector3(.78f,.48f,.07f),Quaternion.Euler(0,-10,-5));
                for(int i=0;i<3;i++)metal.Box(new Vector3(1.69f+i*.18f,1.16f,-.73f),new Vector3(.04f,.26f-i*.055f,.025f),Quaternion.Euler(0,-10,-5));
                foreach(int i in new[]{0,1})wood.Box(new Vector3(-1.9f+i*.35f,.10f,.25f+i*.34f),new Vector3(.14f,.09f,1.15f),Quaternion.Euler(0,22+i*17,0));
                snow.Box(new Vector3(-1.9f,.16f,.22f),new Vector3(.11f,.035f,.7f),Quaternion.Euler(0,22,0));
                Save(wood,"塔架与断梯",p.landscape.timber);Save(metal,"残顶与旧标记",p.landscape.railSteel);
                Save(snow,"塔顶残雪",p.landscape.snow);Save(board,"褪色索引板",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/FadedCanvas.mat"));
                var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+stem+".prefab");
                return existing?existing:PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+stem+".prefab");
                void Save(AtlasMesh m,string name,Material material){
                    if(!material)throw new InvalidDataException("瞭望塔材质缺失："+name);
                    var go=m.Build(name,root.transform,material);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>3.2f||v.y<-.01f))throw new InvalidDataException("瞭望塔外观超出占地。");
                    string path=Folder+"/"+stem+"-"+name+".asset";var existingMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existingMesh){existingMesh.Clear();existingMesh.indexFormat=mesh.indexFormat;existingMesh.vertices=mesh.vertices;
                        existingMesh.triangles=mesh.triangles;existingMesh.normals=mesh.normals;existingMesh.RecalculateBounds();
                        EditorUtility.SetDirty(existingMesh);go.GetComponent<MeshFilter>().sharedMesh=existingMesh;Object.DestroyImmediate(mesh);}
                    else AssetDatabase.CreateAsset(mesh,path);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
    }
}
