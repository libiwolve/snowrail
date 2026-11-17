using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Restores configured presentation when reusing persistent V05 terrain and forest chunks.
    internal static class WinterScenePresentation
    {
        public static void Restore(PcgWorldPresentation p,MapData map,RailCurveSource rail,
            MapProtectedSurface surface,string folder,bool createSpring)
        {
            var old=Object.FindObjectOfType<PcgThermalShoreLayer>();
            if(!old)throw new InvalidOperationException("基础场景缺少泉岸层，不能猜测世界根节点。");
            var parent=old.transform.parent;
            if(!parent||Vector3.Distance(parent.position,p.world.mapSource.RootOffset)>.001f)
                throw new InvalidOperationException("基础场景与配方的世界原点不一致。");
            Object.DestroyImmediate(old.gameObject);
            string prefabPath=folder+"/RestoredSpring.prefab";
            if(p.thermalShore&&p.thermalShore.enabled)
            {
                if(createSpring)
                {
                    var generated=PcgThermalShoreBuilder.BuildInto(parent,p,map,surface,folder+"/ThermalShore");
                    if(!PrefabUtility.SaveAsPrefabAssetAndConnect(generated,prefabPath,InteractionMode.AutomatedAction))
                        throw new IOException("恢复泉岸预制体保存失败。");
                }
                else
                {
                    var source=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if(!source)throw new IOException("缺少第一场景重建的泉岸预制体。");
                    PrefabUtility.InstantiatePrefab(source,parent);
                }
            }
            var existing=Object.FindObjectOfType<PcgLandmarkLayer>();
            if(!existing)throw new InvalidOperationException("基础场景缺少遗迹层。");
            var profile=PcgSourceWorldBuilder.ResolveLandmarks(p);
            var places=PcgLandmarkPlacement.Plan(map,p,profile,rail);
            foreach(Transform child in existing.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            existing.profile=profile;existing.terrainRevision=p.world.mapSource.Revision;existing.curveHash=rail.File.pHash;
            foreach(var place in places)
            {
                var request=profile.landmarks.Single(x=>x.id==place.id);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(request.prefab,existing.transform);
                instance.name=place.id;instance.transform.localPosition=place.position;instance.transform.localRotation=Quaternion.Euler(0,place.yaw,0);
            }
        }

        public static void Verify(PcgWorldPresentation p)
        {
            var shore=Object.FindObjectOfType<PcgThermalShoreLayer>();
            if(p.thermalShore&&p.thermalShore.enabled)
            {
                if(!shore||shore.profile!=p.thermalShore)throw new InvalidDataException("保存场景的泉岸与当前配方不一致。");
                if(p.thermalShore.warmWater&&p.thermalShore.warmWater.enabled&&
                    !shore.transform.Find(PcgThermalWaterBuilder.Name))throw new InvalidDataException("保存场景遗漏温泉活水层。");
                if(p.thermalShore.shelves&&!shore.transform.Find(PcgSpringShelfBuilder.Name))throw new InvalidDataException("保存场景遗漏矿华阶沿。");
            }
            else if(shore)throw new InvalidDataException("配方已关闭泉岸，保存场景仍有旧泉岸层。");
            var profile=PcgSourceWorldBuilder.ResolveLandmarks(p);
            var layer=Object.FindObjectOfType<PcgLandmarkLayer>();
            if(!layer||layer.profile!=profile)throw new InvalidDataException("保存场景的遗迹配置与源不一致。");
            var requests=profile.enabled?profile.landmarks.Where(x=>x.enabled).ToArray():new PcgLandmarkRequest[0];
            if(layer.transform.childCount!=requests.Length)throw new InvalidDataException("保存场景的遗迹数量不符。");
            foreach(var request in requests)
            {
                var child=layer.transform.Find(request.id);
                if(!child||PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject)!=request.prefab)
                    throw new InvalidDataException("保存场景未使用当前遗迹预制体："+request.id);
            }
        }
    }
}
