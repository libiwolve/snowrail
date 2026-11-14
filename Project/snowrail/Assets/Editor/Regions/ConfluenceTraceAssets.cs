using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class ConfluenceTraceAssets
    {
        const string Folder=RegionAtlasScene.Art+"/HumanTraces";
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            string path=Folder+"/confluence-gauge.asset";var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(path);
            if(!rule){
                rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id="confluence-gauge";rule.displayName="停摆的河流量水站";
                rule.condition=AtlasTraceCondition.RiverConfluence;rule.radius=2.7f;rule.priority=-1;rule.probability=.8f;
                rule.railDistance=new Vector2(8,150);rule.settlementDistance=new Vector2(28,220);rule.maximumSlope=.5f;rule.maximumFootprintRelief=1.4f;
                rule.scenario="两条支流汇入同一河段，岸上留下量水刻度、破损检修架和记录箱；水面已冻结，旧记录可能记着战前汛期与最后一次巡测。";
                rule.explorationHooks=new[]{"flood-level-ledger","last-river-survey","old-maintenance-route"};
                rule.variants=new[]{Build(p,0),Build(p,1)};AssetDatabase.CreateAsset(rule,path);
            }
            if(!p.traces.rules.Any(r=>r.id==rule.id)){p.traces.rules=p.traces.rules.Concat(new[]{rule}).ToArray();EditorUtility.SetDirty(p.traces);}
            AssetDatabase.SaveAssets();ConfluenceTraceCapture.Build();
        }
        static GameObject Build(RegionAtlasProfile p,int variant){
            string path=Folder+"/ConfluenceGauge-"+variant+".prefab";var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject("废弃量水站 "+variant);
            try{
                var wood=p.landscape.timber;var metal=p.impact.rust;var paper=AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/RouteReports/OldPaper.mat");
                // Front faces the recorded confluence. Everything stays on the dry bank, not a fictional bridge.
                foreach(float x in new[]{-1.1f,.8f})Box("岸上检修架",x,.85f,.4f,.14f,1.7f,.16f,wood,variant==1?5:0);
                Box("检修横梁",-.15f,1.66f,.4f,2.15f,.16f,.2f,wood,variant*7);
                Box("量水标尺",-1.1f,.85f,.51f,.25f,1.55f,.045f,paper);
                for(int i=0;i<9;i++)Box("褪色刻度",-1.12f,.22f+i*.15f,.54f,i%3==0?.23f:.12f,.026f,.018f,metal);
                Box("手摇卷筒",.7f,.9f,.6f,.38f,.4f,.35f,metal);
                Box("断缆",.7f,.50f,.65f,.025f,.55f,.025f,metal,9);
                for(int i=0;i<4;i++)Box("残留踏板",-.2f,.12f,-.2f-i*.28f,1.4f,.13f,.2f,wood,i==2?variant*14:0);
                Box("积雪",-.35f,.205f,-.65f,.9f,.045f,.55f,p.landscape.snow);
                Box("记录柜",1.4f,.52f,-.7f,.7f,1.04f,.57f,metal);
                Box("敞开柜门",1.83f,.53f,-.38f,.55f,.91f,.04f,metal,0,60);
                Box("遗留记录簿",1.4f,.4f,-.38f,.37f,.08f,.28f,paper);
                Box("柜顶残雪",1.35f,1.06f,-.75f,.65f,.07f,.47f,p.landscape.snow);
                if(variant==1)Box("断木",-1.5f,.09f,-.85f,.13f,.18f,1.2f,wood,0,-30);
                var renderers=root.GetComponentsInChildren<Renderer>();
                foreach(var renderer in renderers){var b=renderer.bounds;float maxX=Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),maxZ=Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z));
                    if(new Vector2(maxX,maxZ).magnitude>2.7f)throw new InvalidDataException("量水站超出干地占地。");}
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Box(string n,float x,float y,float z,float w,float h,float d,Material mat,float roll=0,float yaw=0){
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());
                    go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(x,y,z);go.transform.localScale=new Vector3(w,h,d);
                    go.transform.localRotation=Quaternion.Euler(0,yaw,roll);go.GetComponent<MeshRenderer>().sharedMaterial=mat;
                }
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
