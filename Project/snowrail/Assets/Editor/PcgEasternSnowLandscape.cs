using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    // Visual working scene: the saved snow world provides the horizon; the east ridge is
    // drawn from the published terrain with the selected short hex faces and original snow palette.
    public static class PcgEasternSnowLandscape
    {
        const string Folder="Assets/LocalSandboxCache/EasternSnowLandscape";
        public const string ScenePath=Folder+"/EastSnowArt.unity";
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_SNOW_ART");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("New isolated art scene required");
                var scene=EditorSceneManager.OpenScene(PcgSnowGroveWorld.ScenePath);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/WhiteWoodland02/SnowGrovePresentation.asset");
                T Copy<T>(T original,string n)where T:ScriptableObject{var o=Object.Instantiate(original);o.name=n;AssetDatabase.CreateAsset(o,Folder+"/"+n+".asset");return o;}
                var p=Copy(source,"SnowLandscape");var world=Copy(source.world,"G1cWorld");
                var ms=Copy((PcgArchiveMapSource)world.mapSource,"G1cArchive");ms.manifestFile="MapArchives/P1G1c/manifest.json";ms.expectedRevision="p1-terrain-e0d104fed6fff10d";
                var settings=Copy(world.settings,"G1cSettings");var layout=Copy((PcgJsonLayoutSource)settings.layoutSource,"G1cLayout");
                layout.railwayFile="P1G1c/long_rail_p1.json";settings.layoutSource=layout;world.mapSource=ms;world.settings=settings;
                world.curveFile="P1G1c/long_rail_curve_p1.json";world.stationFile="P1G1c/long_stations_p1.json";
                var surround=Copy(source.sharedSurface,"SnowWater");surround.world=world;
                var facets=Copy(surround,"EasternHexSlopes");facets.hexFaceBias=.42f;facets.maxHexCornerOffset=.14f;
                facets.surroundings=surround;facets.regionCentre=new Vector2(1800,565);facets.regionInnerRadius=90;facets.regionOuterRadius=132;
                p.world=world;p.sharedSurface=facets;foreach(var o in new ScriptableObject[]{p,facets,surround,world,layout,settings,ms})EditorUtility.SetDirty(o);
                AssetDatabase.SaveAssets();var map=world.LoadMapData();var rail=world.LoadFinalRail(map);world.LoadStations(map,rail);var surface=new MapProtectedSurface(map,facets);
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>(true);boot.enabled=false;
                var streams=Object.FindObjectsOfType<MapStreamController>(true);
                foreach(var s in streams){s.enabled=false;s.detail.enabled=false;}
                // Static painting scene; never start the inherited c76 train over newly drawn terrain.
                var root=new GameObject("东岭 · 雪地与成片树林");int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size);
                var covered=new HashSet<int>();var treesAll=new List<PcgForestTree>();
                for(int r=8;r<=14;r++)for(int c=28;c<=36;c++){
                    int id=r*cols+c;covered.Add(id);int x=c*size,z=r*size;
                    var land=PcgProtectedTerrainGeometry.Detail(surface,x,z,size,map.MinHeight-world.settings.terrain.skirtDepth,"EastSnow"+id);
                    PcgTerrainMeshAppearance.Apply(land,map,p);var normals=new PcgTerrainNormalField(new[]{land});normals.Apply(land);PcgTerrainMeshAppearance.Compact(land);
                    Add(land,p.terrainMaterial);
                    var f=p.vegetation;var trees=PcgForestScatter.Ground(map,PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,settings.biome,f,x,z,size,size),f),f,surface);
                    if(trees.Count>0){Add(PcgWorldForest.Detail(trees,f,"EastTrees"+id),f.nearMaterial);treesAll.AddRange(trees);}
                }
                foreach(var s in streams)foreach(var chunk in s.chunks){
                    string n=Path.GetFileNameWithoutExtension(chunk.relativeFile);
                    bool replaced=(n.StartsWith("Terrain")||n.StartsWith("Forest"))&&int.TryParse(n.Substring(n.Length-4),out int id)&&covered.Contains(id);
                    chunk.overview.enabled=!replaced;
                }
                // Keep the picture cameras independent of the moving train rig.
                var camera=new GameObject("东岭画面").AddComponent<Camera>();camera.aspect=16f/9;camera.nearClipPlane=.09f;camera.farClipPlane=1700;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.80f,.83f);
                foreach(var c in Object.FindObjectsOfType<Camera>(true))if(c!=camera)c.enabled=false;
                void View(Vector3 focus,Vector3 offset,float sizeOrFov,bool ortho,string file){
                    camera.orthographic=ortho;if(ortho)camera.orthographicSize=sizeOrFov;else camera.fieldOfView=sizeOrFov;
                    camera.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                    PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,file+".png"));
                }
                View(new Vector3(1810,13,574),new Vector3(55,104,-104),84,true,"east-ridge");
                var eye=new Vector3(1833.1396f,7.9114f,535.7837f);var side=new Vector3(-.85658f,.012f,.51601f).normalized;
                View(eye+side*75,-side*75,54,false,"train-window");
                View(new Vector3(1810,13,574),new Vector3(55,104,-104),84,true,"overview");
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Cannot save art scene");
                File.WriteAllText(Path.Combine(output,"art.txt"),$"Saved {ScenePath}. Eastern terrain, woodland and water from published G1c with fixed white snow; outside horizon uses existing SnowGroveJourney. East ridge map and train-side eye are actual Unity renders. Art working scene, not runtime acceptance.");
                EditorApplication.Exit(0);
                void Add(Mesh mesh,Material mat){AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");var g=new GameObject(mesh.name);g.transform.SetParent(root.transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=mat;}
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
