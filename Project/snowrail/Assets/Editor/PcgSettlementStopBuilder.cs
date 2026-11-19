using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class PcgSettlementStopBuilder
    {
        internal static void BuildInto(Transform root,PcgWorldPresentation world,IMapSurface surface,string curveHash,string folder,string relative)
        {
            foreach(var stop in world.settlementStops??Array.Empty<PcgSettlementRailStop>())
            {
                if(!stop)throw new InvalidOperationException("停靠点来源缺失。");
                stop.Validate(world.world,curveHash,world.landscape.ContentFingerprint);
                string key=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(stop));
                PcgCorridorForestExclusion.Apply(root,new[]{stop.appearance},world,surface,folder+"/"+key,relative+"/"+key,
                    AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(stop)).ToString());
                var layers=root.GetComponentsInChildren<PcgSettlementStopLayer>(true).Where(l=>l.source==stop).ToArray();
                if(layers.Length>1)throw new InvalidOperationException("停靠点外观重复："+stop.name);
                if(layers.Length==1)continue;
                var host=new GameObject(stop.displayName);host.transform.SetParent(root,false);host.AddComponent<PcgSettlementStopLayer>().source=stop;
                var go=(GameObject)PrefabUtility.InstantiatePrefab(stop.appearance.prefab,host.transform);
                go.transform.localPosition=stop.appearance.position;go.transform.localRotation=Quaternion.Euler(stop.appearance.rotation);
            }
        }
    }
}
