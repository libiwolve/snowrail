using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class TimberCorridorStudy
    {
        public const string Output="../../美术/地区远征-东侧林材走廊";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台运材走廊制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);Directory.CreateDirectory(Output);
            var cliff=plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.Cliff);
            var edge=plan.railNetwork.edges.Single(e=>e.id==cliff.edgeId);var candidate=AtlasTimberCorridor.Find(plan,profile,edge,cliff,profile.networkLayout.timberCorridor,s=>Debug.Log("TIMBER_PROBE "+s));
            string siteId=plan.railNetwork.nodes.Single(n=>n.id==edge.toNodeId).siteId;
            Vector3 focus=Vector3.Lerp(cliff.position,edge.points.Last(),.58f);
            if(!File.Exists(Output+"/before-world.txt")||File.ReadAllText(Output+"/before-world.txt")!=plan.worldId){
                CaptureRegion(plan,profile,cliff.regionIndex,focus,"before");File.WriteAllText(Output+"/before-world.txt",plan.worldId);}
            if(candidate==null){File.WriteAllText(Output+"/result.txt",plan.worldId+"\nNo wood-serving alignment met the existing grade, length, clearance and parallel-distance constraints. Original retained.");Debug.Log("TIMBER_CORRIDOR_NO_ACCEPTABLE_OPTION");return;}
            var original=edge.points;var unchanged=AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),profile.routeRules.stopBeforeGap);
            edge.points=candidate.points;var after=AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),profile.routeRules.stopBeforeGap);
            if(!unchanged.points.SequenceEqual(after.points)||edge.points.First()!=original.First()||edge.points.Last()!=original.Last()||
                Vector3.Distance(AtlasRailGeometry.At(edge.points,cliff.toArc),AtlasRailGeometry.At(original,cliff.toArc))>.001f)throw new InvalidDataException("试线改变了出发路线、崖口或端点。 departure="+unchanged.points.SequenceEqual(after.points)+" start="+Vector3.Distance(edge.points[0],original[0])+" end="+Vector3.Distance(edge.points.Last(),original.Last())+" lip="+Vector3.Distance(AtlasRailGeometry.At(edge.points,cliff.toArc),AtlasRailGeometry.At(original,cliff.toArc)));
            var resource=plan.nature.cells[candidate.woodCell];
            string note=plan.worldId+" original retained; visual candidate only\nedge="+edge.id+" destination="+siteId+" woodCell="+resource.id+" forest="+resource.forest+" slope="+resource.slope+
                "\nlength="+candidate.oldLength+" -> "+candidate.length+"; max grade="+candidate.oldGrade+" -> "+candidate.grade+"; parallel length within 18 (abs tangent dot >= .9)="+candidate.oldClose+" -> "+candidate.close+
                "\nUnchanged branch entrance, approach to failure, gap arcs, and far station approach. Candidate poles not migrated; only rails/ground inspected. Not a daily saved scene.\n";
            File.WriteAllText(Output+"/candidate.json",JsonUtility.ToJson(candidate));File.WriteAllText(Output+"/result.txt",note);
            CaptureRegion(plan,profile,cliff.regionIndex,focus,"after");Debug.Log("TIMBER_CORRIDOR_STUDY_PASS "+note);
        }
        internal static void CaptureRegion(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Vector3 focus,string tag){
            var root=new GameObject("运材走廊局部取景");try{
                using(var lease=new PcgGenerationAssetLease(profile)){
                    var field=new RegionAtlasField(plan,profile);var data=field.Generate(region);var build=RegionAtlasVisuals.Build(plan,profile,data,field,root.transform);while(build.MoveNext()){}
                    var cam=Camera.main;cam.cullingMask&=~(1<<31);cam.aspect=16f/9;cam.orthographic=true;cam.orthographicSize=70;
                    cam.transform.SetPositionAndRotation(focus+Vector3.up*160,Quaternion.Euler(90,0,0));RegionSceneCapture.Capture(cam,Output+"/"+tag+"-map.png");
                    RegionSceneCapture.Frame(cam,focus,33);RegionSceneCapture.Capture(cam,Output+"/"+tag+"-detail.png");
                }
            }finally{foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
        }
    }
}
