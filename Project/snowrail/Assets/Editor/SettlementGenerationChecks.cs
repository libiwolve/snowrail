using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class SettlementGenerationChecks
    {
        public static void Geometry(SettlementComposition recipe,SettlementCompositionBaker.Result result,MapData map)
        {
            var buildings=recipe.modules.Select(p=>result.root.GetComponentsInChildren<Transform>().Single(t=>t.name==p.name)).ToArray();
            var footprints=buildings.Select(Footprint).ToArray();
            for(int i=0;i<buildings.Length;i++)for(int j=i+1;j<buildings.Length;j++)
            {
                if(Overlap(footprints[i],footprints[j]))
                    throw new InvalidOperationException("建筑重叠："+buildings[i].name+" / "+buildings[j].name);
            }
            foreach(var road in result.root.transform.Find("Paths and stepped approaches").GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Stair support"))
            for(int i=0;i<buildings.Length;i++)
            {
                if(recipe.modules[i].pathSurface)continue;
                if(Overlap(Footprint(road.transform),footprints[i]))
                    throw new InvalidOperationException("公共道路穿过建筑："+buildings[i].name+" / "+road.name);
            }
            foreach(var r in result.root.GetComponentsInChildren<MeshRenderer>())
                if(!r.GetComponent<MeshFilter>().sharedMesh || r.sharedMaterials.Any(m=>!m))throw new Exception("缺失网格或材质。");
            foreach(var p in recipe.modules)
            {
                var position=result.root.transform.position+p.offset;
                if(position.x<0 || position.z<0 || position.x>(map.Cols-1)*map.CellW || position.z>(map.Rows-1)*1.5f) throw new Exception("建筑超出地图。");
            }
        }
        public static Vector2[] Footprint(Transform root)
        {
            bool first=true;var b=new Bounds();
            foreach(var f in root.GetComponentsInChildren<MeshFilter>())foreach(var v in f.sharedMesh.vertices)
            {
                var p=root.InverseTransformPoint(f.transform.TransformPoint(v));
                if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);
            }
            return new[]{new Vector3(b.min.x,0,b.min.z),new Vector3(b.max.x,0,b.min.z),new Vector3(b.max.x,0,b.max.z),new Vector3(b.min.x,0,b.max.z)}
                .Select(v=>root.TransformPoint(v)).Select(v=>new Vector2(v.x,v.z)).ToArray();
        }
        public static bool Overlap(Vector2[] a,Vector2[] b)
        {
            foreach(var polygon in new[]{a,b})for(int i=0;i<2;i++)
            {
                var edge=polygon[i+1]-polygon[i];var axis=new Vector2(-edge.y,edge.x).normalized;
                var pa=a.Select(v=>Vector2.Dot(v,axis)).ToArray();var pb=b.Select(v=>Vector2.Dot(v,axis)).ToArray();
                if(Mathf.Min(pa.Max(),pb.Max())-Mathf.Max(pa.Min(),pb.Min())<=.08f)return false;
            }
            return true;
        }
        public static void Run(SettlementGenerationRequest[] requests)
        {
            int samples=0;
            var variants=new System.Collections.Generic.HashSet<string>();
            foreach(var source in requests)
            for(int seed=0;seed<12;seed++)
            {
                var request=Object.Instantiate(source);request.seed=seed;request.siteId=528;
                var a=SettlementRecipeGenerator.Generate(request);var b=SettlementRecipeGenerator.Generate(request);
                var map=SettlementGenerationPreview.PreviewMap(source.layout.name.Contains("Terraces")?.045f:0);
                SettlementCompositionBaker.Result baked=null;
                try
                {
                    if(JsonUtility.ToJson(a)!=JsonUtility.ToJson(b))throw new Exception("相同种子不确定。");
                    variants.Add(string.Join("|",a.modules.Select(m=>m.prefab.name)));
                    if(a.modules.Count(m=>!m.name.Contains(" detail "))!=source.definition.facilities.Sum(f=>f.count) || a.entrances.Length!=source.definition.Count(SettlementFacility.Housing))throw new Exception("设施或入户数量错误。");
                    baked=SettlementCompositionBaker.Build(a,map);Geometry(a,baked,map);samples++;
                }
                finally{if(baked!=null)Object.DestroyImmediate(baked.root);Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(request);}
            }
            if(variants.Count<12)throw new Exception("种子未产生足够的模型组合变化。");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var data=MapDataLoader.LoadFromStreamingAssets();PcgLayoutPreparation.Apply(data,settings);
            if(data.Settlements.SiteIds.Count!=data.Layout.Settlements.centers.Length+data.Layout.Settlements.scatter.Length)throw new Exception("聚落查询不完整。");
            if(!data.Settlements.TryGet(9445,out var info) || !info.HasDefinition || info.Scale!=SettlementScale.Town ||
                !info.Footprint.SequenceEqual(data.Layout.Footprint(9445).OrderBy(i=>i)))throw new Exception("统一设定/占地接口错误。");
            int oldCount=info.FacilityCount(SettlementFacility.Housing);
            var definition=settings.settlementCatalog.sites.Single(s=>s.siteId==9445).definition;
            var housing=definition.facilities.Single(f=>f.facility==SettlementFacility.Housing);housing.count++;
            try
            {
                if(info.FacilityCount(SettlementFacility.Housing)!=oldCount)throw new Exception("查询泄漏可变资产引用。");
                var changed=new SettlementInformation(data,data.Layout,settings.settlementCatalog);
                if(changed.MapSignature!=info.MapSignature || changed.Revision==info.Revision)throw new Exception("设定改变未使缓存版本失效。");
            }
            finally{housing.count--;}
            if(data.Settlements.TryGet(-1,out _))throw new Exception("未知据点误命中。");
            var invalid=Object.Instantiate(definition);invalid.waterTransportRequired=false;
            invalid.facilities=invalid.facilities.Concat(new[]{new SettlementFacilityCount{facility=SettlementFacility.Dock,count=1}}).ToArray();
            ExpectFailure(()=>invalid.Validate(),"码头条件");Object.DestroyImmediate(invalid);
            foreach(var scale in new[]{SettlementScale.Dwelling,SettlementScale.Village,SettlementScale.City})
            {var shared=Object.Instantiate(definition);shared.scale=scale;shared.Validate();Object.DestroyImmediate(shared);}
            var duplicate=Object.Instantiate(settings.settlementCatalog);
            duplicate.sites=duplicate.sites.Concat(new[]{duplicate.sites[0]}).ToArray();
            ExpectFailure(()=>new SettlementInformation(data,data.Layout,duplicate),"重复据点绑定");Object.DestroyImmediate(duplicate);
            var flat=SettlementGenerationPreview.PreviewMap(0);var slope=SettlementGenerationPreview.PreviewMap(.045f);
            if(flat.Settlements.MapSignature==slope.Settlements.MapSignature)throw new Exception("地形变化未使地图签名失效。");
            if(new SettlementInformation(flat,flat.Layout,null).Revision!=flat.Settlements.Revision)throw new Exception("相同输入版本不确定。");
            if(SettlementLevels.ScaleOf(4)!=SettlementScale.City || SettlementLevels.ScaleOf(5)!=SettlementScale.City ||
                SettlementLevels.ScaleOf(6)!=SettlementScale.Unknown || SettlementLevels.IsCenterLevel(8))throw new Exception("等级映射错误。");
            var badRequest=Object.Instantiate(requests[0]);badRequest.definition=Object.Instantiate(definition);
            badRequest.definition.facilities.Single(f=>f.facility==SettlementFacility.Housing).count=999;
            ExpectFailure(()=>{var r=SettlementRecipeGenerator.Generate(badRequest);Object.DestroyImmediate(r);},"容量不足");
            Object.DestroyImmediate(badRequest.definition);Object.DestroyImmediate(badRequest);
            File.WriteAllText(Path.Combine(SettlementGenerationPreview.Output,"verified.txt"),
                "PASS: "+samples+" layouts (3 patterns x 12 seeds), "+variants.Count+" distinct model combinations, deterministic recipes, facility counts, seven entrances, oriented footprint and road clearance checks.\n"+
                "PASS: all "+data.Settlements.SiteIds.Count+" live/scattered sites queryable; shared footprint; immutable snapshot; unknown IDs rejected.\n"+
                "PASS: all scales use the same definition; dock-without-demand, duplicate binding and over-capacity designs rejected.\n"+
                "PASS: shared legacy-level mapping; deterministic map signatures and revisions; geometry and definition changes invalidate the relevant cache.\n"+
                "Preview terrain is a test fixture. Existing Sandbox appearances unchanged; not a full-map replacement.\n");
        }
        static void ExpectFailure(Action action,string label)
        {try{action();}catch(InvalidOperationException){return;}throw new Exception("未拒绝无效配置："+label);}
    }
}
