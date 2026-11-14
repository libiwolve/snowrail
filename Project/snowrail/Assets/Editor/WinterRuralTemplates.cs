using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Unplaced rural templates using existing editable art and the common settlement schema.</summary>
    public static class WinterRuralTemplates
    {
        public const string Folder="Assets/Art/WinterRuralTemplates";
        const string Small="Assets/Art/WinterSmallSettlements/Modules/";
        public static readonly string[] Keys={"ForestryVillage","RiverValleyVillage","CoalWorkersVillage","ForestDwelling","ShoreDwelling","WindDwelling",
            "HuntingVillage","LakeVillage","RidgeDwelling","TrapperDwelling"};

        [MenuItem("Snowrail/聚落/建立村庄与散居数量模板")]
        public static void Ensure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态建立聚落模板。");
            foreach(string key in Keys)EnsureOne(key);
        }
        public static void Apply()=>Ensure();
        static void EnsureOne(string key)
        {
            string dir=Folder+"/"+key,cp=dir+"/Composition.asset",dp=dir+"/Definition.asset";
            var saved=AssetDatabase.LoadAssetAtPath<SettlementComposition>(cp);
            var definition=AssetDatabase.LoadAssetAtPath<SettlementDefinition>(dp);
            if(saved&&definition){definition.Validate();if(saved.centerCell!=-1||saved.modules==null||saved.modules.Length==0||saved.modules.Any(m=>!m.prefab))throw new InvalidDataException("已有模板不完整或被直接选址，请另存地点配方："+key);return;}
            if(saved||definition||File.Exists(cp)||File.Exists(dp))throw new InvalidDataException("保留未完成的独立模板，请检查："+dir);
            bool village=key.EndsWith("Village",StringComparison.Ordinal),forestry=key=="ForestryVillage",river=key=="RiverValleyVillage",coal=key=="CoalWorkersVillage";
            bool hunting=key=="HuntingVillage"||key=="TrapperDwelling",lake=key=="LakeVillage",ridge=key=="RidgeDwelling";
            int homes=key=="HuntingVillage"?5:lake?7:ridge?2:key=="TrapperDwelling"?1:
                village?(forestry?8:river?6:10):(key=="ForestDwelling"?1:key=="ShoreDwelling"?2:3);
            var c=ScriptableObject.CreateInstance<SettlementComposition>();var d=ScriptableObject.CreateInstance<SettlementDefinition>();
            try
            {
                var names=new Dictionary<string,string>{{"ForestryVillage","林业小村"},{"RiverValleyVillage","河谷储粮渔村"},{"CoalWorkersVillage","煤场工人村"},{"ForestDwelling","林边独居"},{"ShoreDwelling","岸边两户"},{"WindDwelling","风口三户"},
                    {"HuntingVillage","林地猎居小村"},{"LakeVillage","湖岸渔村"},{"RidgeDwelling","坡脊错院两户"},{"TrapperDwelling","林缘猎屋"}};
                c.name="Composition";c.displayName=names[key];c.centerCell=-1;c.edgeClearance=.35f;
                c.foundationMaterial=Required<Material>(Small+"炉铁.mat");c.pathMaterial=WinterRuralSnowPaths.Material();
                c.designNotes="未选址模板；centerCell=-1。复制到新地点后按共同地表逐幢贴地，以实际烘焙 footprint 登记统一占地。住宅数不等于人口。不新增车站、线路、码头、矿洞或地热。";
                var modules=new List<SettlementModulePlacement>();var lanes=new List<SettlementLane>();var doors=new List<SettlementEntrance>();var facilities=new Dictionary<SettlementFacility,int>();
                void Add(string id,string group,SettlementFacility facility,string prefab,float x,float z,float yaw=0,float scale=1,bool foundation=true)
                {
                    modules.Add(new SettlementModulePlacement{name=id,group=group,prefab=Required<GameObject>(prefab),offset=new Vector3(x,0,z),yaw=yaw,scale=Vector3.one*scale,foundation=foundation,reserve=true});
                    facilities.TryGetValue(facility,out int count);facilities[facility]=count+1;
                }
                void Lane(string name,Vector2 a,Vector2 b,float width=.7f)=>lanes.Add(new SettlementLane{name=name,width=width,points=new[]{a,b}});
                void House(int i,float x,float z,float yaw,Vector2 join,bool insulated)
                {
                    string id="home/"+i;
                    Add(id,"住居",SettlementFacility.Housing,Small+(insulated?"保温矮屋":"林屋")+".prefab",x,z,yaw);
                    doors.Add(new SettlementEntrance{moduleName=id,threshold=new Vector3(.35f,.20f,insulated?-3.10f:-2.90f),outward=Vector2.down,laneJoin=join,width=.55f,landingDepth=.36f});
                }
                Vector2 DoorJoin(float x,float z,float yaw)
                {
                    var local=Quaternion.Euler(0,yaw,0)*new Vector3(.35f,0,-4.8f);
                    return new Vector2(x+local.x,z+local.z);
                }
                if(key=="HuntingVillage"||lake)
                {
                    // Open courts follow six-direction bends or a shore-facing arc, with every door joining that same path.
                    float radius=lake?20:12;
                    float[] angles=lake?new[]{-90f,-60f,-30f,0f,30f,60f,90f}:new[]{-120f,-60f,0f,60f,120f};
                    var joins=new List<Vector2>();
                    for(int i=0;i<angles.Length;i++)
                    {
                        float yaw=angles[i],radians=yaw*Mathf.Deg2Rad;
                        float x=Mathf.Sin(radians)*radius,z=Mathf.Cos(radians)*radius;
                        var join=DoorJoin(x,z,yaw);joins.Add(join);
                        House(i,x,z,yaw,join,i%3==1);
                        if(i>0)Lane(lake?"湖岸折弧雪路 "+i:"六向猎居院径 "+i,joins[i-1],join);
                    }
                    if(lake)
                    {
                        Lane("湖岸内院横径",joins[0],joins[joins.Count-1]);
                        Lane("临水方向出村雪径",Vector2.zero,new Vector2(0,-7));
                        Add("work/0","渔获储物",SettlementFacility.Warehouse,Small+"储粮仓.prefab",-7,6,0,.8f);
                        Add("heat/0","公共取暖",SettlementFacility.Heating,Small+"公共炉房.prefab",0,7);
                        Add("water/0","公共储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",7,6);
                        c.designNotes+=" 七屋沿折弧面向内院及模板南侧水岸；实际选址须确认湖岸与现存鱼资源，并使临水方向匹配真实水岸。储物屋不新增鱼资源或码头。";
                    }
                    else
                    {
                        Lane("猎居开口横径",joins[0],joins[joins.Count-1]);
                        Lane("林地入口雪径",new Vector2(0,-3.6f),new Vector2(0,-12));
                        Add("work/0","猎具与晾皮",SettlementFacility.Workshop,"Assets/Art/WinterSmallSettlementIdentity/猎人生活棚.prefab",3,-9);
                        Add("heat/0","公共取暖",SettlementFacility.Heating,Small+"公共炉房.prefab",0,1);
                        Add("water/0","公共储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",-3,-9);
                        c.designNotes+=" 五屋按六边方向围合开口小院，南侧通向林地。狩猎是生计意向，使用Mixed与Hunting表达，不新增动物、资源或NPC；须选现存林地边缘。";
                    }
                }
                else if(ridge)
                {
                    var lower=DoorJoin(-6,0,0);var upper=DoorJoin(6,7,0);
                    House(0,-6,0,0,lower,true);House(1,6,7,0,upper,true);
                    Lane("下院雪径",lower,new Vector2(1,lower.y),.6f);
                    Lane("错位院间折径",new Vector2(1,lower.y),new Vector2(1,upper.y),.6f);
                    Lane("上院雪径",new Vector2(1,upper.y),upper,.6f);
                    Lane("坡脊入口雪径",new Vector2(1,lower.y),new Vector2(1,-8),.55f);
                    Add("water/0","家用储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",-1,6);
                    c.designNotes+=" 两间保温屋沿缓坡前后错位；各屋高度由共同地表烘焙，不写死台地或抬改地形。选址须保留可步行缓坡，不以陡脊冒充层次。";
                }
                else if(key=="TrapperDwelling")
                {
                    var join=DoorJoin(0,0,-60);House(0,0,0,-60,join,false);
                    Lane("猎屋入口雪径",join,new Vector2(7,-5),.55f);
                    Add("work/0","猎具与晾皮",SettlementFacility.Workshop,"Assets/Art/WinterSmallSettlementIdentity/猎人生活棚.prefab",-4,-4);
                    Add("water/0","家用储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",5,3);
                    c.designNotes+=" 单户猎屋与现有猎具棚，选择现存林缘。狩猎意向由Mixed与Hunting表达，不新增动物、资源或NPC。";
                }
                else if(village)
                {
                    int rows=homes/2;float start=-(rows-1)*3.7f;
                    for(int row=0;row<rows;row++)
                    {
                        float z=start+row*7.4f;
                        // The small lateral shift gives court-like pairs without increasing the number of buildings.
                        float left=-6.0f-(forestry&&row%2==1?.7f:0),right=6.0f+(river&&row==1?.7f:0);
                        House(row*2,left,z,-90,new Vector2(0,z),coal||row%3==1);
                        House(row*2+1,right,z,90,new Vector2(0,z),coal||row%3==2);
                    }
                    float back=start+(rows-1)*7.4f+8.2f,cross=back-3.8f;
                    Lane("村中雪路",new Vector2(0,start-4),new Vector2(0,cross));
                    Lane("生计与取暖共用雪路",new Vector2(-7,cross),new Vector2(7,cross));
                    if(forestry)
                    {
                        Add("work/0","木材作业",SettlementFacility.Warehouse,"Assets/Art/WinterSmallSettlementIdentity/林村开敞木料仓.prefab",-7,back);
                        Add("work/1","木材作业",SettlementFacility.Workshop,"Assets/Art/WinterSmallSettlementIdentity/林村锯木台.prefab",0,back);
                    }
                    else if(river)
                    {
                        Add("work/0","储粮与渔获储物",SettlementFacility.Warehouse,Small+"储粮仓.prefab",-7,back);
                        Add("work/1","储粮与渔获储物",SettlementFacility.Warehouse,Small+"储粮仓.prefab",0,back,0,.80f);
                        c.designNotes+=" 河谷/捕鱼是选址与生计意向，水源和捕鱼可用性须由实际选址确认；仓房不表示新农业产能或码头。";
                    }
                    else
                    {
                        var mine=WinterCoalMineModels.Ensure();
                        Add("work/0","煤井与提升工区",SettlementFacility.Workshop,AssetDatabase.GetAssetPath(mine[0]),-7,back);
                        Add("work/1","煤井与提升工区",SettlementFacility.Warehouse,AssetDatabase.GetAssetPath(mine[1]),0,back);
                        c.designNotes+=" 地表竖井提升架与煤棚；须在既有煤资源条件附近选址，不生成地下内部或新增煤资源。";
                    }
                    Add("heat/0","公共取暖",SettlementFacility.Heating,Small+"公共炉房.prefab",7,back);
                    Add("water/0","公共储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",-1.75f,cross-2.2f);
                }
                else
                {
                    bool wind=key=="WindDwelling";
                    if(homes==1){House(0,0,0,0,new Vector2(.35f,-4.2f),false);Lane("住所雪径",new Vector2(.35f,-4.2f),new Vector2(.35f,-6.0f),.55f);}
                    else
                    {
                        House(0,-5,0,0,new Vector2(-4.65f,-4.5f),wind);
                        House(1,5,0,0,new Vector2(5.35f,-4.5f),true);
                        Lane("共用短雪径",new Vector2(-4.65f,-4.5f),new Vector2(5.35f,-4.5f),.6f);
                        if(homes==3){House(2,0,8,0,new Vector2(.35f,4.5f),true);Lane("风口后屋短径",new Vector2(.35f,-4.5f),new Vector2(.35f,4.5f),.55f);}
                    }
                    Add("water/0","家用储水",SettlementFacility.WaterStore,Small+"储水柜.prefab",homes==1?-3.8f:homes==3?-3.5f:0,homes==3?5.0f:0);
                    c.designNotes+=" 林边/岸边/风口仅为选址意向，不预设真实水岸、风或资源结论。";
                }
                c.modules=modules.ToArray();c.lanes=lanes.ToArray();c.entrances=doors.ToArray();c.openCourts=Array.Empty<Bounds>();
                d.name="Definition";d.scale=village?SettlementScale.Village:SettlementScale.Dwelling;
                d.livelihood=coal?SettlementLivelihood.Mining:river||lake||key=="ShoreDwelling"?SettlementLivelihood.Fishing:forestry||key=="ForestDwelling"?SettlementLivelihood.Forestry:SettlementLivelihood.Mixed;
                d.heating=village?SettlementHeat.SharedBoiler:SettlementHeat.HouseholdStoves;d.power=SettlementPower.None;
                d.water=SettlementWater.MeltedSnow;d.food=SettlementFood.Imported|(river||lake||key=="ShoreDwelling"?SettlementFood.Fishing:forestry||hunting||key=="ForestDwelling"?SettlementFood.Hunting:SettlementFood.Unknown);
                d.status=SettlementDesignStatus.Proposed;d.facilities=facilities.Select(pair=>new SettlementFacilityCount{facility=pair.Key,count=pair.Value}).ToArray();d.notes=c.designNotes;d.Validate();
                if(d.Count(SettlementFacility.Housing)!=homes)throw new InvalidDataException("模板住宅数量不符。");
                Directory.CreateDirectory(dir);AssetDatabase.Refresh();AssetDatabase.CreateAsset(d,dp);AssetDatabase.CreateAsset(c,cp);AssetDatabase.SaveAssets();
                Debug.Log(c.displayName+"未选址模板已保存："+homes+"住居，"+modules.Count+"总模块；"+cp);
            }
            finally{if(c&&!AssetDatabase.Contains(c))Object.DestroyImmediate(c);if(d&&!AssetDatabase.Contains(d))Object.DestroyImmediate(d);}
        }
        static float Fit(string path,float width,float depth)
        {
            var prefab=Required<GameObject>(path);bool any=false;var b=new Bounds();
            foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r=mf.GetComponent<Renderer>();if(!mf.sharedMesh||!r||!r.enabled)continue;
                foreach(var v in mf.sharedMesh.vertices){var p=prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(v));if(any)b.Encapsulate(p);else{b=new Bounds(p,Vector3.zero);any=true;}}
            }
            if(!any||b.size.x<=0||b.size.z<=0)throw new InvalidDataException("工房没有可用包围："+path);
            return Mathf.Min(1,width/b.size.x,depth/b.size.z);
        }
        static T Required<T>(string path)where T:Object{var a=AssetDatabase.LoadAssetAtPath<T>(path);if(!a)throw new FileNotFoundException("农村模板缺少现存资产："+path);return a;}
    }
}
