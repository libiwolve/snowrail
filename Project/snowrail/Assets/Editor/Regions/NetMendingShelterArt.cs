using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class NetMendingShelterArt
    {
        const string Folder=SettlementArtAssets.Folder+"/NetMendingShelters",Output="../../美术/地区远征-住户补网棚";
        public static void ReviseAndCapture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            for(int variant=0;variant<2;variant++){
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/NetShelter-"+variant+".prefab");
                var to=SettlementArtAssets.Bounds(prefab);var source=NetMendingShelterGeometry.Build(p,variant);
                try{
                    var from=SettlementArtAssets.Bounds(source);var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);int count=0;
                    foreach(var f in source.GetComponentsInChildren<MeshFilter>()){
                        var mesh=f.sharedMesh;var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=to.min+Vector3.Scale(vertices[i]-from.min,scale);
                        mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
                        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/shelter-"+variant+"-"+count+++".asset");
                        EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);
                        f.GetComponent<AtlasGeneratedMeshOwner>().transient=false;Object.DestroyImmediate(mesh);
                    }
                }finally{Object.DestroyImmediate(source);}
            }
            AssetDatabase.SaveAssets();CaptureSource();
        }
        public static void CaptureSource(){
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);var notes=new List<string>{plan.worldId};
            foreach(var home in plan.sites.Where(s=>s.inhabitedHousehold&&s.livelihood=="fishing")){
                var root=new GameObject("补网棚源生成取景");try{
                    var build=RegionAtlasVisuals.Build(plan,p,field.Generate(home.regionIndex),field,root.transform);while(build.MoveNext()){}
                    var holder=root.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                    var module=p.Template(home).modules[1];var instance=holder.Cast<Transform>().Single(t=>t.name.StartsWith(module.prefab.name));
                    if(!AssetDatabase.GetAssetPath(module.prefab).StartsWith(Folder))throw new InvalidDataException("住户未读取新棚源模板。");
                    var sourceBounds=AtlasSettlementEdges.ModuleBounds(module);
                    if(sourceBounds.max.magnitude>home.radius+1)throw new InvalidDataException("住户模块范围异常。");
                    foreach(var smoke in holder.GetComponentsInChildren<ParticleSystem>()){smoke.Simulate(4,false,true);smoke.Pause();}
                    var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                    foreach(float size in new[]{23f,5f}){
                        RegionSceneCapture.Frame(camera,home.position,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                        RegionSceneCapture.Capture(camera,Output+"/"+home.id+(size==23?"-after.png":"-after-close.png"));
                    }
                    camera.orthographic=true;camera.orthographicSize=2.7f;camera.aspect=16f/9;
                    var target=instance.position+Vector3.up*.45f;camera.transform.position=target+new Vector3(1.8f,2,-4);camera.transform.LookAt(target);
                    RegionSceneCapture.Capture(camera,Output+"/"+home.id+"-棚下.png");
                    notes.Add(home.id+" source="+AssetDatabase.GetAssetPath(module.prefab)+" anchor="+AtlasHouseholdLayout.Anchor(plan,p,home)+" instanceScale="+instance.localScale+" generatedFromSource=true");
                }finally{foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
                }Object.DestroyImmediate(root);}
            }
            File.WriteAllLines(Output+"/source-capture.txt",notes);Debug.Log("NET_SHELTER_SOURCE_CAPTURE_PASS");
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="Dwelling"&&r.livelihood=="fishing");
            var homes=plan.sites.Where(s=>s.scale=="Dwelling"&&s.livelihood=="fishing").ToArray();
            if(homes.Length==0||homes.Any(s=>world.initialRegions.Any(e=>e.index==s.regionIndex)))throw new InvalidDataException("本工具只更新后续地区住户源组合。");
            Directory.CreateDirectory(Output);Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var notes=new List<string>{plan.worldId};var anchors=homes.Select(s=>AtlasHouseholdLayout.Anchor(plan,p,s)).ToArray();
            var temporary=new List<GameObject>();var holders=new List<Transform>();
            try{
                foreach(var home in homes){
                    var root=new GameObject("补网棚实际地区");temporary.Add(root);var build=RegionAtlasVisuals.Build(plan,p,field.Generate(home.regionIndex),field,root.transform);while(build.MoveNext()){}
                    var holder=root.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");holders.Add(holder);
                    foreach(var smoke in holder.GetComponentsInChildren<ParticleSystem>()){smoke.Simulate(4,false,true);smoke.Pause();}
                    Shot(home,"before",23);Shot(home,"before-close",5);
                }
                var replacements=new Dictionary<GameObject,GameObject>();
                for(int variant=0;variant<rule.variants.Length;variant++){
                    var combo=rule.variants[variant];var module=combo.modules[1];var original=module.prefab;
                    if(AssetDatabase.GetAssetPath(original).StartsWith(Folder))throw new InvalidOperationException("补网棚已接入，请不要重复覆盖制作。");
                    var source=NetMendingShelterGeometry.Build(p,variant);
                    try{
                        var from=SettlementArtAssets.Bounds(source);var to=SettlementArtAssets.Bounds(original);
                        var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);
                        int count=0;foreach(var f in source.GetComponentsInChildren<MeshFilter>()){
                            var mesh=f.sharedMesh;var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]=to.min+Vector3.Scale(v[i]-from.min,scale);
                            mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();
                            AssetDatabase.CreateAsset(mesh,Folder+"/shelter-"+variant+"-"+count+++".asset");
                            var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                        }
                        var after=SettlementArtAssets.Bounds(source);if(Vector3.Distance(to.min,after.min)>.001f||Vector3.Distance(to.max,after.max)>.001f)throw new InvalidDataException("补网棚超出原范围。");
                        var prefab=PrefabUtility.SaveAsPrefabAsset(source,Folder+"/NetShelter-"+variant+".prefab");
                        var suspended=p.supplyArt.replacements.Single(e=>e.operating==original).suspended;
                        p.supplyArt.replacements=p.supplyArt.replacements.Concat(new[]{new AtlasSupplyArtEntry{operating=prefab,suspended=suspended}}).ToArray();
                        replacements.Add(original,prefab);module.prefab=prefab;EditorUtility.SetDirty(combo);
                        notes.Add(combo.name+" old="+AssetDatabase.GetAssetPath(original)+" new="+AssetDatabase.GetAssetPath(prefab)+" sameBounds="+after);
                    }finally{Object.DestroyImmediate(source);}
                }
                for(int i=0;i<homes.Length;i++){
                    var home=homes[i];var holder=holders[i];
                    var module=p.Template(home).modules[1];var old=holder.Cast<Transform>().Single(t=>replacements.Keys.Any(k=>t.name.StartsWith(k.name)));
                    var pos=old.localPosition;var rot=old.localRotation;var scale=old.localScale;Object.DestroyImmediate(old.gameObject);
                    var next=Object.Instantiate(p.supplyArt.Resolve(plan,home,module.prefab),holder);next.transform.localPosition=pos;next.transform.localRotation=rot;next.transform.localScale=scale;
                    if(Vector3.Distance(anchors[i],AtlasHouseholdLayout.Anchor(plan,p,home))>.001f)throw new InvalidDataException("新外观挪动了院内晾架。");
                    Shot(home,"after",23);Shot(home,"after-close",5);
                    notes.Add(home.id+" region="+home.regionIndex+" inhabited="+home.inhabitedHousehold+" template="+p.Template(home).name+" anchorUnchanged=true");
                }
                EditorUtility.SetDirty(p.supplyArt);p.Validate();AssetDatabase.SaveAssets();
                File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("NET_MENDING_SHELTERS_SAVED");
            }finally{
                foreach(var root in temporary){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
                }Object.DestroyImmediate(root);}
            }
            void Shot(AtlasSite home,string suffix,float size){var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                RegionSceneCapture.Frame(camera,home.position,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+home.id+"-"+suffix+".png");}
        }
    }
}
