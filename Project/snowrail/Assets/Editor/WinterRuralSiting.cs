using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Fits only new rural source prefabs; uses the same prepared terrain and clearance as the live world.
    public static class WinterRuralSiting
    {
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Dir(string key)=>WinterRuralTemplates.Folder+"/"+key+"/Site";
        [MenuItem("Snowrail/聚落/选址并烘焙村庄散居")]
        public static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!=Main||scene.isDirty)
                throw new InvalidOperationException("请在已保存的正常长途沙盘编辑状态选址。");
            var p=Need<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if(!p.world||!p.sharedSurface||!p.landscape||!p.places)throw new InvalidDataException("缺少现役共同地表和地点来源。");
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);
            var boot=Object.FindObjectsOfType<PcgWorldBootstrap>().Single(b=>b.gameObject.scene==scene);
            if(boot.world!=p.world||boot.places!=p.places||boot.expectedPlaceFingerprint!=p.places.ContentFingerprint||boot.expectedLandscapeFingerprint!=p.landscape.ContentFingerprint)
                throw new InvalidDataException("主场景与当前地点或地表指纹不同，先完成现役接入再选址。");
            var keep=map.Layout.Appearances.Select(a=>Flat(a.position)).ToList();
            keep.AddRange(map.Layout.Settlements.centers.Select(c=>At(map.Cells[c.i])));
            var occupied=map.Layout.Appearances.SelectMany(a=>a.zones.Select(z=>z.bounds)).ToList();
            PcgAbandonedRailBuilder.Validate(p,rail);
            foreach(var abandoned in p.abandonedRails??Array.Empty<PcgAbandonedRailProfile>())
            {
                if(!abandoned.enabled)continue;
                foreach(var zone in abandoned.appearance.zones)
                {
                    occupied.Add(zone.bounds);
                    keep.Add(Flat(zone.bounds.center));
                }
            }
            // Saved visible objects protect their actual footprint; this is a read-only collision check, not a new authority.
            foreach(var t in Object.FindObjectsOfType<Transform>().Where(t=>t.gameObject.scene==scene && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject)==t.gameObject))
            {
                // A shared cascade/scenery prefab can contain separate sites across the whole map.
                // Protect its visible pieces, never its empty aggregate bounding rectangle.
                // Ice rims are one combined mesh for all lakes. The source water cells and
                // footprint water checks below protect these shores, not that mesh's world-sized bounds.
                // The abandoned route is protected above by its source segments, not a combined rail mesh AABB.
                if(t.GetComponentInParent<PcgSandtableBase>()||t.GetComponentInParent<PcgAbandonedRailLayer>()||t.name==PcgFrozenLakeBuilder.RootName)continue;
                foreach(var renderer in t.GetComponentsInChildren<Renderer>()){
                    if(!renderer.enabled||renderer.GetComponentInParent<MapStreamChunk>()||renderer.GetComponentInParent<PcgSandtableBase>())continue;
                    var b=renderer.bounds;b.center-=p.world.mapSource.RootOffset;occupied.Add(b);
                }
            }
            var layers=Object.FindObjectsOfType<PcgLandmarkLayer>().Where(l=>l.gameObject.scene==scene).ToArray();
            if(layers.Length!=1||layers[0].terrainRevision!=p.world.mapSource.Revision||layers[0].curveHash!=rail.File.pHash)
                throw new InvalidDataException("主场景地标层不匹配正式世界。");
            foreach(Transform t in layers[0].transform)
            {
                keep.Add(Flat(t.position-p.world.mapSource.RootOffset));
                if(TryWorldBounds(t,out var b)){b.center-=p.world.mapSource.RootOffset;occupied.Add(b);}
            }
            var cascades=AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(PcgFrozenCascadeAssets.ProfilePath);
            if(cascades)foreach(var c in cascades.sites)keep.Add(At(map.Cells[c.upstreamCell]));
            foreach(var layer in Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Where(l=>l.gameObject.scene==scene))
                foreach(var a in layer.appearances.Where(a=>a)){keep.Add(Flat(a.position));occupied.AddRange(a.zones.Select(z=>z.bounds));}
            foreach(string key in WinterRuralTemplates.Keys)
            {
                var a=Existing(key);if(!a)continue;
                keep.Add(Flat(a.position));occupied.AddRange(a.zones.Select(z=>z.bounds));
            }
            var evidence=new RuralEvidence(map);
            var output=new List<string>();
            // Constrained livelihood sites get first choice; unrestricted dwellings cannot consume their few options.
            foreach(string key in new[]{"CoalWorkersVillage","RiverValleyVillage","ForestryVillage","ShoreDwelling","ForestDwelling","WindDwelling",
                "LakeVillage","HuntingVillage","RidgeDwelling","TrapperDwelling"})
            {
                if(Existing(key)){output.Add(key+": retained existing fitted source.");continue;}
                var a=Fit(key,p,map,surface,landscape,evidence,keep,occupied,out string reason);
                if(a){keep.Add(Flat(a.position));occupied.AddRange(a.zones.Select(z=>z.bounds));output.Add(key+": cell "+a.centerCell);}
                else{output.Add(key+": SKIPPED — "+reason);Debug.LogWarning(key+" 未强行落位："+reason);}
            }
            string report=WinterRuralTemplates.Folder+"/SitingReport.txt";
            File.WriteAllText(report,"Rural source fitting only; no scene, place publication or forest mutation.\nMap="+p.world.mapSource.Revision+"\nPlaceFingerprint="+p.places.ContentFingerprint+"\n"+string.Join("\n",output));
            AssetDatabase.ImportAsset(report);Debug.Log(string.Join("\n",output));
        }
        sealed class Candidate
        {
            public MapCell cell;public float score,relief,rail,water;public int coal,fish;public float forest;public Vector2 lakeDirection;
        }
        static PcgSiteAppearance Fit(string key,PcgWorldPresentation p,MapData map,IMapSurface surface,PcgLandscapeData landscape,RuralEvidence evidence,List<Vector2> keep,List<Bounds> occupied,out string reason)
        {
            bool village=key.EndsWith("Village",StringComparison.Ordinal),
                forest=key.StartsWith("Forest",StringComparison.Ordinal)||key=="HuntingVillage"||key=="TrapperDwelling",
                shore=key=="RiverValleyVillage"||key=="ShoreDwelling"||key=="LakeVillage",coal=key=="CoalWorkersVillage",
                sparse=key=="WindDwelling"||key=="RidgeDwelling",
                additional=key=="HuntingVillage"||key=="LakeVillage"||key=="RidgeDwelling"||key=="TrapperDwelling";
            float separation=village?220:130;
            var source=Need<SettlementComposition>(WinterRuralTemplates.Folder+"/"+key+"/Composition.asset");
            if(source.centerCell!=-1)throw new InvalidDataException("农村模板已经被直接选址，需独立地点副本："+key);
            var envelope=TemplateBounds(source);envelope.Expand(new Vector3(2,0,2));
            var candidates=new List<Candidate>();
            if(coal&&evidence.CoalCount==0){reason="现役资源数据中没有已登记煤资源格，未创造资源。";return null;}
            for(int row=24;row<map.Rows-24;row+=9)for(int col=24;col<map.Cols-24;col+=9)
            {
                var c=map.Cells[row*map.Cols+col];var at=At(c);
                if(c.HasWater||c.IsLake||keep.Any(k=>(k-at).sqrMagnitude<separation*separation)||map.Placement.Blocks(c.X,c.Z,false))continue;
                float rd=map.Placement.RailDistance(c.X,c.Z,110);if(rd<90)continue;
                Vector2 lakeDirection=Vector2.zero;
                float water=key=="LakeVillage"?evidence.LakeDistance(at,85,out lakeDirection):evidence.WaterDistance(at,shore?85:40);
                if(shore&&(water<12||water>85))continue;
                int coalCells=coal?evidence.Count(at,110,1):0,fishCells=shore?evidence.Count(at,100,2):0;
                if(coal&&coalCells==0)continue;
                if(shore&&fishCells==0)continue;
                Bounds b=envelope;b.center+=new Vector3(c.X,0,c.Z);
                if(occupied.Any(o=>Overlap(o,b,2)))continue;
                float low=float.PositiveInfinity,high=float.NegativeInfinity,meanForest=0;int samples=0;bool valid=true;
                foreach(float x in new[]{b.min.x,b.center.x,b.max.x})foreach(float z in new[]{b.min.z,b.center.z,b.max.z})
                {
                    if(!surface.TrySample(x,z,out float y)){valid=false;continue;}
                    low=Mathf.Min(low,y);high=Mathf.Max(high,y);
                    var sample=SettlementCompositionBaker.CellAt(map,x,z);meanForest+=sample.Forest*landscape.Multiplier(sample.Index);samples++;
                }
                if(!valid||samples==0||high-low>(village?1.35f:1.2f))continue;
                meanForest/=samples;
                // New sites prefer gaps in the current distribution; source sites already fitted above never move.
                float openness=additional&&keep.Count>0?Mathf.Min(600,Mathf.Sqrt(keep.Min(k=>(k-at).sqrMagnitude))):0;
                candidates.Add(new Candidate{cell=c,relief=high-low,rail=rd,water=water,coal=coalCells,fish=fishCells,forest=meanForest,lakeDirection=lakeDirection,
                    score=(high-low)*35+(shore?Mathf.Abs(water-43)*.14f:0)+(forest?-meanForest*8:0)+(sparse?meanForest*7:0)-openness*.07f});
            }
            reason="没有同时满足生计证据、间隔、90m铁路线空窗和同源地表的候选。";
            int attempts=0;
            foreach(var candidate in candidates.OrderBy(v=>v.score).ThenBy(v=>v.cell.Index))
            {
                if(attempts>=100){reason="100处候选未通过实际逐幢落地/入口/占地检查。最后："+reason;break;}
                var cell=candidate.cell;
                Bounds cover=envelope;cover.center+=new Vector3(cell.X,0,cell.Z);
                int[] preliminary=PcgFootprintCells.Cover(map,new[]{cover},new[]{cell.Index});
                if(preliminary.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false)))continue;
                // Only a small neighbourhood is sampled through the existing ecological scatter; no map geometry is generated.
                int rr=cell.Index/map.Cols,cc=cell.Index%map.Cols,startR=Mathf.Max(0,rr-34),startC=Mathf.Max(0,cc-34);
                int trees=-1;
                if(forest||sparse)
                {
                    var local=PcgForestScatter.Candidates(map,p.world.settings.biome,p.vegetation,startC,startR,Mathf.Min(69,map.Cols-startC),Mathf.Min(69,map.Rows-startR),landscape);
                    trees=PcgForestScatter.Filter(map,local,p.vegetation).Count;
                    if(forest&&trees<25)continue;
                    // Wind-facing is a form/position proposal, not invented simulated wind data.
                    if(sparse&&trees>80)continue;
                }
                var recipe=Object.Instantiate(source);recipe.name="Composition";recipe.centerCell=cell.Index;
                SettlementCompositionBaker.Result built=null;
                try
                {
                    attempts++;
                    try{built=SettlementCompositionBaker.Build(recipe,map,surface);SettlementGenerationChecks.Geometry(recipe,built,map);}
                    catch(InvalidOperationException e){reason=e.Message;continue;}
                    var actual=SettlementCompositionBaker.BoundsOf(built.root);actual.Expand(new Vector3(.8f,0,.8f));
                    var footprints=built.footprints.Concat(new[]{actual}).ToArray();
                    int[] ids=PcgFootprintCells.Cover(map,footprints,new[]{cell.Index});
                    if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false))||occupied.Any(o=>Overlap(o,actual,1)))
                    {reason="实际足印与水域/既有聚落/地标/线路冲突。";continue;}
                    // Keep the whole footprint beyond the route window, not merely its origin.
                    if(ids.Any(id=>map.Placement.RailDistance(map.Cells[id].X,map.Cells[id].Z,95)<90)){reason="实际足印侵入90m铁路线空窗。";continue;}
                    var origin=built.root.transform.position;built.root.transform.position=Vector3.zero;
                    string dir=Dir(key);Directory.CreateDirectory(dir);AssetDatabase.Refresh();
                    var prefab=PrefabUtility.SaveAsPrefabAsset(built.root,dir+"/Settlement.prefab");if(!prefab)throw new IOException("农村外观保存失败："+key);
                    var a=ScriptableObject.CreateInstance<PcgSiteAppearance>();a.name="Appearance";a.centerCell=cell.Index;a.position=origin;a.prefab=prefab;a.reservedCells=ids;
                    a.zones=new[]{new PcgSiteZone{purpose="住居、生计设施、雪路和入户连接的实际烘焙统一占地",bounds=actual}};
                    // The whole envelope includes every measured entrance/road and is the single authoritative appearance.
                    a.reservedCells=PcgFootprintCells.Cover(map,new[]{actual},new[]{cell.Index});
                    recipe.designNotes+=" Fitted to active source map "+p.world.mapSource.Revision+"; no place registration or stop implied.";
                    AssetDatabase.CreateAsset(recipe,dir+"/Composition.asset");AssetDatabase.CreateAsset(a,dir+"/Appearance.asset");
                    string proof=FormattableString.Invariant($"{key}; centerCell={cell.Index}; position={origin}\nMap={p.world.mapSource.Revision}\nLandscape={p.landscape.ContentFingerprint}\nPlacesBefore={p.places.ContentFingerprint}\nTrunk={railHash(p)}\nSampled ground relief={candidate.relief:F3}m; all modules and entrances fitted to shared surface.\nSeparation to existing centers/landmarks >= {separation}m; actual whole footprint >=90m from main/branch track.\nWater cells nearest in search radius={candidate.water:F2}m; fish resource cells within100m={candidate.fish}; coal resource cells within110m={candidate.coal}; local shared ecology tree samples={trees}; archive forest x landscape multiplier mean={candidate.forest:F4}.\n")+
                        (key=="LakeVillage"?FormattableString.Invariant($"Nearest actual IsLake cell distance={candidate.water:F2}m; normalized map-local direction X/Z=({candidate.lakeDirection.x:F4},{candidate.lakeDirection.y:F4}). Composition has no overall yaw; opening remains template -Z, not automatically facing the lake.\n"):"")+
                        (sparse?"Sparse-tree exposed-site proposal only; wind direction/strength was not simulated.\n":"")+
                        "Resource counts come from the active map.ResourceIds/cell.Resources; coal/shore proposals require actual respective source cells. No mine, dock, geothermal, station, or rail connection created.\nNo scene or forest modified; publish Appearance through existing PlaceSource next.\n"+string.Join("\n",built.notes);
                    File.WriteAllText(dir+"/Siting.txt",proof);AssetDatabase.ImportAsset(dir+"/Siting.txt");AssetDatabase.SaveAssets();reason="";return a;
                }
                finally{if(built!=null&&built.root)Object.DestroyImmediate(built.root);if(recipe&&!AssetDatabase.Contains(recipe))Object.DestroyImmediate(recipe);}
            }
            reason+=" 初筛候选="+candidates.Count+"，逐幢尝试="+attempts;return null;
        }
        // Read actual active curve hash for the receipt, without assuming a previous batch's publication hash.
        static string railHash(PcgWorldPresentation p)=>JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,p.world.curveFile))).pHash;
        static PcgSiteAppearance Existing(string key)
        {
            string d=Dir(key);if(!Directory.Exists(d))return null;
            if(!new[]{"Appearance.asset","Settlement.prefab","Composition.asset","Siting.txt"}.All(n=>File.Exists(d+"/"+n)))throw new IOException("保留已有部分农村选址资产："+d);
            var a=Need<PcgSiteAppearance>(d+"/Appearance.asset");if(!a.prefab||a.centerCell<0||a.reservedCells.Length==0)throw new InvalidDataException("农村选址资产不完整："+key);return a;
        }
        static Bounds TemplateBounds(SettlementComposition c)
        {
            var root=new GameObject("Temporary rural bounds");
            try
            {
                foreach(var m in c.modules){var go=Object.Instantiate(m.prefab,root.transform);go.transform.localPosition=m.offset;go.transform.localRotation=Quaternion.Euler(0,m.yaw,0);go.transform.localScale=m.scale;}
                var b=SettlementCompositionBaker.BoundsOf(root);
                foreach(var lane in c.lanes)foreach(var p in lane.points)b.Encapsulate(new Vector3(p.x,0,p.y));
                return b;
            }
            finally{Object.DestroyImmediate(root);}
        }
        static bool TryWorldBounds(Transform t,out Bounds b)
        {
            b=new Bounds();bool any=false;foreach(var r in t.GetComponentsInChildren<Renderer>())if(r.enabled){if(any)b.Encapsulate(r.bounds);else{b=r.bounds;any=true;}}return any;
        }
        static bool Overlap(Bounds a,Bounds b,float pad)=>a.min.x-pad<b.max.x&&a.max.x+pad>b.min.x&&a.min.z-pad<b.max.z&&a.max.z+pad>b.min.z;
        static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector2 At(MapCell c)=>new Vector2(c.X,c.Z);
        static T Need<T>(string path)where T:Object{var a=AssetDatabase.LoadAssetAtPath<T>(path);if(!a)throw new FileNotFoundException("农村选址缺少输入："+path);return a;}

        sealed class RuralEvidence
        {
            readonly Dictionary<Vector2Int,List<(Vector2 at,int mask)>> bins=new Dictionary<Vector2Int,List<(Vector2,int)>>();
            public int CoalCount {get;private set;}
            public RuralEvidence(MapData map)
            {
                int coal=map.ResourceIndexOf("coal"),fish=map.ResourceIndexOf("fish");
                foreach(var c in map.Cells)
                {
                    int mask=(c.HasWater||c.IsLake)?1:0;
                    if(coal>=0&&(c.Resources&(1<<coal))!=0){mask|=2;CoalCount++;}
                    if(fish>=0&&(c.Resources&(1<<fish))!=0)mask|=4;
                    if(c.IsLake)mask|=8;
                    if(mask==0)continue;var key=Bin(At(c));if(!bins.TryGetValue(key,out var list))bins[key]=list=new List<(Vector2,int)>();list.Add((At(c),mask));
                }
            }
            static Vector2Int Bin(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/50),Mathf.FloorToInt(p.y/50));
            IEnumerable<(Vector2 at,int mask)> Near(Vector2 p,float radius)
            {
                var a=Bin(p-Vector2.one*radius);var b=Bin(p+Vector2.one*radius);
                for(int x=a.x;x<=b.x;x++)for(int z=a.y;z<=b.y;z++)if(bins.TryGetValue(new Vector2Int(x,z),out var list))foreach(var e in list)if((e.at-p).sqrMagnitude<=radius*radius)yield return e;
            }
            public int Count(Vector2 at,float radius,int bit)=>Near(at,radius).Count(v=>(v.mask&(1<<bit))!=0);
            public float WaterDistance(Vector2 at,float radius){float d=float.PositiveInfinity;foreach(var e in Near(at,radius))if((e.mask&1)!=0)d=Mathf.Min(d,(e.at-at).magnitude);return d;}
            public float LakeDistance(Vector2 at,float radius,out Vector2 direction)
            {
                float distance=float.PositiveInfinity;direction=Vector2.zero;
                foreach(var e in Near(at,radius))if((e.mask&8)!=0)
                {
                    var delta=e.at-at;float d=delta.magnitude;
                    if(d<distance){distance=d;direction=delta.normalized;}
                }
                return distance;
            }
        }
    }
}
