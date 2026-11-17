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
    public static class CottageWearAssets
    {
        public const string Folder=RegionAtlasScene.Art+"/CottageWear";
        public static bool Capturing{get;private set;}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var recipe=AssetDatabase.LoadAssetAtPath<AtlasCottageWearProfile>(Folder+"/Settings.asset");
            if(!recipe){
                recipe=ScriptableObject.CreateInstance<AtlasCottageWearProfile>();
                recipe.darkGlass=AssetDatabase.LoadAssetAtPath<Material>(BuildingWearAssets.Folder+"/ColdDarkWindows.mat");
                recipe.boards=p.landscape.timber;
                recipe.entries=new[]{1,2,3,6,8}.Select(i=>new AtlasBuildingWearEntry{
                    source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/TerraceTown9445/Modules/dwelling"+i+".prefab"),variants=new GameObject[2]}).ToArray();
                AssetDatabase.CreateAsset(recipe,Folder+"/Settings.asset");
            }
            foreach(var entry in recipe.entries)for(int v=0;v<2;v++)entry.variants[v]=Make(recipe,entry.source,v);
            recipe.Validate();EditorUtility.SetDirty(recipe);
            foreach(var rule in p.settlementArt.rules)foreach(var combo in rule.variants){
                int residential=0;bool changed=false;
                foreach(var module in combo.modules){
                    var entry=recipe.entries.FirstOrDefault(e=>e.source==module.prefab||e.variants.Contains(module.prefab));
                    if(entry==null)continue;
                    module.prefab=entry.variants[residential++==0?0:1];changed=true;
                }
                if(changed)EditorUtility.SetDirty(combo);
            }
            AssetDatabase.SaveAssets();Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(AtlasCottageWearProfile recipe,GameObject source,int variant){
            string name=source.name+(variant==0?"-余下暖窗":"-封闭旧屋"),path=Folder+"/"+name+".prefab";
            var root=Object.Instantiate(source);root.name=name;int total=0,warm=0;int part=0;
            try{
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                    var original=filter.sharedMesh;
                    if(original.subMeshCount!=1)throw new InvalidDataException("小屋来源应为单色盘网格："+source.name);
                    var points=original.vertices;var uv=original.uv;var triangles=original.triangles;
                    var candidates=new List<int>();
                    for(int i=0;i<triangles.Length;i+=3)if(Enumerable.Range(0,3).All(k=>(uv[triangles[i+k]]-recipe.windowPaletteUV).sqrMagnitude<recipe.uvTolerance*recipe.uvTolerance))candidates.Add(i);
                    var groups=new List<List<int>>();
                    while(candidates.Count>0){
                        var group=new List<int>{candidates[0]};candidates.RemoveAt(0);
                        for(int j=0;j<group.Count;j++)for(int i=candidates.Count-1;i>=0;i--){
                            int a=group[j],b=candidates[i];
                            if(!Enumerable.Range(0,3).Any(k=>Enumerable.Range(0,3).Any(l=>(points[triangles[a+k]]-points[triangles[b+l]]).sqrMagnitude<.000001f)))continue;
                            group.Add(b);candidates.RemoveAt(i);
                        }
                        groups.Add(group);
                    }
                    // Keep a front-facing window warm so the default sandtable view can read the contrast.
                    groups=groups.OrderBy(g=>{
                        var center=Vector3.zero;foreach(int tri in g)for(int k=0;k<3;k++)center+=points[triangles[tri+k]];
                        return root.transform.InverseTransformPoint(filter.transform.TransformPoint(center/(g.Count*3))).z;
                    }).ToList();
                    total+=groups.Count;int keep=variant==0?Mathf.Min(recipe.warmWindows,groups.Count):0;warm+=keep;
                    var dark=new HashSet<int>(groups.Skip(keep).SelectMany(g=>g));var body=new List<int>();var cold=new List<int>();
                    for(int i=0;i<triangles.Length;i+=3){var list=dark.Contains(i)?cold:body;for(int k=0;k<3;k++)list.Add(triangles[i+k]);}
                    var mesh=Object.Instantiate(original);mesh.name=name;mesh.subMeshCount=2;mesh.SetTriangles(body,0);mesh.SetTriangles(cold,1);
                    string meshPath=Folder+"/"+name+"-"+part+++".asset";
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,meshPath);
                    filter.sharedMesh=mesh;var renderer=filter.GetComponent<MeshRenderer>();renderer.sharedMaterials=new[]{renderer.sharedMaterial,recipe.darkGlass};
                    int boards=Mathf.RoundToInt((groups.Count-keep)*recipe.boardedFraction);
                    foreach(var group in groups.Skip(keep).Take(boards)){
                        var bounds=new Bounds(points[triangles[group[0]]],Vector3.zero);
                        foreach(int tri in group)for(int k=0;k<3;k++)bounds.Encapsulate(points[triangles[tri+k]]);
                        int thin=bounds.size.x<bounds.size.z?0:2;
                        if(bounds.size.y<.05f||bounds.size[thin]>.15f)throw new InvalidDataException("识别到非窗几何："+source.name+" "+bounds);
                        for(int k=0;k<2;k++){
                            var board=GameObject.CreatePrimitive(PrimitiveType.Cube);board.name="小屋旧封板";Object.DestroyImmediate(board.GetComponent<Collider>());
                            board.transform.SetParent(filter.transform,false);board.transform.localPosition=bounds.center+Vector3.up*bounds.size.y*(k==0?-.24f:.24f);
                            var size=bounds.size;size[thin]+=recipe.plankDepth*2;size.y*=.18f;board.transform.localScale=size;
                            board.GetComponent<Renderer>().sharedMaterial=recipe.boards;
                        }
                    }
                }
                if(total<2||warm>1)throw new InvalidDataException("色盘窗户识别不符："+source.name+" windows="+total);
                Debug.Log(name+" windows="+total+" warm="+warm);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
            }finally{Object.DestroyImmediate(root);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-镇村旧屋/"+plan.worldId;Directory.CreateDirectory(folder);
            var recipe=AssetDatabase.LoadAssetAtPath<AtlasCottageWearProfile>(Folder+"/Settings.asset");recipe.Validate();
            var notes=new List<string>{plan.worldId};
            foreach(var e in recipe.entries)foreach(var prefab in e.variants){
                var a=SettlementArtAssets.Bounds(e.source);var b=SettlementArtAssets.Bounds(prefab);
                if((a.center-b.center).sqrMagnitude>.00001f||(a.size-b.size).sqrMagnitude>.00001f)throw new InvalidDataException("小屋原外廓改变："+prefab.name);
                foreach(var f in prefab.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;var uv=mesh.uv;var vertices=mesh.vertices;var tris=mesh.GetTriangles(0);var hot=new List<Vector3>();
                    for(int i=0;i<tris.Length;i+=3)if((uv[tris[i]]-recipe.windowPaletteUV).sqrMagnitude<.0001f)
                        hot.Add(prefab.transform.InverseTransformPoint(f.transform.TransformPoint((vertices[tris[i]]+vertices[tris[i+1]]+vertices[tris[i+2]])/3)));
                    if(hot.Count>0)notes.Add(prefab.name+" warm triangles="+hot.Count+" positions="+string.Join(";",hot)+" material="+f.GetComponent<Renderer>().sharedMaterials[0].name);
                }
            }
            var roots=world.initialRegions.ToDictionary(b=>b.index,b=>b.visual);var temporary=new List<GameObject>();
            var field=new RegionAtlasField(plan,world.profile);
            try{foreach(string scale in new[]{"Town","Village","Dwelling"}){
                var site=plan.sites.Where(s=>s.scale==scale).OrderByDescending(s=>roots.ContainsKey(s.regionIndex)).First();
                foreach(var region in plan.regions){
                    if(roots.ContainsKey(region.index)||site.position.x+52<region.origin.x||site.position.x-52>region.origin.x+plan.Width||
                        site.position.z+52<region.origin.z||site.position.z-52>region.origin.z+plan.Depth)continue;
                    var root=new GameObject("小屋取景 "+region.id);temporary.Add(root);roots.Add(region.index,root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(region.index),field,root.transform);while(build.MoveNext()){}
                }
                var holder=roots[site.regionIndex].transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                int boards=holder.GetComponentsInChildren<MeshRenderer>().Count(r=>r.name=="小屋旧封板");
                if(boards==0)throw new InvalidDataException("实际场景没有接入旧屋："+site.id);
                RegionSceneCapture.Frame(camera,site.position,scale=="Town"?10:7);
                RegionSceneCapture.Capture(camera,folder+"/"+scale+"-近处.png");
                var originals=new List<GameObject>();var hidden=new List<GameObject>();
                try{
                    var modules=world.profile.Template(site.scale,site.livelihood,site.natureCell).modules;
                    for(int i=0;i<modules.Length;i++){
                        var child=holder.GetChild(i);var asset=modules[i].prefab;
                        var entry=recipe.entries.FirstOrDefault(e=>e.variants.Contains(asset));if(entry==null)continue;
                        var old=Object.Instantiate(entry.source,holder);originals.Add(old);
                        old.transform.localPosition=child.localPosition;old.transform.localRotation=child.localRotation;old.transform.localScale=child.localScale;
                        hidden.Add(child.gameObject);child.gameObject.SetActive(false);
                    }
                    RegionSceneCapture.Capture(camera,folder+"/"+scale+"-之前.png");
                }finally{foreach(var old in originals)Object.DestroyImmediate(old);foreach(var g in hidden)g.SetActive(true);}
                RegionSceneCapture.Frame(camera,site.position,23);RegionSceneCapture.Capture(camera,folder+"/"+scale+"-荒野.png");
                notes.Add(site.id+" "+scale+" actual planks="+boards);
            }}finally{foreach(var root in temporary){
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }
                Object.DestroyImmediate(root);
            }}
            File.WriteAllLines(folder+"/result.txt",notes);
        }
    }
}
