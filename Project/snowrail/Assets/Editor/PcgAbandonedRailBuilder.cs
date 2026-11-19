using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    public static class PcgAbandonedRailBuilder
    {
        public static void Validate(PcgWorldPresentation world,RailCurveSource trunk)
        {
            foreach(var profile in world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>())
            {
                if(!profile)throw new InvalidDataException("废弃铁路配置引用缺失。");
                if(!profile.enabled)continue;
                var doc=profile.Read();
                if(doc.terrainRevision!=world.world.mapSource.Revision||doc.curvePointsHash!=trunk.File.pHash||
                    doc.landscapeFingerprint!=world.landscape.ContentFingerprint||
                    Vector3.Distance(doc.rootOffset,trunk.RootOffset)>.001f||Mathf.Abs(doc.railTopOffset-trunk.RailTopOffset)>.001f)
                    throw new InvalidDataException("废弃支线与现役地形或主轨道不同源："+profile.name);
                var curve=trunk.Curves.Single(c=>c.pathId==doc.junction.pathId);
                var spline=new TrainRailSpline(PcgBranchPresentation.Points(curve),curve.step,1,0,0,0);
                if(doc.junction.sArc<0||doc.junction.sArc>spline.Length||
                    Vector3.Distance(spline.PositionAt(doc.junction.sArc),doc.junction.world)>.002f)
                    throw new InvalidDataException("废弃支线没有实际接到现役主线。");
                var forward=doc.worldPoints[1]-doc.worldPoints[0];forward.y=0;
                var tangent=doc.junction.tangent;tangent.y=0;
                if(Vector3.Angle(forward,tangent)>3)
                    throw new InvalidDataException("废弃支线岔口切向不一致。");
                if(profile.railSurface.train!=world.railSurface.train||
                    Mathf.Abs(profile.railSurface.railWidth-world.railSurface.railWidth)>.0001f)
                    throw new InvalidDataException("废弃支线轨距/轨面来源与主轨不一致。");
            }
        }

        public static int BuildInto(Transform root,PcgWorldPresentation world,IMapSurface surface,RailCurveSource trunk,string folder,string relative)
        {
            Validate(world,trunk);int removed=0;
            foreach(var profile in world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>())
            {
                if(!profile.enabled)continue;
                var existing=root.GetComponentsInChildren<PcgAbandonedRailLayer>(true).Where(l=>l.profile==profile).ToArray();
                if(existing.Length>1||existing.Any(l=>l.routeSha256!=profile.expectedRouteSha256))
                    throw new InvalidDataException("现役废弃支线重复或含不同源改动，保留现场。");
                string key=profile.expectedRouteSha256.Substring(0,16);
                removed+=PcgCorridorForestExclusion.Apply(root,new[]{profile.appearance},world,surface,folder+"/"+key,
                    relative+"/"+key,profile.expectedRouteSha256);
                if(existing.Length==1)continue;
                var host=new GameObject(profile.name);host.transform.SetParent(root,false);
                var marker=host.AddComponent<PcgAbandonedRailLayer>();marker.profile=profile;marker.routeSha256=profile.expectedRouteSha256;
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(profile.appearance.prefab,host.transform);
                instance.transform.localPosition=Vector3.zero;instance.transform.localRotation=Quaternion.identity;
                instance.transform.localScale=Vector3.one;
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }
            return removed;
        }
    }
}
