using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Reuses the published city identity and its reserved land; no world regeneration.
    public static class MainCityExterior
    {
        const string Appearance="Assets/Art/WinterSettlementVariedCityV04/CityAppearance.asset";
        const string Recipe="Assets/Art/WinterSettlementVariedCityV04/CityComposition.asset";
        const string Models="Assets/Art/WinterCityVariedV03/Modules/";

        [MenuItem("Snowrail/聚落/更新主地图城市街区")]
        public static void Rebuild()=>Bake(false);
        [MenuItem("Snowrail/聚落/仅更新城市街道")]
        static void UpdateStreets()=>Bake(true);
        static void Bake(bool streetsOnly)
        {
            if(Application.isPlaying)return;
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Appearance);
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if(!appearance||!p)throw new InvalidOperationException("缺少主地图城市或世界配方。");
            string path=AssetDatabase.GetAssetPath(appearance.prefab);
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/city-exterior");
            Directory.CreateDirectory(output);
            if(!File.Exists(output+"/City-before.prefab"))File.Copy(path,output+"/City-before.prefab");
            if(!File.Exists(output+"/Appearance-before.asset"))File.Copy(Appearance,output+"/Appearance-before.asset");
            var root=PrefabUtility.LoadPrefabContents(path);
            SettlementCompositionBaker.Result built=null;
            SettlementComposition pending=null;
            try
            {
                var recipe=AssetDatabase.LoadAssetAtPath<SettlementComposition>(Recipe);
                if(streetsOnly&&!recipe)throw new InvalidOperationException("缺少现役城市街道配方。");
                if(!recipe){recipe=CreateRecipe(root,appearance);pending=recipe;}
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                built=SettlementCompositionBaker.Build(recipe,map,surface);
                var bounds=SettlementCompositionBaker.BoundsOf(built.root);
                var reserved=new HashSet<int>(appearance.reservedCells);
                if(PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>()).Any(id=>!reserved.Contains(id)))
                    throw new InvalidOperationException("新城市超出现有统一占地，停止应用。");
                CheckBuildings(built.root);
                CheckCourts(built.root,recipe);
                if(pending){AssetDatabase.CreateAsset(pending,Recipe);pending=null;}
                // Preserve the original root/file identity used by all existing scenes.
                if(streetsOnly){
                    const string roads="Paths and stepped approaches";
                    var old=root.transform.Find(roads);
                    var fresh=built.root.transform.Find(roads);
                    if(!old||!fresh)throw new InvalidOperationException("缺少已有或新建街道组。");
                    // Compare the new court against the buildings actually retained in the prefab.
                    var buildings=root.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&t!=root.transform)
                        .Select(t=>SettlementCompositionBaker.BoundsOf(t.gameObject)).ToArray();
                    if(buildings.Length!=recipe.modules.Length)throw new InvalidOperationException("原建筑数量与现役配方不一致。");
                    foreach(Transform slab in fresh){
                        if(slab.name!="六角雪庭环巷")continue;
                        var b=slab.GetComponent<Renderer>().bounds;
                        b.center+=root.transform.position-built.root.transform.position;
                        if(buildings.Any(h=>b.min.x<h.max.x&&b.max.x>h.min.x&&b.min.z<h.max.z&&b.max.z>h.min.z))
                            throw new InvalidOperationException("雪庭步道与原有建筑相交。");
                    }
                    Object.DestroyImmediate(old.gameObject);fresh.SetParent(root.transform,false);
                }else{
                    foreach(var child in root.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                    foreach(var child in built.root.transform.Cast<Transform>().ToArray())child.SetParent(root.transform,false);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException("城市预制体保存失败。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output+(streetsOnly?"/streets-applied.txt":"/applied.txt"),"Main-project city prefab updated in place; 64 homes + 14 service modules. Same appearance GUID, location and reserved cells. Streets only: "+streetsOnly+". Source composition: "+Recipe+"\nBounds: "+bounds);
                Debug.Log("城市街区已更新到主地图：64住宅、14公共/生产设施；统一占地保持。" );
            }
            finally{if(pending)Object.DestroyImmediate(pending);if(built!=null)Object.DestroyImmediate(built.root);PrefabUtility.UnloadPrefabContents(root);}
        }

        static SettlementComposition CreateRecipe(GameObject root,PcgSiteAppearance appearance)
        {
            var recipe=ScriptableObject.CreateInstance<SettlementComposition>();
            recipe.displayName=root.name;recipe.centerCell=appearance.centerCell;
            recipe.designNotes="64栋住宅与14个公共/生产模块；短街错列、低屋围合与集中高楼。仅沙盘外观，不改变城市生计、人口或路网。";
            recipe.foundationMaterial=AssetDatabase.LoadAssetAtPath<Material>(Models+"旧混凝土.mat");
            recipe.pathMaterial=AssetDatabase.LoadAssetAtPath<SettlementArtKit>("Assets/Art/WinterGrainDepotV02/ArtKit.asset").pathMaterial;
            recipe.edgeClearance=.35f;
            var placements=new List<SettlementModulePlacement>();
            // Retain every existing service building and its approved location.
            foreach(Transform group in root.transform)foreach(Transform t in group)
            {
                if(t.name.StartsWith("ward",StringComparison.Ordinal)||!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))continue;
                var prefab=PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if(!prefab)continue;
                var at=root.transform.InverseTransformPoint(t.position);at.y=0;
                placements.Add(new SettlementModulePlacement{name=t.name,group=group.name,prefab=prefab,offset=at,yaw=t.localEulerAngles.y,scale=t.localScale});
            }
            if(placements.Count!=14)throw new InvalidOperationException("城市原有公共设施数量不符："+placements.Count);
            var lanes=new List<SettlementLane>();
            var courts=new List<Bounds>();
            for(int block=0;block<4;block++)
            {
                float cx=block<2?-21:21,cz=block%2==0?-20:20;
                float turn=new[]{-4f,5f,4f,-3f}[block];
                Vector3 Place(float x,float z)=>new Vector3(cx,0,cz)+Quaternion.Euler(0,turn,0)*new Vector3(x,0,z);
                Vector2 Point(float x,float z){var v=Place(x,z);return new Vector2(v.x,v.z);}
                // A five-house low street, a shorter high street, and two offset rows.
                // Their missing plots form courtyards instead of four identical 4x4 grids.
                int[] counts=block%2==0?new[]{5,3,4,4}:new[]{4,4,3,5};
                string district=new[]{"西南旧街围院","西北增建高楼","东南供热住区","东北坡顶老街"}[block];
                for(int r=0;r<4;r++)
                {
                    int count=counts[r];float z=new[]{-14f,-4.5f,5f,14.5f}[r];
                    float spacing=count==5?7.5f:count==3?10.2f:9.2f;
                    float shift=count==3?(block<2?-4f:4f):r%2==0?-.6f:.6f;
                    for(int c=0;c<count;c++)
                    {
                        float x=(c-(count-1)*.5f)*spacing+shift;
                        int floors=count==5?new[]{2,3,2,4,3}[c]:
                            count==3?new[]{8,3,9}[c]:new[]{4,6,5,3}[(c+r+block)%4];
                        // Narrow low houses keep the long old street tightly packed.
                        if(count==5&&floors==4)floors=2;
                        float yaw=(r%2==0?0:180);
                        if(count==3&&c==1)yaw+=90;
                        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Models+floors+"层寒地住宅.prefab");
                        placements.Add(new SettlementModulePlacement{name=$"ward{block}_{r}_{c}/0",group=district,prefab=prefab,
                            offset=Place(x,z),yaw=yaw+turn,scale=Vector3.one});
                    }
                    if(count==3) courts.Add(new Bounds(Place(-shift*3.6f,z),new Vector3(5,1,6)));
                }
                foreach(float z in new[]{-9.25f,.25f,9.75f})
                    lanes.Add(new SettlementLane{name=district+"短巷",width=.7f,points=new[]{Point(-18,z),Point(18,z)}});
            }
            lanes.Add(new SettlementLane{name="中央通行街",width=2,points=new[]{new Vector2(0,-40),new Vector2(0,40)}});
            lanes.Add(new SettlementLane{name="东西连接街",width=1.4f,points=new[]{new Vector2(-42,0),new Vector2(42,0)}});
            lanes.Add(new SettlementLane{name="生产街",width=1.6f,points=new[]{new Vector2(-43,-40),new Vector2(39,-40)}});
            lanes.Add(new SettlementLane{name="供水街",width=1.2f,points=new[]{new Vector2(-35,39),new Vector2(32,40)}});
            recipe.modules=placements.ToArray();recipe.lanes=lanes.ToArray();recipe.openCourts=courts.ToArray();
            return recipe;
        }

        static void CheckBuildings(GameObject root)
        {
            var buildings=root.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToArray();
            var bounds=buildings.Select(t=>SettlementCompositionBaker.BoundsOf(t.gameObject)).ToArray();
            for(int i=0;i<bounds.Length;i++)for(int j=i+1;j<bounds.Length;j++)
                if(bounds[i].min.x<bounds[j].max.x&&bounds[i].max.x>bounds[j].min.x&&bounds[i].min.z<bounds[j].max.z&&bounds[i].max.z>bounds[j].min.z)
                    throw new InvalidOperationException("城市建筑重叠："+buildings[i].name+" / "+buildings[j].name);
        }

        static void CheckCourts(GameObject root,SettlementComposition recipe)
        {
            var buildings=root.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject));
            foreach(var t in buildings)
            {
                var building=SettlementCompositionBaker.BoundsOf(t.gameObject);
                foreach(var local in recipe.openCourts)
                {
                    var court=new Bounds(root.transform.position+local.center,local.size);
                    if(building.min.x<court.max.x&&building.max.x>court.min.x&&building.min.z<court.max.z&&building.max.z>court.min.z)
                        throw new InvalidOperationException("院落空地被建筑占用："+t.name);
                }
            }
        }
    }
}
