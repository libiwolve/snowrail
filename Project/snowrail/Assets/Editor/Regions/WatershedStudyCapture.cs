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
    public static class WatershedStudyCapture
    {
        const string Folder=RegionAtlasScene.Art+"/WatershedStudy";
        [MenuItem("Snowrail/沙盘/制作工具/生成连续山系对照图")]
        public static void Generate(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string latest=File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim();
            var original=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(latest)+"/Atlas.json"));
            var source=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var profile=Install(source);profile.Validate();
            var nature=AtlasNatureGenerator.Generate(profile);
            string output="../../美术/地区远征-连续山系自然框架/"+original.worldId;Directory.CreateDirectory(output);
            string local=RegionAtlasScene.Local+"/WatershedStudy";Directory.CreateDirectory(local);
            File.WriteAllText(local+"/Nature.json",JsonUtility.ToJson(nature));
            File.WriteAllText(output+"/nature-metrics.json",JsonUtility.ToJson(new Comparison{previous=Measure(original.nature),candidate=Measure(nature)},true));
            // Both pictures deliberately omit human layers, so their placement never contradicts the candidate geography.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera=new GameObject("自然框架预览相机").AddComponent<Camera>();camera.orthographic=true;camera.farClipPlane=4000;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.64f,.72f,.77f);
            var sun=new GameObject("工作日光").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.05f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-35,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
            if(!File.Exists(output+"/01-原自然框架.png"))Draw(original.nature,source,"01-原自然框架.png",false);
            Draw(nature,profile,"02-连续山系自然框架.png",true);
            if(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim()!=latest)throw new InvalidDataException("自然预览不得切换主沙盘入口。");
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            File.WriteAllText(output+"/result.txt",original.worldId+"\nCandidate uses same 16-region extent, actual shared fine-hex terrain renderer and natural pipeline. No sites/routes/landmarks migrated, no current world or journey changes. Source candidate Atlas/Nature/Terrain assets are wired; main profile still uses LegacyNoise.\n"+File.ReadAllText(output+"/nature-metrics.json"));
            Debug.Log("WATERSHED_STUDY_PASS "+File.ReadAllText(output+"/result.txt"));
            if(!Application.isBatchMode){EditorSceneManager.OpenScene(latest);EditorUtility.RevealInFinder(Path.GetFullPath(output+"/02-连续山系自然框架.png"));}
            void Draw(AtlasNature terrain,RegionAtlasProfile p,string filename,bool closeup){
                var plan=new RegionAtlasPlan{version=original.version,seed=original.seed,worldId="watershed-study",regionColumns=original.regionColumns,regionRows=original.regionRows,
                    cellColumns=original.cellColumns,cellRows=original.cellRows,hexRadius=original.hexRadius,regions=original.regions,nature=terrain,sites=Array.Empty<AtlasSite>(),legs=Array.Empty<AtlasLeg>()};
                var field=new RegionAtlasField(plan,p);var root=new GameObject("自然框架临时预览");
                try{
                    foreach(var region in plan.regions){
                        var data=field.Generate(region.index);var layer=new GameObject(region.id);layer.transform.SetParent(root.transform,false);
                        var build=RegionAtlasVisuals.BuildTerrain(plan,p,data,field,layer.transform);while(build.MoveNext()){}
                    }
                    float width=plan.Width*plan.regionColumns,depth=plan.Depth*plan.regionRows;
                    camera.orthographic=true;RegionSceneCapture.Frame(camera,new Vector3(width*.5f,6,depth*.5f),Mathf.Max(width/(16f/9),depth*.87f)*.56f);
                    RegionSceneCapture.Capture(camera,output+"/"+filename);
                    if(closeup){
                        var incoming=new int[terrain.cells.Length];foreach(var c in terrain.cells)if(c.river&&c.downstream>=0)incoming[c.downstream]++;
                        var focus=terrain.cells.Where(c=>c.river&&incoming[c.id]>=2&&c.position.x>60&&c.position.z>60&&c.position.x<width-60&&c.position.z<depth-60)
                            .OrderByDescending(c=>c.flow).FirstOrDefault();
                        if(focus!=null){RegionSceneCapture.Frame(camera,focus.position,48);RegionSceneCapture.Capture(camera,output+"/03-干流汇合细格.png");}
                    }
                }finally{
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}
                    Object.DestroyImmediate(root);
                }
            }
        }
        static RegionAtlasProfile Install(RegionAtlasProfile source){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var terrain=AssetDatabase.LoadAssetAtPath<AtlasWatershedProfile>(Folder+"/Terrain.asset");
            if(!terrain){terrain=ScriptableObject.CreateInstance<AtlasWatershedProfile>();AssetDatabase.CreateAsset(terrain,Folder+"/Terrain.asset");}
            var nature=AssetDatabase.LoadAssetAtPath<AtlasNatureProfile>(Folder+"/Nature.asset");
            if(!nature){nature=Object.Instantiate(source.nature);nature.terrainMode=AtlasTerrainMode.WatershedRanges;nature.watershed=terrain;
                nature.riverCatchment=12;nature.headwaterRadius=.6f;nature.followTerrainSlope=true;nature.lakeBasinDepth=3;
                nature.glacierSnowline=30;nature.glacierMeltSupply=.55f;AssetDatabase.CreateAsset(nature,Folder+"/Nature.asset");}
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Folder+"/AtlasCandidate.asset");
            if(!profile){profile=Object.Instantiate(source);profile.nature=nature;AssetDatabase.CreateAsset(profile,Folder+"/AtlasCandidate.asset");}
            AssetDatabase.SaveAssets();return profile;
        }
        [Serializable] sealed class Comparison{public Metrics previous,candidate;}
        [Serializable] sealed class Metrics{
            public int riverCells,lakeCells,visibleHeads,confluences,iceSourcePatches,longestRiverCells;
            public float rainInput,meltInput,minHeight,maxHeight;
            public int[] largestCatchments;
        }
        static Metrics Measure(AtlasNature nature){
            var cells=nature.cells;var m=new Metrics{minHeight=cells.Min(c=>c.bed),maxHeight=cells.Max(c=>c.bed)};
            var incoming=new int[cells.Length];var roots=new Dictionary<int,int>();var basins=new Dictionary<int,int>();
            foreach(var c in cells){
                if(c.river){m.riverCells++;if(c.downstream>=0)incoming[c.downstream]++;}
                if(c.lake)m.lakeCells++;m.rainInput+=c.rainRunoff;m.meltInput+=c.glacierMelt;
                if(c.downstream>=0&&!c.neighbours.Contains(c.downstream))throw new InvalidDataException("汇流跳过相邻格。");
            }
            foreach(var c in cells){
                if(c.river&&incoming[c.id]==0)m.visibleHeads++;if(c.river&&incoming[c.id]>=2)m.confluences++;
                var chain=new List<int>();int at=c.id;
                while(!roots.ContainsKey(at)&&cells[at].downstream>=0){chain.Add(at);at=cells[at].downstream;if(chain.Count>cells.Length)throw new InvalidDataException("排水存在环。");}
                int sink=roots.TryGetValue(at,out int known)?known:at;roots[at]=sink;foreach(int i in chain)roots[i]=sink;
                basins[sink]=basins.TryGetValue(sink,out int count)?count+1:1;
                if(c.river&&incoming[c.id]==0){int length=0;at=c.id;while(at>=0&&cells[at].river){length++;at=cells[at].downstream;}m.longestRiverCells=Mathf.Max(m.longestRiverCells,length);}
            }
            var unseen=new HashSet<int>(cells.Where(c=>c.glacierCover>=.01f).Select(c=>c.id));
            while(unseen.Count>0){m.iceSourcePatches++;var queue=new Queue<int>();int first=unseen.First();unseen.Remove(first);queue.Enqueue(first);
                while(queue.Count>0){int i=queue.Dequeue();foreach(int j in cells[i].neighbours)if(unseen.Remove(j))queue.Enqueue(j);}}
            var input=cells.Select(c=>c.rainRunoff+c.glacierMelt).ToArray();foreach(var c in cells)if(c.downstream>=0)input[c.downstream]+=c.flow;
            foreach(var c in cells)if(Mathf.Abs(input[c.id]-c.flow)>Mathf.Max(.002f,c.flow*.00001f))throw new InvalidDataException("汇流输入不一致。");
            m.largestCatchments=basins.Values.OrderByDescending(n=>n).Take(8).ToArray();return m;
        }
    }
}
