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
    public static class RidgeOutcropStudy
    {
        public const string Output="../../美术/地区远征-林外露岩";
        static readonly string[] Names={"坡地露岩","露岩积雪"};
        public static void Preview()=>Work(false,false);
        public static void Install()=>Work(true,false);
        public static void Review()=>Work(false,true);
        static void Work(bool install,bool review){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部后台制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);profile.scenery.Validate(plan.nature.biomeNames.Length);
            if(!profile.scenery.ridgeRockArt||!profile.scenery.ridgeRockArt.enabledLayer)throw new InvalidDataException("露岩外观未接线。");
            var field=new RegionAtlasField(plan,profile);var roots=new List<GameObject>();
            var notes=new List<string>{plan.worldId,"Static authoring views; initial regions only; original placement retained."};
            var pairs=new List<(MeshFilter saved,MeshFilter fresh)>();var stones=new List<Vector3>();
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            try{
                foreach(var entry in world.initialRegions){
                    var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                    var positions=data.cells.Where(c=>AtlasSceneryView.At(plan,profile,data,field,c)==AtlasAccent.RidgeStone)
                        .Select(c=>plan.CellPosition(data.index,c.column,c.row,c.height)).ToArray();stones.AddRange(positions);
                    var root=new GameObject("露岩源对照");roots.Add(root);AtlasSceneryView.Build(plan,profile,data,field,root.transform);
                    foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                        var saved=entry.visual.transform.Find(f.name)?.GetComponent<MeshFilter>();
                        if(!saved)throw new InvalidDataException("找不到原景物："+f.name);
                        if(!Names.Contains(f.name)){
                            Equal(saved.sharedMesh,f.sharedMesh);f.gameObject.SetActive(false);continue;
                        }
                        foreach(var v in f.sharedMesh.vertices){
                            var p=positions.OrderBy(q=>new Vector2(q.x-v.x,q.z-v.z).sqrMagnitude).First();
                            if(new Vector2(p.x-v.x,p.z-v.z).magnitude>plan.hexRadius*.86f||v.y<p.y-.001f||v.y>p.y+plan.hexRadius*.87f)
                                throw new InvalidDataException("露岩离开原支撑格。");
                        }
                        pairs.Add((saved,f));f.gameObject.SetActive(false);
                        if(review)Equal(saved.sharedMesh,f.sharedMesh);
                    }
                    notes.Add("region="+entry.index+" originalRidgeCells="+positions.Length+" iceAndRiverMeshesUnchanged=true");
                }
                var candidates=stones.Where(p=>field.RailDistance(p)<30&&p.x>48&&p.x<plan.Width*2-48&&p.z>48&&p.z<plan.Depth*2-48).ToArray();
                if(candidates.Length==0)throw new InvalidDataException("没有适合的沿轨露岩样段。");
                var first=candidates.OrderByDescending(p=>stones.Count(q=>AtlasTracePlanner.Horizontal(p,q)<13)).First();
                var second=candidates.Where(p=>AtlasTracePlanner.Horizontal(p,first)>80)
                    .OrderByDescending(p=>stones.Count(q=>AtlasTracePlanner.Horizontal(p,q)<13)).First();
                var focuses=new[]{first,second};
                if(!review&&!install)Shots("before");
                if(install){
                    string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path);
                    foreach(var pair in pairs){
                        string path=folder+"/ridge-facets-"+pair.saved.GetInstanceID()+".asset";
                        if(AssetDatabase.LoadMainAssetAtPath(path))throw new IOException("不能覆盖已有网格："+path);
                        var mesh=Object.Instantiate(pair.fresh.sharedMesh);AssetDatabase.CreateAsset(mesh,path);
                        pair.saved.sharedMesh=mesh;
                    }
                    // Remove temporary comparison roots before serializing the retained scene.
                    Cleanup();AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("露岩保存失败。");
                }else if(!review){foreach(var pair in pairs){pair.saved.gameObject.SetActive(false);pair.fresh.gameObject.SetActive(true);}}
                Shots(review?"saved":"after");
                foreach(var f in focuses)notes.Add("focus="+f.ToString("F5")+" railDistance="+field.RailDistance(f));
                File.WriteAllLines(Output+"/"+(review?"review":install?"installed":"preview")+".txt",notes);
                Debug.Log(review?"RIDGE_SOURCE_MATCHED":install?"RIDGE_FACETS_INSTALLED":"RIDGE_FACETS_PREVIEWED");
                void Shots(string phase){
                    for(int i=0;i<focuses.Length;i++)foreach(float size in new[]{23f,7f}){
                        RegionSceneCapture.Frame(camera,focuses[i],size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                        RegionSceneCapture.Capture(camera,Output+"/"+phase+"-"+i+"-"+size+".png");
                    }
                }
            }finally{Cleanup();}
            void Cleanup(){foreach(var root in roots){if(!root)continue;foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                o.transient=false;var mesh=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
            }Object.DestroyImmediate(root);}roots.Clear();}
        }
        static void Equal(Mesh a,Mesh b){
            if(!a.vertices.SequenceEqual(b.vertices)||!a.triangles.SequenceEqual(b.triangles)||!a.normals.SequenceEqual(b.normals))
                throw new InvalidDataException("景物源网格不一致："+a.name);
        }
    }
}
