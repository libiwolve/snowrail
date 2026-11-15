using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class MineExteriorCapture
    {
        public static void RefreshAndCapture()
        {
            string scene=File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string original=world.document.text;
            world.persist=false;world.Initialize();
            var mine=plan.sites.Single(s=>s.id==plan.mineSidings.Single().siteId);
            var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.orthographic=true;
            string folder="../../美术/地区远征-矿场输送架/"+plan.worldId;Directory.CreateDirectory(folder);
            Shot("01-之前",mine.position+new Vector3(.4f,1,-5.7f),5.8f);
            var meshes=world.GetComponentsInChildren<MeshFilter>(true)
                .Where(m=>AssetDatabase.GetAssetPath(m.sharedMesh).StartsWith(MajorMineArt.Folder+"/",StringComparison.Ordinal)).ToArray();
            if(meshes.Length!=6)throw new InvalidDataException("当前场景没有引用完整的六份矿场源网格，停止局部更新。");
            MajorMineArt.RefreshExterior();
            Shot("02-输送带与卸煤槽",mine.position+new Vector3(.4f,1,-5.7f),5.8f);
            Shot("03-矿场与装车线",mine.position+new Vector3(0,1,-2),12);
            if(world.document.text!=original)throw new InvalidDataException("外观更新不应更改已保存世界数据。");
            Debug.Log("MINE_EXTERIOR_PASS world="+plan.worldId+" sourceMeshes="+meshes.Length+" revision="+world.profile.expansion.artRevision+" savedSceneUnchanged="+scene);
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\nsource meshes="+meshes.Length+"\nartRevision="+world.profile.expansion.artRevision+"\nWorld facts and saved scene unchanged.");
            void Shot(string id,Vector3 focus,float size){
                camera.orthographicSize=size;camera.transform.position=focus+new Vector3(.5f,.72f,-1).normalized*30;
                camera.transform.LookAt(focus);RegionSceneCapture.Capture(camera,folder+"/"+id+".png");
            }
        }
    }
}
