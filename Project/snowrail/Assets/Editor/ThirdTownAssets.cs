using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class ThirdTownAssets
    {
        [MenuItem("Snowrail/聚落/生成并更新岔口补给镇")]
        public static void BuildAndIntegrate()
        {
            Selection.activeObject=Install();SettlementMapBaker.BakeSelected();ThirdTownSceneIntegration.Apply();
        }
        public static SettlementGenerationRequest Install()
        {
            var definition=SettlementGenerationAssets.Asset<SettlementDefinition>("Town_RailSupply",d=>
            {
                EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<SettlementDefinition>(SettlementGenerationAssets.Root+"/Town_ForestSupply.asset"),d);
                d.livelihood=SettlementLivelihood.Transport;
                d.facilities.Single(f=>f.facility==SettlementFacility.Warehouse).count=2;
                d.notes="铁路岔口补给城镇设计提案：两处仓储与装卸作业区，维修、转运为生；公共锅炉、小型发电机，主粮与水由铁路输入，狩猎补充。不设置码头。设施数量仅为沙盘表达。";
            });
            var layout=SettlementGenerationAssets.Asset<SettlementLayoutPattern>("Layout_RailSupply",p=>
            {
                EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<SettlementLayoutPattern>(SettlementGenerationAssets.Root+"/Layout_Street.asset"),p);
                p.displayName="岔口补给镇";p.notes="站台沿铁路展开，两座仓库围合装卸空地；住宅长街向铁路外侧延伸。";
                foreach(var row in p.rows)
                {
                    if(row.id=="depot"){row.end=new Vector2(-6.5f,-2);row.capacity=2;row.district="Freight warehouses";}
                    if(row.id=="heat")row.start=row.end=new Vector2(3.8f,-2);
                    if(row.id=="power")row.start=row.end=new Vector2(6.2f,-9);
                    if(row.id=="workshop")row.start=row.end=new Vector2(5,-6);
                }
                p.lanes=new[]{Lane("Station forecourt",-6.5f,0,1.5f,0),Lane("Main street",0,0,0,-12.5f),Lane("Workshop approach",0,-4.6f,3.6f,-4.6f,3.6f,-6)};
                p.openCourts=new[]{new Bounds(new Vector3(-5,0,-4.3f),new Vector3(3,1,2)),new Bounds(new Vector3(0,0,0),new Vector3(2.8f,1,1.5f))};
            });
            var request=SettlementGenerationAssets.Asset<SettlementGenerationRequest>("Generate_RailSupply18974",r=>
            {
                r.siteId=18974;r.seed=105;r.offset=new Vector2(5,0);r.orientation=-60;
                r.definition=definition;r.layout=layout;r.art=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(SettlementGenerationAssets.Root+"/Town_ArtKit.asset");
            });
            var dressing=SettlementGenerationAssets.Asset<SettlementDressing>("Dressing_RailSupply",d=>
            {
                d.modules=new[]{Prop("Loading shelter","LoadingShelter",-6.5f,-5.3f),Prop("Timber reserve","TimberStack",-4.5f,-5.4f),
                    Prop("Supply crate A","CargoCrate",-5.2f,-4.1f),Prop("Supply crate B","CargoCrate",-4.5f,-4.1f),
                    Prop("Workshop parts","CargoCrate",6.3f,-6.7f)};
                d.lanes=new[]{Lane("Loading yard access",-6.5f,-3.1f,-3.6f,-3.1f,-3.6f,-4.6f,0,-4.6f),Lane("Station entrance",-3,0,-3,.8f)};
                d.openSpaces=new[]{new Bounds(new Vector3(-5.5f,0,-4.8f),new Vector3(4,1,3.6f)),new Bounds(new Vector3(5.5f,0,-6.7f),new Vector3(3.4f,1,3.8f))};
                d.treeTransitionWidth=4.5f;d.treeEdgeDensity=.12f;
            });
            if(!request.dressing){request.dressing=dressing;EditorUtility.SetDirty(request);}
            AssetDatabase.SaveAssets();return request;
        }
        static SettlementModulePlacement Prop(string name,string asset,float x,float z)=>new SettlementModulePlacement
        {name=name,group="Freight and repair yards",prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/MapPhaseOne/"+asset+".prefab"),offset=new Vector3(x,0,z),foundation=false};
        static SettlementLane Lane(string name,params float[] p)=>new SettlementLane{name=name,width=.65f,
            points=Enumerable.Range(0,p.Length/2).Select(i=>new Vector2(p[2*i],p[2*i+1])).ToArray()};
    }
}
