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
    // Details are authored into the existing shared prefabs. Building positions and reserved land are unchanged.
    internal static class WinterCityHousingExterior
    {
        const string Folder="Assets/Art/WinterCityVariedV03/Modules/";
        const string Marker="寒地住宅外壳";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/city-housing");
        [MenuItem("Snowrail/聚落/补齐寒地城市住宅外壳")]
        static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在保存的正常长途沙盘编辑状态操作。");
            Directory.CreateDirectory(Output);
            Photos("before");var opened=new List<(GameObject root,string path)>();var notes=new List<string>();
            try
            {
                foreach(int floors in new[]{2,3,4,5,6,8,9})
                {
                    string path=Folder+floors+"层寒地住宅.prefab";
                    string backup=Output+"/"+floors+"-before.prefab";
                    if(File.Exists(backup))throw new IOException("保留原外壳备份，请直接编辑已生成的模块。");
                    File.Copy(path,backup);var root=PrefabUtility.LoadPrefabContents(path);opened.Add((root,path));
                    if(root.transform.Find(Marker))throw new InvalidOperationException("住宅已有外壳细节。");
                    var before=SettlementCompositionBaker.BoundsOf(root);Dress(root,floors);
                    var after=SettlementCompositionBaker.BoundsOf(root);
                    if((before.min-after.min).sqrMagnitude>.000001f||(before.max-after.max).sqrMagnitude>.000001f)
                        throw new InvalidDataException("新增外壳改变了原建筑包络："+floors);
                    notes.Add(floors+" floors: original/updated bounds identical "+before);
                }
                foreach(var item in opened)if(!PrefabUtility.SaveAsPrefabAsset(item.root,item.path))throw new IOException("住宅保存失败。");
                AssetDatabase.SaveAssets();
            }
            finally{foreach(var item in opened)PrefabUtility.UnloadPrefabContents(item.root);}
            notes.Add(PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene()));
            File.WriteAllLines(Output+"/applied.txt",notes);Photos("after");
            Debug.Log("城市住宅外壳更新完成；原街区占地和位置保留。"+Output);
        }
        static void Dress(GameObject root,int floors)
        {
            Material Mat(string name){var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");if(!mat)throw new FileNotFoundException(name);return mat;}
            var iron=Mat("暗铁");var stone=Mat("旧混凝土");var warm=Mat("保温窗暖色");
            var wall=root.transform.Find("封闭外墙");var roof=root.transform.Find("厚雪屋顶");var snow=roof.GetComponent<Renderer>().sharedMaterial;
            float w=wall.localScale.x,d=wall.localScale.z,h=wall.localScale.y;
            var group=new GameObject(Marker).transform;group.SetParent(root.transform,false);
            void Box(string name,Vector3 p,Vector3 size,Material material)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(group,false);go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
            }
            // Thin external insulation ribs sit under the existing roof overhang.
            foreach(int side in new[]{-1,1})
            {
                float x=side*(w*.5f+.035f);
                foreach(float z in new[]{-d*.40f,d*.40f})Box("侧墙保温压条",new Vector3(x,h*.5f,z),new Vector3(.06f,h-.2f,.14f),stone);
                Box("侧墙基脚",new Vector3(x,.48f,0),new Vector3(.065f,.52f,d*.94f),iron);
                // One narrow stairwell window column: visible structure on the previously blank gable.
                float stairZ=(floors%2==0?1:-1)*d*.13f;
                for(int floor=0;floor<floors;floor++)
                {
                    float y=1.35f+floor*2.3f;
                    Box("楼梯间窗框",new Vector3(side*(w*.5f+.075f),y,stairZ),new Vector3(.07f,.97f,.85f),iron);
                    Box("楼梯间窄窗",new Vector3(side*(w*.5f+.116f),y,stairZ),new Vector3(.025f,.74f,.61f),floor%3==1?stone:warm);
                }
                if(floors>=4)
                    Box("侧墙中层腰线",new Vector3(x,Mathf.Floor(floors*.5f)*2.3f+.35f,0),new Vector3(.065f,.16f,d*.95f),stone);
            }
            // Door vestibule uses the already reserved porch footprint.
            float front=-d*.5f;
            foreach(int side in new[]{-1,1})Box("门斗侧板",new Vector3(side*.80f,1.05f,front-.53f),new Vector3(.10f,2.08f,.75f),stone);
            Box("入口横梁",new Vector3(0,2.08f,front-.85f),new Vector3(1.70f,.15f,.13f),iron);
            if(floors<4)return; // Keep the existing pitched low roofs.
            float top=roof.localPosition.y+roof.localScale.y*.5f;
            Box("屋顶检修舱",new Vector3(floors%2==0?-.65f:.65f,top+.25f,-.7f),new Vector3(1.55f,.50f,1.65f),stone);
            Box("检修舱积雪",new Vector3(floors%2==0?-.65f:.65f,top+.53f,-.7f),new Vector3(1.66f,.10f,1.76f),snow);
            foreach(int side in new[]{-1,1})
                Box("低矮防风屋沿",new Vector3(side*(w*.5f-.10f),top+.12f,0),new Vector3(.14f,.24f,d*.80f),stone);
        }
        [MenuItem("Snowrail/聚落/查看寒地城市住宅外壳")]
        static void View()=>Photos("after");
        static void Photos(string phase)
        {
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var appearance=boot.places.bindings.Single(b=>b.placeId=="p1-city-676916").appearance;
            var city=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
            var go=new GameObject("临时城市外壳取景"){hideFlags=HideFlags.HideAndDontSave};string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();var at=city.position;
                WinterTeamViews.Close(camera,chunks,"city-"+phase,at+new Vector3(70,58,-72),at+Vector3.up*7,58);
                var buildings=city.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&t.name.StartsWith("ward")).OrderBy(t=>t.position.z).ThenByDescending(t=>t.position.x).ToArray();
                var house=buildings.First(t=>t.GetComponentsInChildren<Renderer>().Max(r=>r.bounds.max.y)-t.position.y>10);
                var target=house.position+Vector3.up*5;
                WinterTeamViews.Close(camera,chunks,"housing-"+phase,target+house.TransformDirection(new Vector3(14,9,-16)),target,53);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
        }
    }
}
