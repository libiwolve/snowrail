using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class SettlementGenerationAssets
    {
        public const string Root="Assets/Settings/Settlements";
        public static T Asset<T>(string name,Action<T> initialize) where T:ScriptableObject
        {
            string path=Root+"/"+name+".asset";
            var a=AssetDatabase.LoadAssetAtPath<T>(path); if(a) return a;
            a=ScriptableObject.CreateInstance<T>(); initialize(a);a.name=name; AssetDatabase.CreateAsset(a,path); return a;
        }
        public static SettlementGenerationRequest[] Install()
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            var town=Asset<SettlementDefinition>("Town_ForestSupply",d=>
            {
                d.scale=SettlementScale.Town;d.livelihood=SettlementLivelihood.Forestry;
                d.heating=SettlementHeat.SharedBoiler;d.power=SettlementPower.LocalGenerator;
                d.water=SettlementWater.Delivered;d.food=SettlementFood.Imported|SettlementFood.Hunting;
                d.status=SettlementDesignStatus.Proposed;
                d.notes="城镇设计提案：林业与维修为生，主粮依赖铁路，狩猎补充；公共锅炉、小发电机，水由运输补给。数量仅为沙盘表现，不是玩法产量。";
                d.facilities=new[]{ F(SettlementFacility.Station),F(SettlementFacility.Platform),F(SettlementFacility.Warehouse),
                    F(SettlementFacility.Housing,7),F(SettlementFacility.Heating),F(SettlementFacility.Power),F(SettlementFacility.Workshop),F(SettlementFacility.WaterStore)};
            });
            var river=Asset<SettlementDefinition>("Town_RiverSupply",d=>
            {
                EditorUtility.CopySerialized(town,d);d.livelihood=SettlementLivelihood.Transport;
                d.food=SettlementFood.Imported|SettlementFood.Fishing|SettlementFood.Greenhouse;
                d.facilities=d.facilities.Concat(new[]{F(SettlementFacility.Greenhouse)}).ToArray();
                d.water=SettlementWater.SurfaceWater;
                d.notes="河湾暖站设计提案：运输补给与渔业，温室只补充稀缺蔬菜；未指定资源产量。既有样板保持独立，不以此清单反推已放置模型数量。";
            });
            var catalog=Asset<SettlementCatalog>("SettlementCatalog",c=>c.sites=new[]{
                new SettlementBinding{siteId=9445,displayName="坡台暖院",definition=town,seed=9445},new SettlementBinding{siteId=12941,displayName="河湾暖站",definition=river,seed=12941}});
            foreach(string path in new[]{TerraceTownReview.SettingsPath,"Assets/Settings/PcgSettings.asset"})
            {
                var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(path);
                if(!settings) throw new InvalidOperationException("找不到地图配置："+path);
                if(settings.settlementCatalog && settings.settlementCatalog!=catalog) throw new InvalidOperationException("已有其他聚落目录，请手工合并。");
                settings.settlementCatalog=catalog;EditorUtility.SetDirty(settings);
            }
            var kit=Asset<SettlementArtKit>("Town_ArtKit",BuildKit);
            Asset<SettlementArtKit>("Town_StructuresOnly",k=>{EditorUtility.CopySerialized(kit,k);k.details=new SettlementDetailRule[0];});
            var patterns=new[]{Asset<SettlementLayoutPattern>("Layout_Court",Court),
                Asset<SettlementLayoutPattern>("Layout_Terraces",Terraces),Asset<SettlementLayoutPattern>("Layout_Street",Street)};
            var requests=patterns.Select((p,i)=>Asset<SettlementGenerationRequest>("Generate_"+p.name,r=>
            {r.siteId=18974;r.seed=71+i*17;r.definition=town;r.layout=p;r.art=kit;})).ToArray();
            AssetDatabase.SaveAssets();return requests;
        }
        static SettlementFacilityCount F(SettlementFacility f,int count=1)=>new SettlementFacilityCount{facility=f,count=count};
        static void BuildKit(SettlementArtKit kit)
        {
            var list=new List<SettlementArtModule>();
            void Add(string key,SettlementFacility role,float scale,float yaw=0)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(TerraceTownReview.Root+"/Modules/"+key+".prefab");
                if(!prefab) throw new InvalidOperationException("模块缺失："+key);
                list.Add(new SettlementArtModule{id=key,prefab=prefab,facility=role,scale=scale,yawOffset=yaw,pathSurface=role==SettlementFacility.Platform});
            }
            Add("station",SettlementFacility.Station,.48f);Add("platform",SettlementFacility.Platform,.5f);
            Add("warehouse",SettlementFacility.Warehouse,.48f);Add("boiler",SettlementFacility.Heating,.62f);
            Add("generator",SettlementFacility.Power,1);Add("workshop",SettlementFacility.Workshop,.64f);Add("water",SettlementFacility.WaterStore,1);
            var old=AssetDatabase.LoadAssetAtPath<SettlementComposition>(TerraceTownReview.Root+"/TerraceComposition9445.asset");
            foreach(var entry in old.entrances)
            {
                var placed=old.modules.Single(m=>m.name==entry.moduleName);
                list.Add(new SettlementArtModule{id=placed.prefab.name,prefab=placed.prefab,facility=SettlementFacility.Housing,
                    scale=.56f,entrance=true,threshold=entry.threshold,outward=entry.outward});
            }
            kit.modules=list.ToArray();kit.foundationMaterial=old.foundationMaterial;kit.pathMaterial=old.pathMaterial;
            var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/PierTimber.mat");
            kit.details=new[]{new SettlementDetailRule{id="woodshed",beside=SettlementFacility.Housing,
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(TerraceTownReview.Root+"/Modules/FirewoodShelter.prefab"),
                offset=new Vector3(1.3f,0,-.2f),scale=.65f,chance=.6f,supportMaterial=wood,
                supportPoints=new[]{new Vector3(-.5f,.06f,-.31f),new Vector3(.5f,.06f,-.31f),new Vector3(-.5f,.06f,.31f),new Vector3(.5f,.06f,.31f)}},
                new SettlementDetailRule{id="backFence",beside=SettlementFacility.Housing,
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(TerraceTownReview.Root+"/Modules/YardFence.prefab"),
                offset=new Vector3(0,0,-1.35f),scale=.8f,chance=.75f,supportMaterial=wood,
                supportPoints=new[]{new Vector3(-.6f,.06f,0),new Vector3(.6f,.06f,0)}}};
        }
        static SettlementPlotRow Row(string id,SettlementFacility f,float x,float z,float endX,float endZ,int capacity,float facing=0)
            =>new SettlementPlotRow{id=id,district=f==SettlementFacility.Housing ? "Homes / "+id : "Services",facility=f,
                start=new Vector2(x,z),end=new Vector2(endX,endZ),capacity=capacity,facing=facing,laneDistance=1.7f};
        static IEnumerable<SettlementPlotRow> Services()
        {
            yield return Row("station",SettlementFacility.Station,-3,2,-3,2,1);
            yield return Row("platform",SettlementFacility.Platform,-3,3.2f,-3,3.2f,1);
            yield return Row("depot",SettlementFacility.Warehouse,-6.5f,1.8f,-6.5f,1.8f,1);
            yield return Row("heat",SettlementFacility.Heating,1,2,1,2,1);
            yield return Row("power",SettlementFacility.Power,4,2,4,2,1);
            yield return Row("workshop",SettlementFacility.Workshop,7,-1,7,-1,1);
            yield return Row("water",SettlementFacility.WaterStore,-1.2f,-.8f,-1.2f,-.8f,1);
        }
        static SettlementLane Lane(string name,params float[] p)=>new SettlementLane{name=name,width=.65f,
            points=Enumerable.Range(0,p.Length/2).Select(i=>new Vector2(p[2*i],p[2*i+1])).ToArray()};
        static void Court(SettlementLayoutPattern p)
        {
            p.displayName="围院式站镇";p.notes="住宅围绕开放公共院，站区与仓储集中在一侧。";
            p.rows=Services().Concat(new[]{Row("west",SettlementFacility.Housing,-4,-3,-4,-9,3,90),
                Row("east",SettlementFacility.Housing,4,-3,4,-9,3,270),Row("south",SettlementFacility.Housing,-1.5f,-10.5f,1.5f,-10.5f,2)}).ToArray();
            p.lanes=new[]{Lane("Station street",-6.5f,0,7,0),Lane("West court",-2.3f,0,-2.3f,-9),
                Lane("East court",2.3f,0,2.3f,-9),Lane("South court",-2.3f,-8.8f,2.3f,-8.8f)};
            p.openCourts=new[]{new Bounds(new Vector3(0,0,-4.5f),new Vector3(3.5f,1,5))};
        }
        static void Terraces(SettlementLayoutPattern p)
        {
            p.displayName="分台式林镇";p.notes="从坡台暖院提取的错落地块规则，供模块与种子替换。地块可独立调整，入户接点可沿弯路设置。";
            var old=AssetDatabase.LoadAssetAtPath<SettlementComposition>(TerraceTownReview.Root+"/TerraceComposition9445.asset");
            var rows=new List<SettlementPlotRow>();
            foreach(var service in new[]{("station",SettlementFacility.Station),("platform",SettlementFacility.Platform),
                ("warehouse",SettlementFacility.Warehouse),("boiler",SettlementFacility.Heating),("generator",SettlementFacility.Power),
                ("workshop",SettlementFacility.Workshop),("water",SettlementFacility.WaterStore)})
            {
                var m=old.modules.First(v=>v.prefab.name==service.Item1);
                rows.Add(Row(service.Item1,service.Item2,m.offset.x,m.offset.z,m.offset.x,m.offset.z,1,m.yaw));
            }
            int index=0;
            foreach(var entry in old.entrances)
            {
                var m=old.modules.Single(v=>v.name==entry.moduleName);
                var row=Row("house"+index++,SettlementFacility.Housing,m.offset.x,m.offset.z,m.offset.x,m.offset.z,1,
                    m.yaw+Mathf.Atan2(entry.outward.x,entry.outward.y)*Mathf.Rad2Deg);
                row.explicitLaneJoin=true;row.laneJoin=entry.laneJoin;rows.Add(row);
                // Leave room behind the east-facing lane for the deepest house variant in the shared kit.
                if(entry.moduleName=="North court house D")row.start=row.end=new Vector2(m.offset.x-.35f,m.offset.z);
            }
            // The original depot strip crossed the station body. Freight uses the open yard; do not reproduce that strip.
            p.rows=rows.ToArray();p.lanes=old.lanes.Where(l=>l.name!="Depot approach").Select(l=>new SettlementLane{name=l.name,width=l.width,
                points=l.name=="Station to common court" ? l.points.Skip(1).ToArray() : (Vector2[])l.points.Clone()}).ToArray();
            p.openCourts=(Bounds[])old.openCourts.Clone();
        }
        static void Street(SettlementLayoutPattern p)
        {
            p.displayName="长街式补给镇";p.notes="住宅沿主街相向展开，站区与生产设施位于街头。";
            p.rows=Services().Concat(new[]{Row("streetWest",SettlementFacility.Housing,-2,-3,-2,-12,4,90),
                Row("streetEast",SettlementFacility.Housing,2,-3,2,-12,4,270)}).ToArray();
            // One central street receives both sides' short entrances.
            foreach(var row in p.rows.Where(r=>r.facility==SettlementFacility.Housing)) row.laneDistance=2;
            p.lanes=new[]{Lane("Station street",-6.5f,0,7,0),Lane("Main street",0,0,0,-12.5f)};
            p.openCourts=new[]{new Bounds(new Vector3(0,0,0),new Vector3(2.8f,1,1.5f))};
            // Keep the water point to the side of the main street.
            p.rows.Single(r=>r.id=="water").start=p.rows.Single(r=>r.id=="water").end=new Vector2(-1.2f,-.8f);
        }
    }
}
