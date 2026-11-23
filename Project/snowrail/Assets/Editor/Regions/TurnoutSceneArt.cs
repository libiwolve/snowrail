using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class TurnoutSceneArt
    {
        public static bool OnlyTurnouts{get;private set;}
        public static void CaptureCurrent(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            Capture(world,plan,Camera.main);
            world.persist=false;world.Initialize();
            foreach(var record in plan.turnouts){
                if(!plan.Coordinates(record.position,out int ri,out int c,out int r))throw new InvalidDataException("扳道器不在地图范围");
                var cell=world.Field.Sample(ri,c,r);
                if(cell.water||cell.tree||Mathf.Abs(cell.height-record.position.y)>.001f)throw new InvalidDataException("扳道器失去干地支撑");
            }
            var t=plan.turnouts.First();if(!RegionAtlasExploration.TryCapture(world,t.position,3,Vector2.zero,Vector2.up,1,"switch-art",0,out var area,out var error))
                throw new InvalidDataException(error);
            area.Validate();
            if(!area.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+t.id))throw new InvalidDataException("探险快照缺少扳道器");
            File.WriteAllText("../../美术/地区远征-扳道器/"+plan.worldId+"/area.json",area.ToJson(true));
        }
        public static void InstallAndBuild(){
            string dir=RegionAtlasScene.Art+"/Turnouts";Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasTurnoutProfile>(dir+"/Settings.asset");
            if(!cfg){
                var ochre=new Material(Shader.Find("Universal Render Pipeline/Lit"));ochre.SetColor("_BaseColor",new Color(.57f,.34f,.11f));
                AssetDatabase.CreateAsset(ochre,dir+"/WornOchre.mat");
                cfg=ScriptableObject.CreateInstance<AtlasTurnoutProfile>();
                cfg.stand=MakeStand(dir,p,ochre);AssetDatabase.CreateAsset(cfg,dir+"/Settings.asset");
            }
            p.turnouts=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyTurnouts=true;try{RegionAtlasScene.Build();}finally{OnlyTurnouts=false;}
        }
        static GameObject MakeStand(string dir,RegionAtlasProfile p,Material paint){
            var root=new GameObject("手动扳道器");var steel=p.bridges.steel;var wood=p.landscape.sleepers;var white=p.landscape.snow;
            try{
                void Part(string name,Vector3 pos,Vector3 size,Material mat,float lean=0){
                    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root.transform,false);
                    g.transform.localPosition=pos;g.transform.localRotation=Quaternion.Euler(0,0,lean);g.transform.localScale=size;
                    Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<MeshRenderer>().sharedMaterial=mat;
                }
                foreach(float z in new[]{-.24f,.24f})Part("旧枕木底座",new Vector3(0,.085f,z),new Vector3(1.04f,.17f,.19f),wood);
                Part("铸铁枢座",new Vector3(0,.26f,0),new Vector3(.58f,.24f,.62f),steel);
                Part("枢轴",new Vector3(-.08f,.41f,0),new Vector3(.19f,.2f,.48f),steel);
                Part("斜柄",new Vector3(-.23f,.70f,-.17f),new Vector3(.08f,.78f,.09f),steel,25);
                Part("手柄握把",new Vector3(-.39f,1.03f,-.17f),new Vector3(.18f,.28f,.16f),wood,25);
                Part("偏心配重",new Vector3(.23f,.39f,-.17f),new Vector3(.31f,.27f,.25f),paint,-12);
                Part("标靶立柱",new Vector3(.12f,.84f,.14f),new Vector3(.105f,1.30f,.105f),steel);
                Part("褪色方靶",new Vector3(.12f,1.46f,.14f),new Vector3(.42f,.42f,.10f),paint,45);
                Part("靶面旧白条",new Vector3(.12f,1.46f,.14f),new Vector3(.42f,.065f,.115f),white);
                Part("枕端积雪",new Vector3(-.32f,.18f,.24f),new Vector3(.31f,.04f,.18f),white);
                return PrefabUtility.SaveAsPrefabAsset(root,dir+"/ManualSwitchStand.prefab");
            }finally{Object.DestroyImmediate(root);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string dir="../../美术/地区远征-扳道器/"+plan.worldId;Directory.CreateDirectory(dir);
            var records=plan.turnouts.Where(t=>world.initialRegions.Any(r=>r.index==t.regionIndex)).OrderBy(t=>t.legIndex).ThenBy(t=>t.sharedApproach).ToArray();
            int n=0;
            foreach(var t in records.Take(2)){
                var region=world.initialRegions.First(r=>r.index==t.regionIndex);
                if(!region.visual.transform.Find("旧扳道器 ["+t.id+"]"))throw new InvalidDataException("地点与场景扳道器不一致："+t.id);
                var look=(t.split-t.position);look.y=0;look.Normalize();
                var focus=t.position+Vector3.up*.65f;
                camera.aspect=16f/9;camera.orthographic=true;camera.orthographicSize=3.8f;
                camera.transform.position=focus-look*6+Vector3.up*8+Vector3.Cross(Vector3.up,look)*3;camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,Path.Combine(dir,(++n)+"-轨旁扳道器.png"));
                if(n==1){RegionSceneCapture.Frame(camera,t.split,13);RegionSceneCapture.Capture(camera,Path.Combine(dir,"主岔口.png"));}
            }
            File.WriteAllText(Path.Combine(dir,"result.txt"),plan.worldId+"\n"+string.Join("\n",plan.turnouts.Select(t=>
                $"{t.id} region={t.regionIndex} sharedApproach={t.sharedApproach:F2} split={t.split} stand={t.position} cell={t.centerCell}")));
        }
    }
}
