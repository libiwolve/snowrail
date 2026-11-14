using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    internal static class PcgHumanTraceBuilder
    {
        internal static PcgLandmarkPlacement[] Plan(PcgWorldPresentation world,MapData map,RailCurveSource rail,PcgLandscapeData landscape,IMapSurface surface,PcgLandmarkPlacement[] landmarks)
        {
            if(!world.humanTraces||!world.humanTraces.enabled)return Array.Empty<PcgLandmarkPlacement>();
            var blocked=world.abandonedRails.Where(p=>p&&p.enabled).SelectMany(p=>p.appearance.zones.Select(z=>z.bounds))
                .Concat(world.settlementStops.Where(s=>s&&s.appearance).SelectMany(s=>s.appearance.zones.Select(z=>z.bounds))).ToList();
            var landmarkProfile=PcgSourceWorldBuilder.ResolveLandmarks(world);
            foreach(var landmark in landmarks)
            {
                var request=landmarkProfile.landmarks.Single(l=>l.id==landmark.id);
                var source=PcgLandmarkPlacement.PrefabBounds(request.fixedAppearance?request.fixedAppearance.prefab:request.prefab);
                var rotation=Quaternion.Euler(0,landmark.yaw,0);var bounds=new Bounds(landmark.position+rotation*source.center,Vector3.zero);
                for(int i=0;i<8;i++)bounds.Encapsulate(landmark.position+rotation*(source.center+new Vector3((i&1)==0?-source.extents.x:source.extents.x,(i&2)==0?-source.extents.y:source.extents.y,(i&4)==0?-source.extents.z:source.extents.z)));
                blocked.Add(bounds);
            }
            foreach(var edge in world.settlementEdges.Where(p=>p&&p.enabled))foreach(var tree in edge.trees)
            {
                var bounds=edge.forest.Model(tree).bounds;float radius=new Vector2(bounds.extents.x,bounds.extents.z).magnitude*tree.height/edge.forest.referenceHeight+world.humanTraces.treeMargin;
                blocked.Add(new Bounds(tree.position+edge.appearance.position,new Vector3(radius*2,tree.height,radius*2)));
            }
            bool Clear(PcgLandmarkPlacement candidate)
            {
                foreach(var bounds in blocked)
                {
                    float dx=Mathf.Max(0,Mathf.Max(bounds.min.x-candidate.position.x,candidate.position.x-bounds.max.x));
                    float dz=Mathf.Max(0,Mathf.Max(bounds.min.z-candidate.position.z,candidate.position.z-bounds.max.z));
                    if(dx*dx+dz*dz<Mathf.Pow(candidate.radius+world.humanTraces.treeMargin,2))return false;
                }
                return true;
            }
            if(world.humanTraces.landmarks.Any(l=>l.fixedAppearance))throw new InvalidOperationException("当前零散痕迹入口仅支持沿线落地模型，水上船只须另行选址。");
            return PcgLandmarkPlacement.Plan(map,world,world.humanTraces,rail,landscape,surface,Clear).ToArray();
        }
        internal static void Install(Transform root,PcgWorldPresentation world,PcgLandmarkPlacement[] placements,string curveHash)
        {
            foreach(var old in root.GetComponentsInChildren<PcgHumanTraceLayer>(true))UnityEngine.Object.DestroyImmediate(old.gameObject);
            if(!world.humanTraces||!world.humanTraces.enabled)return;
            var host=new GameObject("零散人为痕迹 · 无事件");host.transform.SetParent(root,false);
            var layer=host.AddComponent<PcgHumanTraceLayer>();layer.profile=world.humanTraces;layer.terrainRevision=world.world.mapSource.Revision;layer.curveHash=curveHash;
            foreach(var placement in placements)
            {
                var source=world.humanTraces.landmarks.Single(p=>p.id==placement.id);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(source.prefab,host.transform);go.name=placement.id;
                go.transform.SetLocalPositionAndRotation(placement.position,Quaternion.Euler(0,placement.yaw,0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
        }
    }
}
