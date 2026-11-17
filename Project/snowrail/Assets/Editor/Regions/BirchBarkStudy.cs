using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class BirchBarkStudy
    {
        public const string Output="../../美术/地区远征-白桦树皮";
        public static void Preview()=>Run(false);
        public static void Install()=>Run(true);
        static void Run(bool install){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var entry=world.initialRegions.Single(e=>e.index==1);var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
            var trees=data.cells.Where(c=>c.tree&&c.biome==6).ToArray();if(trees.Length!=14||trees.Any(c=>c.row/16*16!=96))throw new InvalidDataException("当前白桦样段与已查数据不同。");
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;var pos=camera.transform.position;var rot=camera.transform.rotation;float zoom=camera.orthographicSize,aspect=camera.aspect;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            void Restore(){camera.transform.SetPositionAndRotation(pos,rot);camera.orthographicSize=zoom;camera.aspect=aspect;camera.orthographic=ortho;camera.cullingMask=mask;}
            var template=world.profile.forest.Template(6);var old=template.prefabs;var temp=new GameObject("白桦树皮样段");
            var existing=entry.visual.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="地区群落林带 96").ToArray();if(existing.Length==0)throw new InvalidDataException("找不到原林带。");
            bool saved=false;
            try{
                camera.cullingMask&=~(1<<31);Photograph("before");
                var replacement=install?BirchBarkArt.Load():BirchBarkArt.Create();
                // Original colored geometry is referenced intact, with only a thin bark overlay.
                for(int i=0;i<3;i++){
                    var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WinterBirch/Birch"+i+".prefab").GetComponent<MeshFilter>().sharedMesh;
                    if(!replacement[i].GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh==source))throw new InvalidDataException("白桦原树形没有保留。");
                }
                template.prefabs=replacement;AtlasForestView.Build(plan,world.profile,data,96,temp.transform);
                foreach(var previous in existing){
                    var mat=previous.GetComponent<MeshRenderer>().sharedMaterial;
                    var next=temp.GetComponentsInChildren<MeshFilter>().Single(f=>f.GetComponent<MeshRenderer>().sharedMaterial==mat);
                    var a=previous.sharedMesh;var b=next.sharedMesh;
                    if(!a.vertices.SequenceEqual(b.vertices)||!a.triangles.SequenceEqual(b.triangles)||!a.colors32.SequenceEqual(b.colors32))
                        throw new InvalidDataException("原树形或同批其他树木被改变，停止保存。");
                }
                foreach(var f in existing)f.gameObject.SetActive(false);Photograph("after");Restore();
                int count=temp.GetComponentsInChildren<MeshFilter>().Length;
                if(install){
                    string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path)+"/BirchBark";
                    if(Directory.Exists(folder))throw new IOException("已有白桦本地缓存，不覆盖。");Directory.CreateDirectory(folder);AssetDatabase.Refresh();int index=0;
                    foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/row96-"+(index++)+".asset");owner.transient=false;
                    }
                    foreach(var f in existing)Object.DestroyImmediate(f.gameObject);
                    foreach(var f in temp.GetComponentsInChildren<MeshFilter>())f.transform.SetParent(entry.visual.transform,false);
                    Object.DestroyImmediate(temp);temp=null;
                    EditorUtility.SetDirty(template);AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("白桦保存失败。");saved=true;
                }
                File.WriteAllText(Output+"/"+(install?"installed":"preview")+".txt",plan.worldId+"\n14 birches; region 1 row 96; meshes="+count+"\nOriginal geometry referenced; original template weights/height, tree coordinates and facts retained.\n");
                Debug.Log("BIRCH_BARK_"+(install?"INSTALLED":"PREVIEWED"));
            }finally{
                Restore();if(!saved){template.prefabs=old;foreach(var f in existing)if(f)f.gameObject.SetActive(true);}
                if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
            }
            void Photograph(string prefix){
                var focus=new Vector3(304.8409f,8.6794f,150);
                foreach(float size in new[]{23f,9f}){RegionSceneCapture.Frame(camera,focus,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+prefix+"-半幅"+size+".png");}
                var c=trees.OrderBy(c=>Vector3.Distance(plan.CellPosition(data.index,c.column,c.row,c.height),focus)).First();var tree=plan.CellPosition(data.index,c.column,c.row,c.height)+Vector3.up*1.8f;
                camera.orthographic=true;camera.orthographicSize=2.5f;camera.transform.position=tree+new Vector3(0,3,-12);camera.transform.LookAt(tree);RegionSceneCapture.Capture(camera,Output+"/"+prefix+"-树干近景.png");
            }
        }
        public static void RemoveEmptyStudyRootAndReview(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供本批保存清理。");
            CurrentSandbox.Open();var scene=EditorSceneManager.GetActiveScene();
            var root=scene.GetRootGameObjects().SingleOrDefault(g=>g.name=="白桦树皮样段");
            if(root){
                if(root.transform.childCount!=0||root.GetComponents<Component>().Length!=1)throw new InvalidDataException("取景根不为空，不删除。");
                Object.DestroyImmediate(root);if(!EditorSceneManager.SaveScene(scene))throw new IOException("空取景根清理保存失败。");
            }
            Review();
        }
        public static void Review(){
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var entry=world.initialRegions.Single(e=>e.index==1);
            var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var temp=new GameObject("白桦源核对");
            try{
                AtlasForestView.Build(plan,world.profile,data,96,temp.transform);
                var saved=entry.visual.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="地区群落林带 96").ToArray();var fresh=temp.GetComponentsInChildren<MeshFilter>();
                if(saved.Length!=fresh.Length)throw new InvalidDataException("林带材质数不同。");
                foreach(var f in fresh){var material=f.GetComponent<MeshRenderer>().sharedMaterial;var match=saved.Single(s=>s.GetComponent<MeshRenderer>().sharedMaterial==material);var a=match.sharedMesh;var b=f.sharedMesh;
                    if(!AssetDatabase.Contains(a)||!a.vertices.SequenceEqual(b.vertices)||!a.triangles.SequenceEqual(b.triangles)||!a.colors32.SequenceEqual(b.colors32))throw new InvalidDataException("保存林带与源不同。");}
                File.WriteAllText(Output+"/review.txt",plan.worldId+"\nSaved row 96 vertices, triangles and vertex colors equal source; meshes="+saved.Length+"\n");Debug.Log("BIRCH_BARK_SAVED_VERIFIED");
            }finally{foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
        }
    }
}
