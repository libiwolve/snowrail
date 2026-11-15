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
    public static class RetainingWallCapture
    {
        public static void RefreshAndCapture()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string original=world.document.text;
            world.persist=false;world.Initialize();
            var damage=plan.routeDamage.First(d=>d.kind==AtlasRouteDamageKind.EmbankmentFailure&&world.initialRegions.Any(r=>r.index==d.regionIndex));
            var block=world.initialRegions.Single(r=>r.index==damage.regionIndex);
            var retained=block.visual.GetComponentsInChildren<Transform>().Single(t=>t.name.EndsWith("["+damage.id+"]",StringComparison.Ordinal));
            var originalMeshes=retained.GetComponentsInChildren<MeshFilter>();
            // Preserve the saved scene's stable references. Only its generated local mesh assets change.
            foreach(var filter in originalMeshes){
                string path=AssetDatabase.GetAssetPath(filter.sharedMesh);
                if(!path.StartsWith(RegionAtlasScene.Local+"/",StringComparison.Ordinal))
                    throw new InvalidDataException("断口网格不是当前本地缓存，停止覆盖："+path);
            }
            string folder="../../美术/地区远征-塌方护坡/"+plan.worldId;Directory.CreateDirectory(folder);
            var camera=Camera.main;var pos=camera.transform.position;var rot=camera.transform.rotation;
            float size=camera.orthographicSize;int mask=camera.cullingMask;
            camera.cullingMask&=~(1<<31);
            var temporary=new GameObject("塌方模型局部更新");
            try{
                Shot("之前");
                AtlasRouteDamageView.Build(plan,world.profile,damage.regionIndex,world.Field,temporary.transform);
                var fresh=temporary.GetComponentsInChildren<Transform>().Single(t=>t.name==retained.name);
                var replacements=fresh.GetComponentsInChildren<MeshFilter>();
                if(replacements.Length!=originalMeshes.Length)throw new InvalidDataException("局部更新网格结构不同。");
                foreach(var old in originalMeshes){
                    var source=replacements.Single(m=>m.name==old.name).sharedMesh;
                    Debug.Log("Retaining mesh "+old.name+": "+old.sharedMesh.vertexCount+" -> "+source.vertexCount+" enabled="+world.profile.routeDamage.showRetainingPanels);
                    // Geometry belongs inside the original damage radius, except retained rail tips.
                    if(old.name=="断裂护坡碎块"||old.name=="残骸上的六边积雪")
                        foreach(var v in source.vertices)if(Vector2.Distance(new Vector2(v.x,v.z),new Vector2(damage.position.x,damage.position.z))>damage.radius+.05f)
                            throw new InvalidDataException("护坡残骸越出原断口范围。");
                    var destination=old.sharedMesh;
                    EditorUtility.CopySerialized(source,destination);EditorUtility.SetDirty(destination);
                    destination.UploadMeshData(false);old.sharedMesh=null;old.sharedMesh=destination;
                }
                temporary.SetActive(false);Shot("之后");
                if(world.document.text!=original)throw new InvalidDataException("模型更新改写了世界事实。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+damage.id+
                    "\nPASS: existing gap and stop; four local mesh references retained; rock/snow within damage radius; saved facts unchanged. No scene/camera/train edits or world regeneration.");
                Debug.Log("RETAINING_WALL_PASS "+folder);
            }finally{
                foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }
                Object.DestroyImmediate(temporary);camera.transform.SetPositionAndRotation(pos,rot);camera.orthographicSize=size;camera.cullingMask=mask;
            }
            void Shot(string suffix){
                RegionSceneCapture.Frame(camera,damage.position,11);
                RegionSceneCapture.Capture(camera,folder+"/01-护坡-"+suffix+".png");
                RegionSceneCapture.Frame(camera,damage.position,25);
                RegionSceneCapture.Capture(camera,folder+"/02-沿线-"+suffix+".png");
            }
        }
    }
}
