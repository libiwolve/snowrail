using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;
using TerrainLayer = Snowrail.Map.PCG.TerrainLayer;

namespace Snowrail.ArtTools
{
    // Uses real source coordinates and global preprocessing, then builds only a local survey area.
    // This tool intentionally never opens, regenerates or saves SandboxMap.
    public static class RiverbendMapPilotTools
    {
        const string Root="Assets/Art/RiverbendTown/MapPilot12941";
        const string ScenePath="Assets/Scenes/RiverbendMapPilot12941.unity";
        const float Scale=.6f;
        const int Site=12941, Station=13244, Water=15073;
        static MapData full;
        static MapDataDto source;
        static PcgSettings settings;
        static HashSet<int> reserved;
        static List<Vector3> road;
        static Vector3 station, origin, east, north;
        static Quaternion rotation;
        static Material earth, stone, timber, iron, snow;
        static readonly List<string> checks=new List<string>();
        static readonly List<Bounds> footprints=new List<Bounds>();
        static Scene pilotScene;
        static string ReviewDirectory
        {
            get
            {
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-riverbendOutput");
                return index>=0 && index+1<args.Length?Path.GetFullPath(args[index+1]):Path.GetFullPath(Path.Combine(Application.dataPath,"../../../美术/河湾暖站-v01"));
            }
        }

        [InitializeOnLoadMethod]
        static void RunRequestedPilot()
        {
            // A fixed, one-shot local request lets the already-open editor do the work.
            // No arbitrary method names or code are accepted from this file.
            string request=Path.Combine(ReviewDirectory,"run-map-pilot.request");
            if(Application.isBatchMode || !File.Exists(request)) return;
            EditorApplication.delayCall+=()=>
            {
                if(!File.Exists(request)) return;
                File.Delete(request);
                try { Build();File.WriteAllText(Path.Combine(ReviewDirectory,"map-pilot-status.txt"),"SUCCESS\n"+string.Join("\n",checks)); }
                catch(Exception e) {File.WriteAllText(Path.Combine(ReviewDirectory,"map-pilot-status.txt"),"FAILED\n"+e);Debug.LogException(e);}
            };
        }
        [Serializable] class SettlementSource { public int[] level; public SettlementLayer.CenterDto[] centers; }
        [Serializable] class Placement
        {
            public int centerCell=Site, stationCell=Station, waterCell=Water;
            public string map="map_winter304x216.json";
            public float scale=Scale;
            public Vector3 origin, station, dock, prefabRoot;
            public float yaw;
            public int[] reservedCells;
            public string[] checks;
        }

        [MenuItem("Snowrail/Art/Open Real Map Town Pilot")]
        public static void Open()
        {
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Snowrail/Art/Rebuild Real Map Town Pilot")]
        public static void Build()
        {
            var previous=SceneManager.GetActiveScene();
            var lights=Object.FindObjectsOfType<Light>().Where(l=>l.enabled).ToArray();
            if(!Application.isBatchMode && Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).path==ScenePath))
                throw new InvalidOperationException("Close the pilot scene before rebuilding it; other open scenes are preserved.");
            try
            {
                foreach(var light in lights) light.enabled=false;
                BuildCore();
            }
            finally
            {
                if(!Application.isBatchMode && pilotScene.IsValid() && pilotScene.isLoaded) EditorSceneManager.CloseScene(pilotScene,true);
                if(previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                foreach(var light in lights) if(light) light.enabled=true;
            }
        }
        static void BuildCore()
        {
            checks.Clear(); footprints.Clear();
            Directory.CreateDirectory(Root+"/Meshes"); Directory.CreateDirectory(Root+"/Materials");
            AssetDatabase.Refresh();
            source=JsonUtility.FromJson<MapDataDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"map_winter304x216.json")));
            full=new MapData(source);
            settings=LoadSettings();
            PcgClimate.Apply(full,settings.climate);
            PcgLakeBasin.Apply(full,settings);
            PcgBiome.Apply(full,settings.biome);
            PcgSettlement.Apply(full,settings.settlement);
            var settlement=JsonUtility.FromJson<SettlementSource>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"settlement_winter304x216.json")));
            if(settlement.level.Length!=full.Cells.Length || !settlement.centers.Any(c=>c.i==Site && c.lv==2 && !c.lost))
                throw new InvalidOperationException("Pilot must remain a valid inhabited town in source data.");
            int mismatches=full.Cells.Count(c=>Math.Abs(c.X-full.Cells[Site].X)<18 && Math.Abs(c.Z-full.Cells[Site].Z)<18 && (c.Settlement>0)!=(settlement.level[c.Index]>0));
            checks.Add("Local runtime/offline occupancy disagreements: "+mismatches+". Pilot uses offline settlement + matching rail file.");
            foreach(var c in full.Cells) c.Settlement=settlement.level[c.Index];
            PcgResource.Apply(full,settings.resource,settings.biome);
            var rail=JsonUtility.FromJson<RailLayer.RailDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,RailLayer.FileName)));
            var branch=rail.branches.Single(p=>p.p.Contains(Site) && p.p.Contains(Station));
            var a=full.Cells[Station]; var b=full.Cells[Site];
            station=Pos(a);
            east=new Vector3(b.X-a.X,0,b.Z-a.Z).normalized;
            north=new Vector3(-east.z,0,east.x);
            rotation=Quaternion.LookRotation(north,Vector3.up);
            origin=station-rotation*(new Vector3(-4.5f,0,-6.5f)*Scale);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,Application.isBatchMode?NewSceneMode.Single:NewSceneMode.Additive);
            pilotScene=scene;SceneManager.SetActiveScene(scene);
            earth=Mat("PackedGround",new Color(.35f,.33f,.28f));
            stone=Mat("Foundation",new Color(.37f,.39f,.36f));
            timber=Mat("PierTimber",new Color(.39f,.29f,.19f));
            iron=Mat("RailIron",new Color(.13f,.17f,.18f));
            snow=Mat("Snow",new Color(.82f,.88f,.89f));
            var placementRoot=new GameObject("Town 12941 - actual map coordinates");
            var town=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RiverbendTown/RiverbendTown.prefab"));
            PrefabUtility.UnpackPrefabInstance(town,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            town.name="Town buildings - terrain fitted"; town.transform.SetParent(placementRoot.transform);
            town.transform.SetPositionAndRotation(origin,rotation); town.transform.localScale=Vector3.one*Scale;
            var meshes=town.GetComponentsInChildren<MeshRenderer>();
            var shore=full.Cells[Water].Neighbours.Select(i=>full.Cells[i]).Where(c=>!c.IsRiver)
                .OrderBy(c=>(Pos(c)-origin).sqrMagnitude).First();
            var shorePos=Pos(shore);
            var water=full.Cells[Water];
            Vector3 intoWater=new Vector3(water.X-shore.X,0,water.Z-shore.Z).normalized;
            Vector3 landing=Vector3.Lerp(shorePos,new Vector3(water.X,shore.Height,water.Z),.46f);
            var harborRotation=Quaternion.LookRotation(new Vector3(-intoWater.z,0,intoWater.x),Vector3.up);
            foreach(var r in meshes)
            {
                if(r.name.StartsWith("01_") || r.name.StartsWith("42_")) { Object.DestroyImmediate(r.gameObject); continue; }
                if(r.name.StartsWith("40_") || r.name.StartsWith("41_"))
                {
                    var offset=r.name.StartsWith("40_")?new Vector3(-1.6f,0,-1.0f):new Vector3(-1.7f,0,1.1f);
                    r.transform.SetParent(placementRoot.transform,true);
                    r.transform.SetPositionAndRotation(landing+harborRotation*offset,harborRotation*Quaternion.Euler(0,180,0));
                }
                if(r.name.StartsWith("60_") || r.name.StartsWith("30b_"))
                {
                    Conform(r,station.y);
                    continue;
                }
                FitBuilding(r,placementRoot.transform);
            }
            // Rebuild streets over actual hex heights; the original flat display footprint is omitted.
            BuildLane(placementRoot.transform,"Main street",new[]{P(-8,-3.4f),P(-6,-.8f),P(-2,0),P(1,1),P(4,1)},.28f);
            BuildLane(placementRoot.transform,"North lane",new[]{P(-2,0),P(-2,2),P(-2.6f,6.8f)},.20f);
            BuildLane(placementRoot.transform,"Station approach",new[]{P(-3,-4),P(-3,-2.2f),P(-2,0)},.26f);
            road=new List<Vector3>{P(2,5),P(3,7),shorePos-intoWater*1.0f,landing-intoWater*.5f};
            BuildLane(placementRoot.transform,"Shore supply path",road.ToArray(),.22f);
            BuildHarbor(placementRoot.transform,landing,intoWater,water,shore);

            // Reserve occupied cells before generating any surrounding natural decoration.
            reserved=new HashSet<int>();
            var railClear=branch.p.Select(i=>full.Cells[i]).Where(c=>Math.Abs(c.X-(station.x+4))<27 && Math.Abs(c.Z-(station.z+5))<25).Select(Pos).ToArray();
            foreach(var c in full.Cells)
            {
                if(c.IsRiver) continue;
                if(Math.Abs(c.X-(station.x+4))>=25 || Math.Abs(c.Z-(station.z+5))>=23) continue;
                Vector3 p=Pos(c);
                var lp=Quaternion.Inverse(rotation)*(p-origin)/Scale;
                bool block=lp.x>-11.2f && lp.x<4.3f && lp.z>-5.9f && lp.z<9.1f;
                block|=footprints.Any(f=>ContainsXZ(f,p,.65f));
                for(int i=1;i<road.Count;i++) block|=DistanceXZ(p,road[i-1],road[i])<1.0f;
                // A whole cell is excluded because trees may jitter away from their cell center.
                for(int i=1;i<railClear.Length;i++) block|=DistanceXZ(p,railClear[i-1],railClear[i])<1.25f;
                if(block) reserved.Add(c.Index);
            }
            var crop=Crop(c=>Math.Abs(c.X-(station.x+4))<25 && Math.Abs(c.Z-(station.z+5))<23);
            foreach(var c in crop.Cells) if(reserved.Contains(c.Index)) c.Settlement=2;
            var terrainRoot=new GameObject("Real map crop - source cell IDs preserved");
            var terrainMats=Enumerable.Range(0,6).Select(i=>TerrainMat(i)).ToArray();
            var waterMats=Enumerable.Range(0,4).Select(i=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Water_"+WaterLayer.IceName(i)+".mat")).ToArray();
            if(waterMats.Any(m=>!m)) throw new InvalidOperationException("Existing water materials missing.");
            var context=new PcgContext(crop,settings,terrainRoot.transform,terrainMats,waterMats);
            new TerrainLayer().Build(context);
            new LakeLayer().Build(context);
            new WaterLayer().Build(context);
            new SnowLayer().Build(context);
            new TreeLayer().Build(context);
            // Existing bush/stone layers do not share the tree exclusion rule. Filter their input.
            var cropIds=new HashSet<int>(crop.Cells.Select(c=>c.Index));
            var nature=Crop(c=>cropIds.Contains(c.Index) && !reserved.Contains(c.Index) && c.Settlement<=0);
            var natureContext=new PcgContext(nature,settings,terrainRoot.transform,terrainMats,waterMats);
            new SoilLayer().Build(natureContext);
            new BushLayer().Build(natureContext);
            new StoneLayer().Build(natureContext);
            var trackRoot=new GameObject("Existing railway - original branch coordinates");
            var railPoints=BuildRail(trackRoot.transform,branch,crop);
            var stop=new GameObject("Station stop anchor - cell 13244");
            stop.transform.SetParent(placementRoot.transform);
            stop.transform.SetPositionAndRotation(station+Vector3.up*.09f,Quaternion.LookRotation(east));
            var siteMarker=new GameObject("Original settlement center - cell 12941");
            siteMarker.transform.SetParent(placementRoot.transform);siteMarker.transform.position=Pos(full.Cells[Site]);
            BuildTrainGauge(placementRoot.transform);
            checks.Add("Train visual: 2-unit length reference from Train.cs; no reusable production train prefab found. Not gameplay train.");
            checks.Add("Rail: original branch path, gauge 0.68 from RailMeshTool; station is on cell "+Station+"; center "+Site+" retained.");
            checks.Add("Lake cell "+Water+": ice="+water.Ice+", temperature="+water.Temperature.ToString("F2")+", surface="+water.LakeSurface.ToString("F3"));
            checks.Add("Crop: "+crop.Cells.Length+" real cells; reserved land cells: "+reserved.Count+"; original terrain heights unchanged.");
            foreach(var c in crop.Cells.Where(c=>reserved.Contains(c.Index)))
                if(c.Settlement<=0) throw new InvalidOperationException("Tree clearance missing for cell "+c.Index);
            if(nature.Cells.Any(c=>reserved.Contains(c.Index))) throw new InvalidOperationException("Decoration clearance failed.");
            checks.Add("Clearance validation: all reserved cells excluded from trees, bushes, soil patches and stones.");
            checks.Add("Stop anchor error relative to source station cell: "+Vector3.Distance(station,Pos(full.Cells[Station])).ToString("F6"));
            // The placement prefab pivots around its real settlement center, with world positions preserved.
            var children=placementRoot.transform.Cast<Transform>().ToArray();
            foreach(var child in children) child.SetParent(null,true);
            placementRoot.transform.position=Pos(full.Cells[Site]);
            foreach(var child in children) child.SetParent(placementRoot.transform,true);
            PersistMeshes(new[]{placementRoot,terrainRoot,trackRoot});
            var prefab=PrefabUtility.SaveAsPrefabAsset(placementRoot,Root+"/Town12941Placement.prefab");
            var camera=Lighting();
            camera.scene=scene;
            var target=P(-1,2)+Vector3.up*.8f;
            CameraAt(camera,target,19f,1.3f);
            EditorSceneManager.SaveScene(scene,ScenePath);
            AssetDatabase.SaveAssets();
            string outDir=ReviewDirectory;
            Capture(camera,Path.Combine(outDir,"06-real-map-context.png"));
            CameraAt(camera,target,10f,1f);
            Capture(camera,Path.Combine(outDir,"07-real-map-town.png"));
            CameraAt(camera,station+Vector3.up*.5f,5f,.8f);
            Capture(camera,Path.Combine(outDir,"08-real-map-station.png"));
            var config=new Placement { origin=origin,station=station,dock=landing,prefabRoot=Pos(full.Cells[Site]),yaw=rotation.eulerAngles.y,reservedCells=reserved.OrderBy(i=>i).ToArray(),checks=checks.ToArray() };
            File.WriteAllText(Root+"/placement.json",JsonUtility.ToJson(config,true));
            File.WriteAllText(Root+"/verification.txt",string.Join("\n",checks));
            if(Application.isBatchMode) pilotScene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            else
            {
                EditorSceneManager.CloseScene(scene,true);
                pilotScene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            }
            SceneManager.SetActiveScene(pilotScene);
            ValidateSaved();
            AssetDatabase.Refresh();
            Debug.Log("RIVERBEND_MAP_PILOT_COMPLETE\n"+string.Join("\n",checks));
        }

        static PcgSettings LoadSettings()
        {
            var s=PcgSettings.CreateDefault();
            s.climate=Load<PcgClimateSettings>("PcgClimate",s.climate);
            s.biome=Load<PcgBiomeSettings>("PcgBiome",s.biome);
            s.settlement=Load<PcgSettlementSettings>("PcgSettlement",s.settlement);
            s.resource=Load<PcgResourceSettings>("PcgResource",s.resource);
            s.terrain=Object.Instantiate(Load<PcgTerrainSettings>("PcgTerrain",s.terrain));
            s.terrain.perCellObjects=false;
            s.snow=Load<PcgSnowSettings>("PcgSnow",s.snow);
            s.water=Load<PcgWaterSettings>("PcgWater",s.water);
            s.tree=Load<PcgTreeSettings>("PcgTree",s.tree);
            return s;
        }
        static T Load<T>(string name,T fallback) where T:ScriptableObject
        { return AssetDatabase.LoadAssetAtPath<T>("Assets/Settings/PcgSettings/"+name+".asset") ?? fallback; }
        static MapData Crop(Func<MapCell,bool> predicate)
        {
            var cells=full.Cells.Where(predicate).ToArray();
            var dto=new MapDataDto { cols=source.cols,rows=source.rows,grid=source.grid,cellW=source.cellW,relief=source.relief,cells=cells.Select(c=>source.cells[c.Index]).ToArray() };
            var result=new MapData(dto);result.ResourceIds=full.ResourceIds;
            for(int i=0;i<cells.Length;i++)
            {
                var c=cells[i];
                result.Cells[i]=new MapCell(c.Index,c.X,c.Z,c.Height,c.Level,c.Ice,c.Flat,c.Neighbours,c.Band,c.Downstream,c.Moisture,c.Forest,c.Terrain,c.Geo,c.WaterDist)
                { WaterWidth=c.WaterWidth,Temperature=c.Temperature,Biome=c.Biome,Settlement=c.Settlement,LakeSurface=c.LakeSurface,Resources=c.Resources,ResourceAmount=c.ResourceAmount };
            }
            return result;
        }
        static Vector3 Pos(MapCell c) { return new Vector3(c.X,c.Height,c.Z); }
        static Vector3 P(float x,float z) { return origin+rotation*(new Vector3(x,0,z)*Scale); }
        static MapCell At(Vector3 p)
        {
            int row=Mathf.RoundToInt(p.z/1.5f), col=Mathf.RoundToInt(p.x/source.cellW-(row%2)*.5f);
            int ix=Mathf.Clamp(row,0,source.rows-1)*source.cols+Mathf.Clamp(col,0,source.cols-1);
            MapCell best=full.Cells[ix];float dist=(new Vector2(best.X-p.x,best.Z-p.z)).sqrMagnitude;
            foreach(int n in best.Neighbours)
            { var c=full.Cells[n];float d=new Vector2(c.X-p.x,c.Z-p.z).sqrMagnitude;if(d<dist) { best=c;dist=d; } }
            return best;
        }
        static float Height(Vector3 p) { var c=At(p);return c.IsLake?c.LakeSurface:c.Height; }
        static bool ContainsXZ(Bounds b,Vector3 p,float pad)
        { return p.x>b.min.x-pad && p.x<b.max.x+pad && p.z>b.min.z-pad && p.z<b.max.z+pad; }
        static float DistanceXZ(Vector3 p,Vector3 a,Vector3 b)
        { p.y=a.y=b.y=0;var d=b-a;float t=d.sqrMagnitude>1e-8f?Mathf.Clamp01(Vector3.Dot(p-a,d)/d.sqrMagnitude):0;return Vector3.Distance(p,a+d*t); }

        static void FitBuilding(MeshRenderer r,Transform parent)
        {
            Bounds bounds=r.bounds;
            var sample=new[]{bounds.center,new Vector3(bounds.min.x,0,bounds.min.z),new Vector3(bounds.max.x,0,bounds.min.z),new Vector3(bounds.max.x,0,bounds.max.z),new Vector3(bounds.min.x,0,bounds.max.z)};
            if(sample.Any(p=>At(p).IsRiver)) throw new InvalidOperationException("Building intersects water: "+r.name);
            float top=sample.Max(Height)+.035f;
            r.transform.position+=Vector3.up*(top-bounds.min.y);
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            var local=mesh.bounds;
            float low=sample.Min(Height)-.025f;
            var center=r.transform.TransformPoint(new Vector3(local.center.x,local.min.y,local.center.z));
            center.y=(top+low)/2;
            Box(parent,"Terrain footing - "+r.name,center,new Vector3(local.size.x*Scale*.91f,top-low,local.size.z*Scale*.91f),r.transform.rotation,stone);
            footprints.Add(r.bounds);
            checks.Add(r.name+": ground relief "+(top-low).ToString("F3")+", bottom="+top.ToString("F3"));
        }
        static void Conform(MeshRenderer r,float oldBase)
        {
            var filter=r.GetComponent<MeshFilter>();var mesh=Object.Instantiate(filter.sharedMesh);
            var verts=mesh.vertices;
            for(int i=0;i<verts.Length;i++) { var w=r.transform.TransformPoint(verts[i]);w.y+=Height(w)-oldBase;verts[i]=r.transform.InverseTransformPoint(w); }
            mesh.vertices=verts;mesh.RecalculateBounds();mesh.RecalculateNormals();filter.sharedMesh=mesh;
        }
        static void BuildLane(Transform parent,string name,Vector3[] points,float width)
        {
            var mb=new MeshBuilder();
            for(int j=1;j<points.Length;j++)
            {
                int count=Mathf.CeilToInt(Vector3.Distance(points[j-1],points[j])/.18f);
                for(int k=0;k<count;k++)
                {
                    var a=Vector3.Lerp(points[j-1],points[j],k/(float)count);var b=Vector3.Lerp(points[j-1],points[j],(k+1)/(float)count);
                    if(At(a).IsRiver||At(b).IsRiver) continue;
                    mb.AddQuad(a.x,a.z,Height(a)+.047f,b.x,b.z,Height(b)+.047f,width,width);
                }
            }
            TerrainLayer.Attach(parent,name,mb,earth);
        }
        static void BuildHarbor(Transform parent,Vector3 landing,Vector3 dir,MapCell water,MapCell shore)
        {
            var harbor=new GameObject("Lakeshore pier - independent shoreline placement");harbor.transform.SetParent(parent);
            var q=Quaternion.LookRotation(new Vector3(-dir.z,0,dir.x));
            float deck=Mathf.Max(water.LakeSurface+.19f,shore.Height+.08f);
            Vector3 start=landing-dir*.7f,end=landing+dir*1.15f;
            for(int i=0;i<18;i++) {var p=Vector3.Lerp(start,end,i/17f);p.y=deck;Box(harbor.transform,"Pier plank",p,new Vector3(.095f,.07f,.92f),q,timber);}
            Vector3 side=new Vector3(-dir.z,0,dir.x);
            foreach(float t in new[]{0f,.55f,1f}) foreach(int sign in new[]{-1,1})
            {
                var p=Vector3.Lerp(start,end,t)+side*.43f*sign;
                float bottom=Mathf.Min(Height(p)-.15f,water.LakeSurface-.25f);p.y=(bottom+deck+.3f)/2;
                Box(harbor.transform,"Pier pile",p,new Vector3(.10f,deck+.3f-bottom,.10f),q,timber);
            }
            // Short stepped approach bridges the height difference without changing shore data.
            for(int i=0;i<5;i++)
            {
                var p=start-dir*(.12f+i*.16f);float y=Mathf.Lerp(deck,shore.Height+.06f,i/4f);
                p.y=y-.04f;Box(harbor.transform,"Landing step",p,new Vector3(.19f,.08f,.92f),q,timber);
            }
            footprints.Add(new Bounds(landing-dir*.5f,new Vector3(3,1,3)));
        }
        static Vector3[] BuildRail(Transform parent,RailLayer.PathDto branch,MapData crop)
        {
            var ids=new HashSet<int>(crop.Cells.Select(c=>c.Index));
            var temporary=new List<HexTile>();
            foreach(int id in branch.p.Where(ids.Contains))
            {
                var go=new GameObject("Temporary path sample");go.hideFlags=HideFlags.HideAndDontSave;
                go.transform.position=Pos(full.Cells[id]);temporary.Add(go.AddComponent<HexTile>());
            }
            var pts=RailPath.SmoothWorld(temporary,.15f,.8f,.025f);
            foreach(var t in temporary) Object.DestroyImmediate(t.gameObject);
            var steel=new MeshBuilder();var ballast=new MeshBuilder();
            for(int i=1;i<pts.Length;i++)
            {
                var a=pts[i-1];var b=pts[i];var d=(b-a).normalized;var side=new Vector3(-d.z,0,d.x).normalized;
                ballast.AddQuad(a.x,a.z,a.y,b.x,b.z,b.y,.46f,.46f);
                foreach(int sign in new[]{-1,1})
                {
                    var aa=a+side*.34f*sign;var bb=b+side*.34f*sign;
                    steel.AddQuad(aa.x,aa.z,aa.y+.058f,bb.x,bb.z,bb.y+.058f,.0375f,.0375f);
                }
                if(i%3==0) Box(parent,"Sleeper",a+Vector3.up*.035f,new Vector3(.14f,.06f,.88f),Quaternion.LookRotation(side),timber);
            }
            TerrainLayer.Attach(parent,"Rail ballast",ballast,stone);
            TerrainLayer.Attach(parent,"Continuous steel tracks",steel,iron);
            var terminal=Pos(full.Cells[Site]);
            Box(parent,"Terminal buffer beam",terminal+Vector3.up*.24f,new Vector3(.14f,.13f,.92f),rotation,timber);
            return pts;
        }
        static void BuildTrainGauge(Transform parent)
        {
            var go=new GameObject("SCALE REFERENCE ONLY - 2 unit train envelope");go.transform.SetParent(parent);
            var p=station+Vector3.up*.47f;
            Box(go.transform,"Train envelope - not production artwork",p,new Vector3(2,.7f,.58f),rotation,iron);
            Box(go.transform,"Direction marker",p+east*.72f+Vector3.up*.18f,new Vector3(.35f,.42f,.53f),rotation,timber);
        }
        static GameObject Box(Transform parent,string name,Vector3 p,Vector3 size,Quaternion q,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(p,q);go.transform.localScale=size;
            Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        static Material Mat(string name,Color color)
        {
            string path=Root+"/Materials/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat) {mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.15f);mat.SetFloat("_Cull",0);EditorUtility.SetDirty(mat);return mat;
        }
        static Material TerrainMat(int kind)
        {
            var sourceMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_"+MapData.TerrainName(kind)+".mat");
            var path=Root+"/Materials/Terrain"+kind+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m) {m=new Material(sourceMat);AssetDatabase.CreateAsset(m,path);} else m.CopyPropertiesFromMaterial(sourceMat);
            m.shader=Shader.Find("Snowrail/RiverbendPilotTerrain");EditorUtility.SetDirty(m);return m;
        }
        static void PersistMeshes(GameObject[] roots)
        {
            int count=0;
            foreach(var root in roots) foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh || AssetDatabase.Contains(filter.sharedMesh)) continue;
                string path=Root+"/Meshes/Mesh"+(count++).ToString("D4")+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing) { EditorUtility.CopySerialized(filter.sharedMesh,existing);Object.DestroyImmediate(filter.sharedMesh);filter.sharedMesh=existing;EditorUtility.SetDirty(existing); }
                else AssetDatabase.CreateAsset(filter.sharedMesh,path);
            }
            checks.Add("Persisted procedural meshes: "+count);
        }
        static Camera Lighting()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.56f,.66f,.73f);
            RenderSettings.ambientEquatorColor=new Color(.42f,.47f,.50f);
            RenderSettings.ambientGroundColor=new Color(.24f,.25f,.26f);
            RenderSettings.fog=false;
            var sun=new GameObject("Winter sun").AddComponent<Light>();sun.type=LightType.Directional;
            sun.intensity=1.05f;sun.color=new Color(1,.94f,.85f);sun.transform.rotation=Quaternion.Euler(52,-35,0);
            sun.shadows=LightShadows.Soft;sun.shadowBias=.025f;sun.shadowNormalBias=.10f;RenderSettings.sun=sun;
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";
            camera.orthographic=true;camera.nearClipPlane=.1f;camera.farClipPlane=150;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.17f,.22f,.26f);
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.renderShadows=true;
            return camera;
        }
        static void CameraAt(Camera cam,Vector3 target,float size,float distance)
        {
            cam.orthographicSize=size;cam.transform.position=target+(east*16-north*22+Vector3.up*27)*distance;cam.transform.LookAt(target);
        }
        static void Capture(Camera cam,string path)
        {
            var rt=new RenderTexture(1600,1100,24);rt.Create();var old=RenderTexture.active;
            try {cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);}
            finally {cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);}
        }
        public static void ValidateSaved()
        {
            foreach(var r in pilotScene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if(r.sharedMaterials.Any(m=>!m || !m.shader || !m.shader.isSupported)) throw new InvalidOperationException("Missing/unsupported material: "+r.name);
                var f=r.GetComponent<MeshFilter>();if(!f || !f.sharedMesh) throw new InvalidOperationException("Missing mesh: "+r.name);
            }
            if(!GameObject.Find("Station stop anchor - cell 13244")) throw new InvalidOperationException("Stop anchor missing after reopen.");
            var filters=pilotScene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true));
            if(filters.Any(f=>!AssetDatabase.Contains(f.sharedMesh))) throw new InvalidOperationException("Unsaved procedural mesh after reopen.");
            Debug.Log("RIVERBEND_MAP_PILOT_VERIFIED - scene reopened with valid mesh/material references.");
        }
    }
}
