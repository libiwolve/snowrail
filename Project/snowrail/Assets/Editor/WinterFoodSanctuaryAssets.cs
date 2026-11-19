using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class WinterFoodSanctuaryAssets
    {
        public const string Folder="Assets/Art/WinterFoodSanctuaryV01";
        static T New<T>(string name)where T:ScriptableObject
        {var existing=AssetDatabase.LoadAssetAtPath<T>(Folder+"/"+name+".asset");if(existing)return existing;var asset=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(asset,Folder+"/"+name+".asset");return asset;}
        public static void Install()
        {
            try{Ensure();File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"assets.txt"),
                Folder+"/SanctuaryRequest.asset: 12 hex crop shelters (wheat/potato), 6 homes, 3 grain stores, 1 heating plant, 1 water store, 1 workshop. Source assets only; map siting and transport pending. No production balance or interiors.");EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        public static void Ensure(bool completePartial=false)
        {
            if(AssetDatabase.LoadAssetAtPath<SettlementComposition>(Folder+"/SanctuaryComposition.asset"))return;
            if(Directory.Exists(Folder)&&!completePartial)throw new IOException("粮食盆地资产目录未完成，保留现场，请先检查。");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var models=new WinterFoodSanctuaryModels(Folder+"/Modules");
            var potato=models.Crop("土豆暖棚",false);var wheat=models.Crop("小麦暖棚",true);
            var small=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(WinterSmallSettlementAssets.Folder+"/SharedArtKit.asset");
            var city=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(WinterCityAssets.Folder+"/CityArtKit.asset");
            if(!small||!city)throw new InvalidOperationException("缺少既有住宅/供热/粮仓外观。");
            var kit=New<SettlementArtKit>("SanctuaryArtKit");
            kit.modules=new[]{new SettlementArtModule{id="potato",facility=SettlementFacility.Greenhouse,prefab=potato},new SettlementArtModule{id="wheat",facility=SettlementFacility.Greenhouse,prefab=wheat}}
                .Concat(small.modules.Where(m=>m.facility==SettlementFacility.Housing||m.facility==SettlementFacility.Warehouse||m.facility==SettlementFacility.WaterStore))
                .Concat(city.modules.Where(m=>m.facility==SettlementFacility.Heating||m.facility==SettlementFacility.Workshop||m.facility==SettlementFacility.Power)).ToArray();
            kit.foundationMaterial=small.foundationMaterial;kit.pathMaterial=small.pathMaterial;kit.clearance=.35f;
            var definition=New<SettlementDefinition>("SanctuaryDefinition");definition.scale=SettlementScale.Village;definition.livelihood=SettlementLivelihood.Farming;
            definition.heating=SettlementHeat.Geothermal;definition.power=SettlementPower.LocalGenerator;definition.water=SettlementWater.SurfaceWater;definition.food=SettlementFood.Greenhouse;
            definition.status=SettlementDesignStatus.Proposed;
            definition.facilities=new[]{Count(SettlementFacility.Greenhouse,12),Count(SettlementFacility.Housing,6),Count(SettlementFacility.Warehouse,3),Count(SettlementFacility.Heating,1),Count(SettlementFacility.WaterStore,1),Count(SettlementFacility.Workshop,1),Count(SettlementFacility.Power,1)};
            definition.notes="用户桃花源：隐蔽山间粮食盆地，可外供土豆/小麦。村庄是本轮居住规模，种植面积独立扩展。地热暖棚为待选址验证的外观提案；不将可视作物数当作产量，不声称供给平衡已实现。";
            var layout=New<SettlementLayoutPattern>("SanctuaryLayout");layout.supportedScale=SettlementScale.Village;layout.displayName="群山粮仓 · 桃花源";
            var rows=new List<SettlementPlotRow>();
            for(int r=0;r<3;r++)for(int c=0;c<4;c++)
            {
                var row=Row("crop-"+r+"-"+c,SettlementFacility.Greenhouse,-23+c*14+(r%2)*2,-15+r*13,1,0);
                row.moduleId=(c+r)%3==0?"wheat":"potato";row.district="六边暖棚种植区";rows.Add(row);
            }
            rows.AddRange(new[]{Row("homes-a",SettlementFacility.Housing,33,-16,3,90),Row("homes-b",SettlementFacility.Housing,41,-12,3,90),
                Row("grain",SettlementFacility.Warehouse,-20,-28,3,0),Row("heat",SettlementFacility.Heating,25,28,1,0),
                Row("water",SettlementFacility.WaterStore,13,27,1,0),Row("repair",SettlementFacility.Workshop,-9,28,1,0),Row("power",SettlementFacility.Power,-23,28,1,0)});
            layout.rows=rows.ToArray();layout.lanes=new[]{Lane("田间装运路",-30,-22,30,-22),Lane("住区步道",28,-22,28,23),Lane("供热检修路",-15,22,29,22)};
            var request=New<SettlementGenerationRequest>("SanctuaryRequest");request.siteId=-1;request.seed=121201;request.definition=definition;request.layout=layout;request.art=kit;
            definition.Validate();var composition=SettlementRecipeGenerator.Generate(request);AssetDatabase.CreateAsset(composition,Folder+"/SanctuaryComposition.asset");
            foreach(var asset in new ScriptableObject[]{kit,definition,layout,request})EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();
        }
        public static void CompletePowerAndSave()
        {
            try
            {
                if(File.Exists(Folder+"/SanctuaryComposition.asset"))throw new IOException("已完成的粮食资产不覆盖。");
                Ensure(true);
                File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"assets.txt"),
                    Folder+"/SanctuaryRequest.asset: 25 modules, 12 crop shelters (wheat/potato), 6 homes, 3 grain stores, heat/water/workshop/power. Source templates only; basin siting and transport pending. No interiors or simulated production.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static SettlementFacilityCount Count(SettlementFacility facility,int count)=>new SettlementFacilityCount{facility=facility,count=count};
        static SettlementPlotRow Row(string id,SettlementFacility facility,float x,float z,int count,float yaw)=>new SettlementPlotRow
        {id=id,district="粮食村配套",facility=facility,start=new Vector2(x,z),end=new Vector2(x+(facility==SettlementFacility.Warehouse?(count-1)*8:0),z+(facility==SettlementFacility.Housing?(count-1)*8:0)),capacity=count,facing=yaw};
        static SettlementLane Lane(string name,float x,float z,float bx,float bz)=>new SettlementLane{name=name,width=1.4f,points=new[]{new Vector2(x,z),new Vector2(bx,bz)}};
    }
}
