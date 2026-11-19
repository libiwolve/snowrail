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
    public static class WildernessShelterCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;string facts=world.document.text;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);var sites=plan.sites.Where(s=>s.scale=="Village"&&s.livelihood=="shelter").ToArray();
            if(sites.Length!=1)throw new InvalidDataException("此批按当前唯一荒野村取景；落点数量改变。");
            var site=sites[0];var initial=world.initialRegions.FirstOrDefault(r=>r.index==site.regionIndex);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="Village"&&r.livelihood=="shelter");
            string output="../../美术/地区远征-荒野歇脚棚/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            if(initial!=null)File.Copy(scene,backup+"/Expedition.unity");
            Directory.CreateDirectory(WildernessShelterArt.Folder);AssetDatabase.Refresh();
            var field=new RegionAtlasField(plan,p);GameObject temp=null;Transform parent;
            if(initial!=null)parent=initial.visual.transform;
            else{temp=new GameObject("真实荒野村取景");parent=temp.transform;var build=RegionAtlasVisuals.Build(plan,p,field.Generate(site.regionIndex),field,parent);while(build.MoveNext()){}}
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            var indices=new System.Collections.Generic.Dictionary<CompactSiteProfile,int>();
            try{
                cam.cullingMask&=~(1<<31);Close();RegionSceneCapture.Capture(cam,output+"/01-荒野村之前.png");
                for(int i=0;i<rule.variants.Length;i++){
                    var combo=rule.variants[i];string path=AssetDatabase.GetAssetPath(combo);File.Copy(path,backup+"/"+Path.GetFileName(path));
                    int index=Array.FindIndex(combo.modules,m=>AssetDatabase.GetAssetPath(m.prefab)==WildernessShelterArt.Original||AssetDatabase.GetAssetPath(m.prefab).StartsWith(WildernessShelterArt.Folder+"/",StringComparison.Ordinal));
                    if(index<0)throw new InvalidDataException("荒野村柴棚模块缺失。");
                    indices.Add(combo,index);var module=combo.modules[index];var before=AtlasSettlementEdges.ModuleBounds(module);
                    module.prefab=WildernessShelterArt.Make(p,AssetDatabase.LoadAssetAtPath<GameObject>(WildernessShelterArt.Original),i);var after=AtlasSettlementEdges.ModuleBounds(module);
                    if((before.min-after.min).sqrMagnitude>.000001f||Mathf.Abs(before.max.x-after.max.x)>.001f||Mathf.Abs(before.max.z-after.max.z)>.001f||after.max.y>before.max.y+.001f)
                        throw new InvalidDataException("歇脚棚改变了原模块范围。");EditorUtility.SetDirty(combo);
                }
                var selected=p.Template(site);int at=indices[selected];var m=selected.modules[at];
                var holder=parent.Find(site.name+" · "+site.scale+" ["+site.id+"]");var previous=holder.GetChild(at);
                var next=(GameObject)PrefabUtility.InstantiatePrefab(m.prefab,holder);next.transform.localPosition=m.offset;
                next.transform.localRotation=Quaternion.Euler(0,m.yaw,0);next.transform.localScale=Vector3.one*m.scale;next.transform.SetSiblingIndex(at);Object.DestroyImmediate(previous.gameObject);
                Close();RegionSceneCapture.Capture(cam,output+"/02-荒野村现在.png");
                var focus=site.position+AtlasSettlementEdges.ModuleBounds(m).center;cam.orthographicSize=2.5f;
                cam.transform.position=focus+new Vector3(5,4,-7);cam.transform.LookAt(focus);RegionSceneCapture.Capture(cam,output+"/03-歇脚棚.png");
                RegionSceneCapture.Frame(cam,site.position,23);RegionSceneCapture.Capture(cam,output+"/04-荒野村沙盘.png");
                p.Validate();AssetDatabase.SaveAssets();
            }finally{
                if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
                cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;
            }
            if(world.document.text!=facts)throw new InvalidDataException("荒野村外观改写了地图事实。");
            if(initial!=null&&!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("荒野村保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nwilderness-shelter-v1; actual="+site.id+" region="+site.regionIndex+" template="+p.Template(site).name+
                "\nTwo Village-shelter source combinations wired; one actual placement photographed. Old XZ envelope, footing and transforms retained; roof height reduced to 80% of original. Other scales, houses, facts and place counts unchanged. Temporary region removed; camera restored. No full generation, journey or performance test.\n");
            Debug.Log("WILDERNESS_SHELTER_SAVED "+plan.worldId);
            void Close(){var focus=site.position+Vector3.up;cam.orthographic=true;cam.orthographicSize=7.5f;cam.aspect=16f/9;
                cam.transform.position=focus+new Vector3(9,10,-14);cam.transform.LookAt(focus);}
        }
    }
}
