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
    public static class RecordShelterRoofArt
    {
        const string Folder="Assets/Art/RegionAtlasV02/RouteReports/CutRoof",Output="../../美术/地区远征-记录亭切角雪檐";
        public static void CleanRoofAndCapture(){
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(MaintenanceShelterArt.Folder+"/WeatheredRecordShelter.prefab");
            var old=original.transform.Find("铁皮檐与旧工具").GetComponent<MeshFilter>().sharedMesh;
            var oldVertices=old.vertices;var oldIndices=old.triangles;var obsolete=new HashSet<(Vector3,Vector3,Vector3)>();
            for(int i=0;i<oldIndices.Length;i+=3){var a=oldVertices[oldIndices[i]];var b=oldVertices[oldIndices[i+1]];var c=oldVertices[oldIndices[i+2]];
                if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>=1.9f)obsolete.Add((a,b,c));}
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/铁皮檐与旧工具.asset");var v=saved.vertices;var t=saved.triangles;var builder=new AtlasMesh();int removed=0;
            for(int i=0;i<t.Length;i+=3){var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];if(obsolete.Contains((a,b,c))){removed++;continue;}builder.Triangle(a,b,c);}
            var temp=builder.Build("铁皮檐与旧工具",null,null);var mesh=temp.GetComponent<MeshFilter>().sharedMesh;
            EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);temp.GetComponent<AtlasGeneratedMeshOwner>().transient=false;Object.DestroyImmediate(mesh);Object.DestroyImmediate(temp);
            AssetDatabase.SaveAssets();File.WriteAllText(Output+"/roof-cleanup.txt","Removed overlapping original canopy triangles="+removed+"; retained original tools and new canopy.\n");Capture();
        }
        public static void Install(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            if(AssetDatabase.GetAssetPath(p.reports.shelter).StartsWith(Folder))throw new InvalidOperationException("新雪檐已接入，勿重复安装。");
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var source=Object.Instantiate(p.reports.shelter);source.name="切角雪檐养路亭";
            var changed=new Dictionary<string,Mesh>();
            try{
                var metal=new AtlasMesh();var snow=new AtlasMesh();var rust=new AtlasMesh();
                // Keep every tool, frame and bench vertex. Only the old canopy and its roof seams go.
                Keep(source,"铁皮檐与旧工具",metal,1.9f);Keep(source,"锈夹与框边",rust,1.9f);Keep(source,"檐上残雪",snow,1.9f);
                var corners=new[]{new Vector3(-1.36f,0,-.77f),new Vector3(1.36f,0,-.77f),new Vector3(1.36f,0,.11f),new Vector3(.96f,0,.48f),new Vector3(-.96f,0,.48f),new Vector3(-1.36f,0,.11f)};
                Vector3 Lift(Vector3 v,float extra=0)=>new Vector3(v.x,2.12f+(v.z+.17f)*.19f+extra,v.z);
                var center=Lift(new Vector3(0,0,-.17f));
                for(int i=0;i<6;i++){
                    var a=Lift(corners[i]);var b=Lift(corners[(i+1)%6]);
                    metal.Triangle(center,b,a);metal.Triangle(center-Vector3.up*.055f,a-Vector3.up*.055f,b-Vector3.up*.055f);
                    metal.Quad(a,b,b-Vector3.up*.055f,a-Vector3.up*.055f);
                    float[] cover={.94f,.90f,.64f,.48f,.70f,.91f};
                    snow.Triangle(center+Vector3.up*.065f,Vector3.Lerp(center,b,cover[(i+1)%6])+Vector3.up*.065f,Vector3.Lerp(center,a,cover[i])+Vector3.up*.065f);
                }
                foreach(float x in new[]{-.8f,0f,.8f}){
                    var a=Lift(new Vector3(x,0,-.75f),.025f);var b=Lift(new Vector3(x,0,.45f),.025f);
                    rust.Box((a+b)*.5f,new Vector3(.023f,.025f,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
                }
                Save(metal,"铁皮檐与旧工具");Save(snow,"檐上残雪");Save(rust,"锈夹与框边");
                var prefab=PrefabUtility.SaveAsPrefabAsset(source,Folder+"/RecordShelter.prefab");
                var notes=new List<string>{plan.worldId};
                foreach(var r in plan.reports.Where(r=>!r.dispatchCabinet&&!r.departureBoard)){
                    var entry=world.initialRegions.FirstOrDefault(e=>e.index==r.regionIndex);
                    if(entry==null){notes.Add(r.id+" laterRegion="+r.regionIndex+" sourceConnected=true");continue;}
                    var instance=entry.visual.transform.Find(r.ObjectName+" ["+r.id+"]");
                    Shots(world,r,"before");
                    foreach(var pair in changed)instance.Find(pair.Key).GetComponent<MeshFilter>().sharedMesh=pair.Value;
                    notes.Add(r.id+" initialInstanceUpdated=true");
                }
                p.reports.shelter=prefab;EditorUtility.SetDirty(p.reports);p.reports.Validate();
                Object.DestroyImmediate(source);source=null;AssetDatabase.SaveAssets();
                // Capture never moves the saved camera: Shots restores all camera properties.
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("记录亭保存失败。");
                File.WriteAllLines(Output+"/installed.txt",notes);
            }finally{if(source)Object.DestroyImmediate(source);}
            Capture();Debug.Log("RECORD_SHELTER_ROOF_INSTALLED");
            void Save(AtlasMesh builder,string name){
                var child=source.transform.Find(name);var temp=builder.Build(name,null,child.GetComponent<Renderer>().sharedMaterial);
                var mesh=temp.GetComponent<MeshFilter>().sharedMesh;
                if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>p.reports.footprintRadius||v.y<0))throw new InvalidDataException("雪檐超出原占地。");
                AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");temp.GetComponent<AtlasGeneratedMeshOwner>().transient=false;
                child.GetComponent<MeshFilter>().sharedMesh=mesh;changed.Add(name,mesh);Object.DestroyImmediate(temp);
            }
        }
        public static void Capture(){
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var notes=new List<string>{plan.worldId};
            foreach(var r in plan.reports.Where(r=>!r.dispatchCabinet&&!r.departureBoard)){
                var entry=world.initialRegions.FirstOrDefault(e=>e.index==r.regionIndex);GameObject temp=null;
                try{
                    var root=entry?.visual;
                    if(!root){root=temp=new GameObject("实际记录亭地区取景");var build=RegionAtlasVisuals.Build(plan,p,field.Generate(r.regionIndex),field,root.transform);while(build.MoveNext()){} }
                    var instance=root.transform.Find(r.ObjectName+" ["+r.id+"]");
                    foreach(var f in p.reports.shelter.GetComponentsInChildren<MeshFilter>()){
                        var saved=instance.Find(f.name).GetComponent<MeshFilter>().sharedMesh;
                        if(saved!=f.sharedMesh)throw new InvalidDataException("记录亭源网格不一致。");
                    }
                    Shots(world,r,"after");notes.Add(r.id+" sourceMeshesMatch=true position="+instance.position+" yaw="+r.yaw);
                }finally{if(temp){foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    o.transient=false;var m=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(m))Object.DestroyImmediate(m);
                }Object.DestroyImmediate(temp);}}
            }
            File.WriteAllLines(Output+"/review.txt",notes);Debug.Log("RECORD_SHELTER_SOURCE_MATCHED");
        }
        static void Keep(GameObject source,string name,AtlasMesh target,float roofHeight){
            var mesh=source.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;var v=mesh.vertices;var t=mesh.triangles;
            for(int i=0;i<t.Length;i+=3){var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>=roofHeight)continue;target.Triangle(a,b,c);}
        }
        static void Shots(RegionAtlasWorld world,AtlasReport r,string phase){
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;var state=EditorJsonUtility.ToJson(camera);var position=camera.transform.position;var rotation=camera.transform.rotation;
            string key=r.hazardEdgeId.Replace('/','_');
            try{
                camera.cullingMask&=~(1<<31);
                foreach(float size in new[]{23f,5f}){RegionSceneCapture.Frame(camera,r.position,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+key+"-"+phase+"-"+size+".png");}
                var target=r.position+Vector3.up*1.1f;camera.orthographicSize=2.6f;camera.transform.position=target+Quaternion.Euler(0,r.yaw,0)*new Vector3(2,2,5);camera.transform.LookAt(target);
                RegionSceneCapture.Capture(camera,Output+"/"+key+"-"+phase+"-正面.png");
            }finally{EditorJsonUtility.FromJsonOverwrite(state,camera);camera.transform.SetPositionAndRotation(position,rotation);}
        }
    }
}
