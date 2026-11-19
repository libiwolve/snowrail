using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class EastwardExpeditionStudy
    {
        const string Art=RegionAtlasScene.Art+"/WatershedStudy";
        const string Output="../../美术/地区远征-西起东终";
        static string baseline;
        public static void Build(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            baseline=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            string path=Art+"/EastwardRoutes.asset";
            var rules=AssetDatabase.LoadAssetAtPath<RegionRouteRules>(path);
            if(!rules){rules=Object.Instantiate(p.routeRules);rules.name="EastwardRoutes";AssetDatabase.CreateAsset(rules,path);}
            rules.westToEastExpedition=true;p.routeRules=rules;EditorUtility.SetDirty(rules);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            string trial=WatershedBaseline.Local+"/EastwardStudy";
            using(var lease=new PcgGenerationAssetLease(p))RegionAtlasScene.BuildRetained(p,trial,Output,()=>{
                var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
                Check(world);AtlasOverviewCapture.Capture(world,world.Plan,Camera.main);
                File.WriteAllText(trial+"/previous-daily.txt",baseline);
                // Promote only after the left/right endpoints and saved rail graph are verified.
                File.WriteAllText(WatershedBaseline.Local+"/latest.txt",UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path);
            });
        }
        static void Check(RegionAtlasWorld world){
            var p=world.Plan;var old=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(baseline)+"/Atlas.json"));
            if(JsonUtility.ToJson(p.nature)!=JsonUtility.ToJson(old.nature))throw new InvalidDataException("改远征方向不得重写自然框架。");
            var primary=p.sites.Where(s=>!s.supplemental).OrderBy(s=>s.id).ToArray();
            var previous=old.sites.Where(s=>!s.supplemental).OrderBy(s=>s.id).ToArray();
            if(primary.Length!=previous.Length)throw new InvalidDataException("改远征方向改变原生聚落数量。");
            for(int i=0;i<primary.Length;i++)if(primary[i].id!=previous[i].id||primary[i].position!=previous[i].position||primary[i].scale!=previous[i].scale)
                throw new InvalidDataException("远征方向移动了原生聚落。");
            var start=p.sites.Single(s=>s.id==p.legs[0].startSiteId);var end=p.sites.Single(s=>s.id==p.legs.Last().endSiteId);
            float width=p.regionColumns*p.Width;
            if(start.id!=old.legs[0].startSiteId||start.position.x>width*.2f||end.position.x<width*.8f)
                throw new InvalidDataException("未保留西侧出发和东侧终点。");
            if(p.springs.Length==0||p.sanctuaries.Length==0||p.impacts.Length==0||p.mineSidings.Length==0)
                throw new InvalidDataException("新路线缺少已有主要地标，暂不替换日常入口。");
            var choices=p.legs.Select(l=>l.End(0)==AtlasRouteEnd.Through?0:l.End(1)==AtlasRouteEnd.Through?1:-1).ToArray();
            if(choices.Any(c=>c<0))throw new InvalidDataException("某段没有远征通路。");
            void Touch(Vector3 a,Vector3 b){if(Vector3.Distance(a,b)>.01f)throw new InvalidDataException("地区路线接头不连通。");}
            foreach(var l in p.legs){Touch(l.approach.Last(),l.north[0]);Touch(l.approach.Last(),l.south[0]);
                Touch(l.north.Last(),l.departure[0]);Touch(l.south.Last(),l.departure[0]);}
            for(int i=0;i<p.legs.Length-1;i++){Touch(p.legs[i].departure.Last(),p.legs[i].connector[0]);Touch(p.legs[i].connector.Last(),p.legs[i+1].approach[0]);}
            var route=p.Route(choices);Touch(route.Last(),p.legs.Last().exit);
            if(p.routeDamage.Length<2)throw new InvalidDataException("新路网丢失关键断路代价。");
            string folder=Output+"/"+p.worldId;Directory.CreateDirectory(folder);
            var summary=$"{p.worldId}\nbaseline={old.worldId}\nstart={start.id} x={start.position.x:F2} ({start.position.x/width:P1}); end={end.id} x={end.position.x:F2} ({end.position.x/width:P1})\n"+
                $"sites={p.sites.Length}; traces={p.traces.Length}; damage={p.routeDamage.Length}; throughChoices={string.Join(",",choices)}; throughDistance={RegionAtlasPlan.Length(route):F1}\n"+
                "Natural frame and primary settlement identities/positions/scales unchanged. Branch-connected landmarks and supplemental sites may relocate. Static rail graph passed; no full-trip ride or performance test.";
            File.WriteAllText(folder+"/result.txt",summary);Debug.Log("EASTWARD_EXPEDITION_PASS "+summary);
        }
    }
}
