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
    // Fits real source geometry before publishing a move. The live place is untouched until integration.
    public static class WinterPacingSiting
    {
        public const string Folder="Assets/Art/WinterJourneyPacing";
        const string Supply="Assets/Art/WinterAdditionalTowns/Supply/Site";
        [Serializable] public sealed class Plan
        {
            public string anchorPlace="p1-town-432320",movingPlace="p1-town-317256";
            public float normalCruiseSpeed=2.4f,targetLegSeconds=150,arcTolerance=35;
            public float minimumRailDistance=70,maximumRailDistance=155;
        }
        [Serializable] public sealed class FitReceipt
        {
            public string status="Fitted source only; not published, not an operating stop",placeId,anchorId,terrainRevision,placeFingerprint,curveHash;
            public int oldCell,newCell;
            public Vector3 oldPosition,newPosition;
            public float anchorArc,oldArc,newArc,offRail,normalSpeed,cruiseSeconds;
        }
        struct Projection { public float arc,distance; }
        static Projection Project(Vector3 at,Vector3[] points,float[] arcs)
        {
            var answer=new Projection{distance=float.PositiveInfinity};
            for(int i=1;i<points.Length;i++)
            {
                var a=new Vector2(points[i-1].x,points[i-1].z);var b=new Vector2(points[i].x,points[i].z);
                var d=b-a;float t=Mathf.Clamp01(Vector2.Dot(new Vector2(at.x,at.z)-a,d)/Mathf.Max(.000001f,d.sqrMagnitude));
                float distance=Vector2.Distance(new Vector2(at.x,at.z),a+d*t);
                if(distance<answer.distance)answer=new Projection{arc=Mathf.Lerp(arcs[i-1],arcs[i],t),distance=distance};
            }
            return answer;
        }
        static bool Overlap(Bounds a,Bounds b,float gap)=>a.min.x<b.max.x+gap&&a.max.x>b.min.x-gap&&a.min.z<b.max.z+gap&&a.max.z>b.min.z-gap;
        [MenuItem("Snowrail/旅行节奏/按当前站间目标拟合补给镇新址")]
        public static void FitSupply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存的主沙盘编辑状态拟合。");
            Directory.CreateDirectory(Folder);
            string planPath=Folder+"/Plan.json";
            if(!File.Exists(planPath))File.WriteAllText(planPath,JsonUtility.ToJson(new Plan(),true));
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(planPath));
            if(plan.normalCruiseSpeed<=0||plan.targetLegSeconds<=0||plan.arcTolerance<=0||plan.minimumRailDistance<0||plan.maximumRailDistance<=plan.minimumRailDistance)
                throw new InvalidDataException("旅行节奏草案参数无效。");
            string output=Folder+"/SupplyCandidate";
            if(Directory.Exists(output))throw new InvalidOperationException("已有拟合源，先使用或检查，保留现有候选。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            var origin=world.places.bindings.Single(b=>b.placeId==plan.movingPlace).appearance;
            var anchor=world.places.bindings.Single(b=>b.placeId==plan.anchorPlace).appearance;
            var curve=rail.Curves.Single();var points=PcgBranchPresentation.Points(curve).Select(v=>v-rail.RootOffset).ToArray();
            var arcs=new float[points.Length];for(int i=1;i<points.Length;i++)arcs[i]=arcs[i-1]+Vector3.Distance(points[i-1],points[i]);
            var anchorAt=Project(anchor.position,points,arcs);float wanted=anchorAt.arc+plan.normalCruiseSpeed*plan.targetLegSeconds;
            if(wanted>=arcs.Last())throw new InvalidDataException("目标段长超出当前主线。");
            int nearest=Enumerable.Range(0,arcs.Length).OrderBy(i=>Mathf.Abs(arcs[i]-wanted)).First();
            var envelope=origin.zones[0].bounds;foreach(var z in origin.zones)envelope.Encapsulate(z.bounds);
            envelope.center-=origin.position;
            var occupied=map.Layout.Appearances.Where(a=>a!=origin).SelectMany(a=>a.zones.Select(z=>z.bounds)).ToList();
            occupied.AddRange((world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>()).Where(p=>p&&p.enabled).SelectMany(p=>p.appearance.zones.Select(z=>z.bounds)));
            var keep=map.Layout.Appearances.Where(a=>a!=origin).Select(a=>a.position).ToArray();
            var candidates=new List<(int cell,float score,Projection projection)>();
            for(int row=16;row<map.Rows-16;row+=4)for(int col=16;col<map.Cols-16;col+=4)
            {
                var c=map.Cells[row*map.Cols+col];var at=new Vector3(c.X,0,c.Z);
                if(Mathf.Abs(at.x-points[nearest].x)>240||Mathf.Abs(at.z-points[nearest].z)>240||c.HasWater||c.IsLake)continue;
                var hit=Project(at,points,arcs);
                if(Mathf.Abs(hit.arc-wanted)>plan.arcTolerance||hit.distance<plan.minimumRailDistance||hit.distance>plan.maximumRailDistance)continue;
                if(keep.Any(k=>new Vector2(k.x-at.x,k.z-at.z).sqrMagnitude<220*220))continue;
                var box=envelope;box.center+=at;
                if(occupied.Any(b=>Overlap(box,b,2)))continue;
                float lo=float.PositiveInfinity,hi=float.NegativeInfinity;bool dry=true;
                foreach(float x in new[]{box.min.x,box.center.x,box.max.x})foreach(float z in new[]{box.min.z,box.center.z,box.max.z})
                {
                    if(!surface.TrySample(x,z,out float y)){dry=false;continue;}
                    var cell=SettlementCompositionBaker.CellAt(map,x,z);if(cell.HasWater||cell.IsLake)dry=false;
                    lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
                }
                if(!dry||hi-lo>2)continue;
                candidates.Add((c.Index,Mathf.Abs(hit.arc-wanted)+(hi-lo)*10+Mathf.Abs(hit.distance-110)*.08f,hit));
            }
            var template=AssetDatabase.LoadAssetAtPath<SettlementComposition>(Supply+"/Composition.asset");
            string failure="没有适宜候选";int attempts=0;
            foreach(var candidate in candidates.OrderBy(c=>c.score).ThenBy(c=>c.cell).Take(80))
            {
                var recipe=Object.Instantiate(template);recipe.centerCell=candidate.cell;recipe.name="Composition";
                SettlementCompositionBaker.Result built=null;
                try
                {
                    attempts++;
                    try{built=SettlementCompositionBaker.Build(recipe,map,surface);SettlementGenerationChecks.Geometry(recipe,built,map);}
                    catch(Exception e){failure=e.Message;continue;}
                    var bounds=SettlementCompositionBaker.BoundsOf(built.root);foreach(var b in built.footprints)bounds.Encapsulate(b);bounds.Expand(new Vector3(.8f,0,.8f));
                    int[] cells=PcgFootprintCells.Cover(map,new[]{bounds},new[]{candidate.cell});
                    if(cells.Any(i=>map.Cells[i].HasWater||map.Cells[i].IsLake||map.Placement.Blocks(map.Cells[i].X,map.Cells[i].Z,false))||occupied.Any(b=>Overlap(bounds,b,1)))
                    {failure="实际建筑和道路占地冲突";continue;}
                    if(cells.Any(i=>map.Placement.RailDistance(map.Cells[i].X,map.Cells[i].Z,30)<25)){failure="建筑足印距铁路不足25米";continue;}
                    Vector3 position=built.root.transform.position;built.root.transform.position=Vector3.zero;
                    Directory.CreateDirectory(output);AssetDatabase.Refresh();
                    var prefab=PrefabUtility.SaveAsPrefabAsset(built.root,output+"/Settlement.prefab");
                    var appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();appearance.name="Appearance";
                    appearance.prefab=prefab;appearance.position=position;appearance.centerCell=candidate.cell;appearance.reservedCells=cells;
                    appearance.zones=new[]{new PcgSiteZone{purpose="补给镇五分钟段候选实际足印",bounds=bounds}};
                    AssetDatabase.CreateAsset(recipe,output+"/Composition.asset");AssetDatabase.CreateAsset(appearance,output+"/Appearance.asset");
                    var receipt=new FitReceipt{placeId=plan.movingPlace,anchorId=plan.anchorPlace,terrainRevision=world.world.mapSource.Revision,
                        placeFingerprint=world.places.ContentFingerprint,curveHash=rail.File.pHash,oldCell=origin.centerCell,newCell=candidate.cell,
                        oldPosition=origin.position,newPosition=position,anchorArc=anchorAt.arc,oldArc=Project(origin.position,points,arcs).arc,
                        newArc=candidate.projection.arc,offRail=candidate.projection.distance,normalSpeed=plan.normalCruiseSpeed,
                        cruiseSeconds=(candidate.projection.arc-anchorAt.arc)/plan.normalCruiseSpeed};
                    File.WriteAllText(output+"/Fit.json",JsonUtility.ToJson(receipt,true));AssetDatabase.Refresh();AssetDatabase.SaveAssets();
                    Debug.Log($"补给镇五分钟段候选已逐幢拟合：格{candidate.cell}，沿轨巡航{receipt.cruiseSeconds:F1}秒；保留原镇待接入。");return;
                }
                finally{if(built?.root)Object.DestroyImmediate(built.root);if(recipe&&!AssetDatabase.Contains(recipe))Object.DestroyImmediate(recipe);}
            }
            throw new InvalidOperationException($"未强行迁移补给镇：{candidates.Count}处初筛候选，{attempts}次拟合；{failure}");
        }
    }
}
