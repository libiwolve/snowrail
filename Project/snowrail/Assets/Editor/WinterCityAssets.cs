using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class WinterCityAssets
    {
        public const string Folder="Assets/Art/WinterCityVariedV03";
        static T New<T>(string name)where T:ScriptableObject {var a=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(a,Folder+"/"+name+".asset");return a;}
        public static void Ensure()
        {
            if(AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(Folder+"/CityRequest.asset"))return;
            if(Directory.Exists(Folder))throw new IOException("城市外观目录已存在但未完成，保留现有内容，请先检查。");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var models=new WinterCityModels(Folder+"/Modules");
            var housing=new List<SettlementArtModule>();
            foreach(int floors in new[]{2,3,4,5,6,8,9})
            {
                float w=floors<=3?6.2f:floors>=8?6.8f:7.8f;
                var prefab=models.Build(floors+"层寒地住宅",floors%2,true,floors,w,floors>=8?6.3f:5.6f);
                housing.Add(Module("home"+floors,SettlementFacility.Housing,prefab));
            }
            var small=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(WinterSmallSettlementAssets.Folder+"/SharedArtKit.asset");
            if(!small)throw new Exception("城市外观需要已建立的小聚落公共仓库素材。");
            var art=New<SettlementArtKit>("CityArtKit");art.modules=housing.Concat(new[]{
                Module("boiler",SettlementFacility.Heating,models.Build("集中供热厂",2)),
                Module("works",SettlementFacility.Workshop,models.Build("维修与生产库",3)),
                Module("power",SettlementFacility.Power,models.Build("独立发电房",4)),
                Module("water",SettlementFacility.WaterStore,models.Build("保温水塔",5)),
                Module("store",SettlementFacility.Warehouse,small.modules.Single(m=>m.facility==SettlementFacility.Warehouse).prefab)}).ToArray();
            art.foundationMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Modules/旧混凝土.mat");art.pathMaterial=small.pathMaterial;art.clearance=.65f;
            var d=New<SettlementDefinition>("CityDefinition");d.scale=SettlementScale.City;d.livelihood=SettlementLivelihood.Mixed;
            d.heating=SettlementHeat.DistrictHeating;d.power=SettlementPower.LocalGenerator;d.water=SettlementWater.MeltedSnow;d.food=SettlementFood.Imported|SettlementFood.Fungi;
            d.status=SettlementDesignStatus.Proposed;d.facilities=new[]{Count(SettlementFacility.Housing,64),Count(SettlementFacility.Heating,2),Count(SettlementFacility.Workshop,4),Count(SettlementFacility.Power,2),Count(SettlementFacility.Warehouse,4),Count(SettlementFacility.WaterStore,2)};
            d.notes="用户要求城市显著更密更大：64幢二至九层住宅形成错位、转向的密集街区；高层集中于内侧、低层坡屋顶住宅嵌入边缘，合计78外观模块。数量不代表人口；供热与生产区集中布置。仅沙盘外观，无内部，无新轨道/停靠，生计和人口仍提案。";d.Validate();
            var l=New<SettlementLayoutPattern>("CityLayout");l.displayName="工业庇护城";l.supportedScale=SettlementScale.City;
            var rows=new List<SettlementPlotRow>();var lanes=new List<SettlementLane>();
            // Distinct local street directions and staggered parcels retain density without a city-wide chessboard.
            int block=0;
            foreach(int side in new[]{-1,1})foreach(int half in new[]{-1,1})
            {
                float turn=new[]{-6f,4f,7f,-3f}[block];
                var rotation=Quaternion.Euler(0,turn,0);
                Vector2 Place(float x,float z){var v=rotation*new Vector3(x,0,z);return new Vector2(side*21+v.x,half*20+v.z);}
                for(int r=0;r<4;r++)for(int c=0;c<4;c++)
                {
                    float x=-14+c*9.3f+(r%2==0?-.65f:1.1f);
                    float z=new[]{-13.5f,-4.8f,4.5f,14f}[r]+new[]{0f,.65f,-.4f,.25f}[c];
                    var at=Place(x,z);float radius=at.magnitude;
                    int floors=radius<22?(((r+c+block)%3==0)?9:8):radius<33?new[]{4,6,5}[(r+2*c+block)%3]:new[]{2,4,3}[(r+c+block)%3];
                    // Low buildings among the central blocks create visible gaps in the skyline.
                    if((block==1&&r==1&&c==2)||(block==2&&r==2&&c==1))floors=3;
                    var row=Row("ward"+block+"_"+r+"_"+c,SettlementFacility.Housing,at.x,at.y,at.x,at.y,1,turn+(r%2==0?0:180));
                    row.moduleId="home"+floors;row.district=new[]{"西南旧街混合住区","西北增建楼群","东南供热住区","东北旧院与公寓"}[block];rows.Add(row);
                }
                // Short neighbourhood alleys follow the local grid; none crosses the entire city.
                foreach(float z in new[]{-9.1f,9.2f})
                {
                    var a=Place(-20,z);var b=Place(20,z);lanes.Add(Lane("住区短巷",a.x,a.y,b.x,b.y,.85f));
                }
                block++;
            }
            rows.AddRange(new[]{Row("heatA",SettlementFacility.Heating,-24,-48,-24,-48,1,176),Row("heatB",SettlementFacility.Heating,-10,-47,-10,-47,1,176),
                Row("worksA",SettlementFacility.Workshop,-47,-27,-47,-13,2,270),Row("worksB",SettlementFacility.Workshop,16,-47,30,-46,2,180),
                Row("powerA",SettlementFacility.Power,47,-25,47,-25,1,90),Row("powerB",SettlementFacility.Power,46,-11,46,-11,1,94),
                Row("storeA",SettlementFacility.Warehouse,47,4,47,14,2,90),Row("storeB",SettlementFacility.Warehouse,45,26,43,37,2,84),
                Row("waterA",SettlementFacility.WaterStore,-28,44,-28,44,1,4),Row("waterB",SettlementFacility.WaterStore,16,44,16,44,1,-3)});
            lanes.Add(new SettlementLane{name="弯折主街",width=2.2f,points=new[]{new Vector2(-3,-42),new Vector2(-1,-20),new Vector2(1,1),new Vector2(-2,23),new Vector2(0,43)}});
            lanes.Add(new SettlementLane{name="旧横街",width=1.6f,points=new[]{new Vector2(-43,0),new Vector2(-21,1),new Vector2(1,1),new Vector2(23,-1.5f),new Vector2(42,-2)}});
            lanes.Add(Lane("南生产街",-43,-40,39,-40,1.6f));
            lanes.Add(Lane("北供水街",-35,39,32,40,1.2f));
            l.rows=rows.ToArray();l.lanes=lanes.ToArray();
            l.openCourts=new Bounds[0];
            var request=New<SettlementGenerationRequest>("CityRequest");request.siteId=-1;request.seed=74111;request.definition=d;request.layout=l;request.art=art;
            foreach(var asset in new ScriptableObject[]{art,d,l,request})EditorUtility.SetDirty(asset);
            var composition=SettlementRecipeGenerator.Generate(request);AssetDatabase.CreateAsset(composition,Folder+"/CityComposition.asset");
            if(composition.modules.Length!=78)throw new Exception("城市外观模块数量不完整。");AssetDatabase.SaveAssets();
        }
        static SettlementArtModule Module(string id,SettlementFacility facility,GameObject prefab)=>new SettlementArtModule{id=id,facility=facility,prefab=prefab};
        static SettlementFacilityCount Count(SettlementFacility facility,int count)=>new SettlementFacilityCount{facility=facility,count=count};
        static SettlementPlotRow Row(string id,SettlementFacility facility,float x,float z,float endX,float endZ,int count,float yaw)=>new SettlementPlotRow{id=id,district=facility==SettlementFacility.Housing?"多层住区":"供热与生产外观",facility=facility,start=new Vector2(x,z),end=new Vector2(endX,endZ),capacity=count,facing=yaw};
        static SettlementLane Lane(string name,float x,float z,float endX,float endZ,float width)=>new SettlementLane{name=name,width=width,points=new[]{new Vector2(x,z),new Vector2(endX,endZ)}};
    }
}
