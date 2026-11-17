using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSmallSettlementAssets
    {
        public const string Folder="Assets/Art/WinterSmallSettlements";
        static T New<T>(string name) where T:ScriptableObject
        {var path=Folder+"/"+name+".asset";var asset=AssetDatabase.LoadAssetAtPath<T>(path);if(asset)return asset;asset=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(asset,path);return asset;}
        public static void Install()
        {
            try
            {
                if(File.Exists(Folder+"/VillageComposition.asset")&&File.Exists(Folder+"/DwellingComposition.asset"))throw new IOException("小聚落模板已完成，保留现有配置，请直接使用或编辑资产。");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var models=new WinterSmallSettlementModels(Folder+"/Modules");
                string[] names={"林屋","保温矮屋","储粮仓","公共炉房","储水柜","柴棚"};
                var prefabs=names.Select((name,index)=>models.Build(name,index)).ToArray();
                var kit=New<SettlementArtKit>("SharedArtKit");
                kit.modules=new[]{Module("cabin",SettlementFacility.Housing,prefabs[0]),Module("insulated",SettlementFacility.Housing,prefabs[1]),
                    Module("store",SettlementFacility.Warehouse,prefabs[2]),Module("heat",SettlementFacility.Heating,prefabs[3]),Module("water",SettlementFacility.WaterStore,prefabs[4])};
                kit.foundationMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Modules/炉铁.mat");
                kit.pathMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterSettledStations/压实雪路.mat");
                if(!kit.pathMaterial)kit.pathMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Modules/覆雪.mat");
                kit.clearance=.45f;
                kit.details=new[]{new SettlementDetailRule{id="wood",beside=SettlementFacility.Housing,prefab=prefabs[5],offset=new Vector3(3.2f,0,0),chance=.75f}};
                foreach(bool village in new[]{true,false})
                {
                    string key=village?"Village":"Dwelling";
                    var definition=New<SettlementDefinition>(key+"Definition");definition.scale=village?SettlementScale.Village:SettlementScale.Dwelling;
                    definition.livelihood=SettlementLivelihood.Forestry;definition.heating=village?SettlementHeat.SharedBoiler:SettlementHeat.HouseholdStoves;
                    definition.power=SettlementPower.None;definition.water=SettlementWater.MeltedSnow;definition.food=SettlementFood.Hunting|SettlementFood.Imported;
                    definition.status=SettlementDesignStatus.Proposed;
                    definition.facilities=village?new[]{Count(SettlementFacility.Housing,5),Count(SettlementFacility.Heating,1),Count(SettlementFacility.Warehouse,1),Count(SettlementFacility.WaterStore,1)}:
                        new[]{Count(SettlementFacility.Housing,1),Count(SettlementFacility.WaterStore,1)};
                    definition.notes="沙盘外观提案；住宅数量不等于人口或玩法产量。不设新站、不生成内部，实际位置由当前世界数据选址。";definition.Validate();
                    var layout=New<SettlementLayoutPattern>(key+"Layout");layout.supportedScale=definition.scale;layout.displayName=village?"林间小村":"林缘独居屋";
                    layout.rows=village?new[]{Row("west",SettlementFacility.Housing,-6,-6,-6,2,2,90),Row("east",SettlementFacility.Housing,6,-6,6,2,2,270),
                        Row("back",SettlementFacility.Housing,-5,10,-5,10,1,180),Row("heat",SettlementFacility.Heating,2,10,2,10,1,180),
                        Row("store",SettlementFacility.Warehouse,11,10,11,10,1,180),Row("water",SettlementFacility.WaterStore,0,3,0,3,1,180)}:
                        new[]{Row("home",SettlementFacility.Housing,0,0,0,0,1,180),Row("water",SettlementFacility.WaterStore,-3,-1,-3,-1,1,180)};
                    layout.lanes=village?new[]{Lane("村中雪路",new Vector2(0,-10),new Vector2(0,7)),Lane("北侧公共路",new Vector2(-5,7),new Vector2(11,7)),
                        Lane("南院连接",new Vector2(-3,-6),new Vector2(3,-6)),Lane("北院连接",new Vector2(-3,2),new Vector2(3,2))}:
                        new[]{Lane("门前雪径",new Vector2(.35f,-3),new Vector2(.35f,-5))};
                    layout.openCourts=new Bounds[0];
                    var request=New<SettlementGenerationRequest>(key+"Request");request.siteId=-1;request.seed=village?74103:74107;request.definition=definition;request.layout=layout;request.art=kit;
                    EditorUtility.SetDirty(kit);EditorUtility.SetDirty(definition);EditorUtility.SetDirty(layout);EditorUtility.SetDirty(request);
                    var composition=SettlementRecipeGenerator.Generate(request);composition.designNotes+=" Template only: siteId=-1 until data-side placement is consumed.";
                    var saved=New<SettlementComposition>(key+"Composition");EditorUtility.CopySerialized(composition,saved);Object.DestroyImmediate(composition);EditorUtility.SetDirty(saved);
                    if(saved.modules.Count(m=>(m.name.StartsWith("west/")||m.name.StartsWith("east/")||m.name.StartsWith("back/")||m.name.StartsWith("home/"))&&!m.name.Contains(" detail "))!=(village?5:1))throw new Exception("小聚落生成缺少住宅。");
                }
                AssetDatabase.SaveAssets();
                File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"assets.txt"),"Shared settlement schema: six exterior modules, Village/Dwelling definitions, layouts, requests and compositions saved. No world location claimed; placement follows data-side selection.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static SettlementArtModule Module(string id,SettlementFacility facility,GameObject prefab)=>new SettlementArtModule{id=id,facility=facility,prefab=prefab};
        static SettlementFacilityCount Count(SettlementFacility facility,int count)=>new SettlementFacilityCount{facility=facility,count=count};
        static SettlementPlotRow Row(string id,SettlementFacility facility,float x,float z,float endX,float endZ,int count,float facing)=>
            new SettlementPlotRow{id=id,district=facility==SettlementFacility.Housing?"住所":"公共外观",facility=facility,start=new Vector2(x,z),end=new Vector2(endX,endZ),capacity=count,facing=facing+180};
        static SettlementLane Lane(string name,Vector2 a,Vector2 b)=>new SettlementLane{name=name,width=.7f,points=new[]{a,b}};
    }
}
