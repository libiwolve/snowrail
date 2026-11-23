using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Snowrail.Map.Regions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Two household-only stacks: short split billets under a loose board, separate from industrial logs.
    public static class HouseholdCordwoodArt
    {
        const string Folder=SettlementArtAssets.Folder+"/HouseholdCordwood",Out="../../美术/地区远征-薪柴户与林缘旧迹";
        static GameObject Make(RegionAtlasProfile p,GameObject old,int variant){
            var root=new GameObject("院边劈柴垛-"+variant);
            try{
                var wood=new AtlasMesh();var ends=new AtlasMesh();var snow=new AtlasMesh();
                // Two skids lift the fuel off the snow. Alternating, split faces read as short household fuel.
                foreach(float z in new[]{-.48f,.48f})wood.Box(new Vector3(0,.10f,z),new Vector3(2.9f,.20f,.17f),Quaternion.identity);
                for(int row=0;row<4;row++)for(int col=0;col<6-(row==3?2:0);col++){
                    float x=-1.12f+col*.43f+((row&1)==0?0:.12f)+(row==3?.28f:0);
                    float y=.20f+row*.26f,z=-.66f+.07f*Mathf.Sin(row*5+col*3+variant);
                    var shape=new[]{new Vector2(-.20f,.02f),new Vector2(-.16f,.17f),new Vector2(.03f,.26f),new Vector2(.20f,.14f),new Vector2(.19f,.015f)};
                    Vector3 Point(int k,bool back){var a=shape[k];return new Vector3(x+(row%2==0?a.x:-a.x),y+a.y,z+(back?1.22f:0));}
                    for(int k=0;k<5;k++){var n=(k+1)%5;if(row%2==0)wood.Quad(Point(k,false),Point(k,true),Point(n,true),Point(n,false));else wood.Quad(Point(n,false),Point(n,true),Point(k,true),Point(k,false));}
                    // Exposed cut ends on both sides.
                    for(int k=1;k<4;k++){if(row%2==0){ends.Triangle(Point(0,false),Point(k,false),Point(k+1,false));ends.Triangle(Point(0,true),Point(k+1,true),Point(k,true));}
                        else{ends.Triangle(Point(0,false),Point(k+1,false),Point(k,false));ends.Triangle(Point(0,true),Point(k,true),Point(k+1,true));}}
                }
                foreach(float x in new[]{-1.39f,1.39f})foreach(float z in new[]{-.45f,.46f})wood.Box(new Vector3(x,.68f,z),new Vector3(.11f,1.36f,.13f),Quaternion.identity);
                var tilt=Quaternion.Euler(-7,0,0);for(int i=0;i<3;i++){
                    var ctr=new Vector3(-.06f,1.42f,-.49f+i*.46f)+Vector3.up*(i-1)*.055f;
                    wood.Box(ctr,new Vector3(2.99f,.095f,.45f),tilt);
                    if(i!=0){float sign=variant==0?1:-1; snow.Box(ctr+new Vector3(.21f*sign,.068f,0),new Vector3(i==1?2.10f:2.51f,.04f,.40f),tilt);}
                }
                Add(wood,"木皮与压顶旧板",p.landscape.timber);Add(ends,"劈柴切面",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/RoadsideWork/CutWood.mat"));Add(snow,"板上残雪",p.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(old);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=filter.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z))).ToArray();
                    mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Folder+"/stack-"+variant+"-"+filter.name+".asset");
                    var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                var b=SettlementArtAssets.Bounds(root);if(Vector3.Distance(b.min,to.min)>.001f||Vector3.Distance(b.max,to.max)>.001f)throw new InvalidDataException("柴垛范围或接地改变。");
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Cordwood-"+variant+".prefab");
                void Add(AtlasMesh mesh,string name,Material mat){if(!mat)throw new InvalidDataException("缺少劈柴材质："+name);mesh.Build(name,root.transform,mat);}
            }finally{Object.DestroyImmediate(root);}
        }
        public static void Install(){
            if(!Application.isBatchMode||!File.Exists(Out+"/scene-before.unity")||Directory.Exists(Folder))throw new InvalidOperationException("需要当前备份，且源资产不能重复覆盖。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="Dwelling"&&r.livelihood=="forestry");
            var homes=plan.sites.Where(s=>s.scale=="Dwelling"&&s.livelihood=="forestry").ToArray();var anchors=homes.ToDictionary(s=>s.id,s=>AtlasHouseholdLayout.Anchor(plan,p,s));
            var town=p.settlementArt.rules.Single(r=>r.scale=="Town"&&r.livelihood=="forestry");
            var old=rule.variants;var prepared=new CompactSiteProfile[old.Length];
            if(old.Length!=2||homes.Length!=2||homes.Any(s=>!s.inhabitedHousehold)||old.Any(c=>c.modules.Length!=2))throw new InvalidDataException("不是已核对的林业住户组合。");
            if(old.Any(c=>p.supplyArt.replacements.Any(e=>e.operating==c.modules[1].prefab)))throw new InvalidDataException("需要保留现有停供模型映射。");
            var original=homes.ToDictionary(s=>s.id,s=>p.Template(s).modules[1].prefab);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            for(int i=0;i<old.Length;i++){var combo=Object.Instantiate(old[i]);combo.name="Dwelling-cordwood-"+i;
                var module=combo.modules[1];module.prefab=Make(p,module.prefab,i);
                AssetDatabase.CreateAsset(combo,Folder+"/"+combo.name+".asset");prepared[i]=combo;}
            rule.variants=prepared;p.Validate();
            foreach(var home in homes)if(Vector3.Distance(anchors[home.id],AtlasHouseholdLayout.Anchor(plan,p,home))>.001f)throw new InvalidDataException("晾架锚点移动。");
            int changed=0;foreach(var entry in world.initialRegions)foreach(var home in homes.Where(s=>s.regionIndex==entry.index)){
                var holder=entry.visual.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");var mod=p.Template(home).modules[1];
                var before=holder.GetChild(1);if(!before.name.StartsWith(original[home.id].name)||Vector3.Distance(before.localPosition,mod.offset)>.001f)throw new InvalidDataException("保存实例已经修改。");
                var go=(GameObject)PrefabUtility.InstantiatePrefab(mod.prefab,holder);go.transform.localPosition=before.localPosition;go.transform.localRotation=before.localRotation;go.transform.localScale=before.localScale;
                Object.DestroyImmediate(before.gameObject);go.transform.SetSiblingIndex(1);changed++;
            }
            if(changed!=1||town.variants.Any(c=>c.modules.Any(m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(Folder))))throw new InvalidDataException("保存或城镇接入范围不符。");
            EditorUtility.SetDirty(p.settlementArt);AssetDatabase.SaveAssets();var scene=EditorSceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("未保存本地实例。");
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();var retained=homes.Single(h=>world.initialRegions.Any(r=>r.index==h.regionIndex));
            var siteRoot=world.initialRegions.Single(r=>r.index==retained.regionIndex).visual.transform.Find(retained.name+" · "+retained.scale+" ["+retained.id+"]");
            var instance=siteRoot.GetChild(1);var prefab=world.profile.Template(retained).modules[1].prefab;
            if(PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject)!=prefab)throw new InvalidDataException("重开后柴垛未引用预期模型。");
            var cam=Object.FindObjectOfType<RegionAtlasView>().mapCamera;cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,retained.position,5);RegionSceneCapture.Capture(cam,Out+"/retained-warm.png");RegionSceneCapture.Capture(cam,Out+"/retained-close.png");
            ForestSettlementStudy.Capture();Debug.Log("CORDWOOD_SAVED_REOPENED");
        }
    }
}
