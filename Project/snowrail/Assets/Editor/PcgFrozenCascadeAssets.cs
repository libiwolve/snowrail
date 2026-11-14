using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgFrozenCascadeAssets
    {
        public const string Folder="Assets/Art/P1WaterTransitions";
        public const string ProfilePath="Assets/Settings/LongJourneyP1/P1FrozenCascades.asset";
        public static PcgFrozenCascadeProfile CreateReviewedProfile(Material material)
        {
            var saved=AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(ProfilePath);
            if(saved){saved.Validate();return saved;}
            var profile=ScriptableObject.CreateInstance<PcgFrozenCascadeProfile>();profile.name="P1FrozenCascades";profile.material=material;
            profile.sites=new[]{new PcgFrozenCascadeSite{id="p1-frozen-cascade-827535",upstreamCell=827535,downstreamCell=827534,
                expectedTop=12.421552658081055f,expectedBottom=7.315047264099121f}};
            profile.Validate();AssetDatabase.CreateAsset(profile,ProfilePath);AssetDatabase.SaveAssets();return profile;
        }
        public static GameObject BuildInto(Transform parent,PcgWorldRecipe world,MapData map)
        {
            var profile=AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(ProfilePath);
            if(!profile)throw new InvalidOperationException("缺已配置的冻瀑资产："+ProfilePath);
            profile.Validate();if(!profile.enabled)return null;
            if(Directory.Exists(Folder)&&Directory.GetFiles(Folder,"*",SearchOption.AllDirectories).Any(p=>!p.EndsWith(".meta",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("已有冻瀑资产，请保留并先核对，未覆盖："+Folder);
            var root=new GameObject("P1 reviewed frozen cascades");root.transform.SetParent(parent,false);
            var layer=root.AddComponent<PcgFrozenCascadeLayer>();layer.profile=profile;layer.terrainRevision=world.mapSource.Revision;
            try
            {
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                foreach(var site in profile.sites.Where(s=>s.enabled))
                {
                    var mesh=PcgFrozenCascadeGeometry.Build(map,profile,site,out var origin);
                    try
                    {
                        foreach(var vertex in mesh.vertices)
                        {
                            var p=vertex+origin;var cell=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z);
                            if(!cell.HasWater||map.Layout.IsSettlementCell(cell.Index)||map.Placement==null||
                                map.Placement.RailDistance(p.x,p.z,world.settings.clearance.trackHalfWidth+2)<=world.settings.clearance.trackHalfWidth)
                                throw new InvalidOperationException("冻瀑几何超出水格或侵入共享净空："+site.id);
                        }
                        AssetDatabase.CreateAsset(mesh,Folder+"/"+site.id+".asset");
                        var part=new GameObject(site.id);part.transform.SetParent(root.transform,false);part.transform.localPosition=origin;
                        part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=profile.material;
                    }
                    catch{if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);throw;}
                }
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/FrozenCascades.prefab");AssetDatabase.SaveAssets();return root;
            }
            catch{Object.DestroyImmediate(root);throw;}
        }
        public static GameObject VerifyPrefab(PcgWorldRecipe world,MapData map)
        {
            var profile=AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(ProfilePath);
            if(!profile)throw new InvalidOperationException("缺已配置的冻瀑资产。");
            profile.Validate();if(!profile.enabled)return null;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/FrozenCascades.prefab");
            if(!prefab||prefab.GetComponent<PcgFrozenCascadeLayer>()?.profile!=profile)throw new InvalidOperationException("冻瀑预制体或配置连接缺失。");
            if(prefab.transform.childCount!=profile.sites.Count(s=>s.enabled))throw new InvalidOperationException("冻瀑地点配置与资产不一致，需重新生成模块。");
            foreach(var site in profile.sites.Where(s=>s.enabled))
            {
                var mesh=PcgFrozenCascadeGeometry.Build(map,profile,site,out var origin);
                try
                {
                    var part=prefab.transform.Find(site.id);var filter=part?part.GetComponent<MeshFilter>():null;var renderer=part?part.GetComponent<MeshRenderer>():null;
                    if(!part||Vector3.Distance(part.localPosition,origin)>.001f||!filter||!filter.sharedMesh||!renderer||renderer.sharedMaterial!=profile.material||
                        !mesh.vertices.SequenceEqual(filter.sharedMesh.vertices)||!mesh.triangles.SequenceEqual(filter.sharedMesh.triangles)||!mesh.colors.SequenceEqual(filter.sharedMesh.colors))
                        throw new InvalidOperationException("冻瀑数据或形状配置已变化，保留旧资产，需重新生成模块："+site.id);
                    foreach(var vertex in mesh.vertices)
                    {
                        var p=origin+vertex;var cell=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z);
                        if(!cell.HasWater||map.Layout.IsSettlementCell(cell.Index)||map.Placement==null||
                            map.Placement.RailDistance(p.x,p.z,world.settings.clearance.trackHalfWidth+2)<=world.settings.clearance.trackHalfWidth)
                            throw new InvalidOperationException("已保存冻瀑侵入当前净空或非水格："+site.id);
                    }
                }
                finally{Object.DestroyImmediate(mesh);}
            }
            return prefab;
        }
        public static GameObject InstantiateVerified(Transform parent,PcgWorldRecipe world,MapData map)
        {
            var prefab=VerifyPrefab(world,map);if(!prefab)return null;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            instance.GetComponent<PcgFrozenCascadeLayer>().terrainRevision=world.mapSource.Revision;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.GetComponent<PcgFrozenCascadeLayer>());
            return instance;
        }
    }
}
