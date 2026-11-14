using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class SmallHouseHipRoof
    {
        const string Folder="Assets/Art/WinterSmallSettlements/Modules/";
        const string Name="保温矮屋";
        [MenuItem("Snowrail/聚落/应用保温矮屋四坡雪顶")]
        static void Apply(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请打开已保存的主长途沙盘。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/hip-roof");
            Directory.CreateDirectory(output);
            string prefabPath=Folder+Name+".prefab",meshPath=Folder+Name+"-HipRoof.asset";
            if(!File.Exists(output+"/house-before.prefab"))File.Copy(prefabPath,output+"/house-before.prefab");
            MainSmallSettlementExterior.Photos(output,"before");
            var root=PrefabUtility.LoadPrefabContents(prefabPath);Mesh made=null;
            try{
                if(root.transform.Find("四坡雪顶"))throw new InvalidOperationException("四坡雪顶已存在；请直接编辑现有模型，避免覆盖手动修改。");
                if(File.Exists(meshPath))throw new IOException("已有屋面网格，保留原资产。");
                var before=SettlementCompositionBaker.BoundsOf(root);
                var gable=root.transform.Find("外部山墙");
                var bounds=gable.GetComponent<MeshFilter>().sharedMesh.bounds;
                // Use the existing house's eaves, ridge height and depth. Only the silhouette changes.
                float x=bounds.extents.x+.06f,z=bounds.extents.z+.15f;
                float eave=bounds.min.y,ridge=bounds.max.y,halfRidge=bounds.extents.z*.38f;
                var a=new Vector3(-x,eave,-z);var b=new Vector3(-x,eave,z);
                var c=new Vector3(x,eave,z);var d=new Vector3(x,eave,-z);
                var front=new Vector3(0,ridge,-halfRidge);var back=new Vector3(0,ridge,halfRidge);
                var build=new JourneyArtGeometry.Builder();
                build.Triangle(a,front,d,Color.white);build.Triangle(b,c,back,Color.white);
                build.Triangle(a,b,back,Color.white);build.Triangle(a,back,front,Color.white);
                build.Triangle(d,front,back,Color.white);build.Triangle(d,back,c,Color.white);
                // Closed snow lip around the four eaves, contained within the prior roof bounds.
                var corners=new[]{a,b,c,d};
                for(int i=0;i<4;i++){
                    var p=corners[i];var q=corners[(i+1)%4];var down=Vector3.down*.12f;
                    build.Triangle(p,p+down,q+down,Color.white);build.Triangle(p,q+down,q,Color.white);
                }
                made=build.Mesh("保温矮屋四坡雪顶");
                foreach(var t in root.transform.Cast<Transform>().Where(t=>t.name=="积雪屋面"||t.name=="外部山墙").ToArray())
                    Object.DestroyImmediate(t.gameObject);
                var go=new GameObject("四坡雪顶");go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=made;
                go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"覆雪.mat");
                var detail=root.transform.Find("寒地住屋外饰");
                foreach(var t in detail.Cast<Transform>().Where(t=>t.name=="山墙檐板"||t.name=="阁楼气口").ToArray())Object.DestroyImmediate(t.gameObject);
                var after=SettlementCompositionBaker.BoundsOf(root);
                if(!before.Contains(after.min)||!before.Contains(after.max)||Mathf.Abs(before.min.y-after.min.y)>.001f)
                    throw new InvalidOperationException("屋面超出原模块范围或改变落地基准。");
                AssetDatabase.CreateAsset(made,meshPath);made=null;
                if(!PrefabUtility.SaveAsPrefabAsset(root,prefabPath))throw new IOException("未保存住宅模型。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output+"/applied.txt","Hipped roof on existing insulated house only. Same source prefab identity. Bounds before="+before+"; after="+after+". No scene/occupancy/rail or core changes.");
            }finally{if(made)Object.DestroyImmediate(made);PrefabUtility.UnloadPrefabContents(root);}
            MainSmallSettlementExterior.Photos(output,"after");
        }
    }
}
