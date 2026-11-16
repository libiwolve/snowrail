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
    public static class MineVillageCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);
            var sites=plan.sites.Where(s=>s.scale=="Village"&&s.livelihood=="coal").ToArray();
            if(sites.Length==0)throw new InvalidDataException("当前地图没有矿村。");
            var site=sites.First(s=>world.initialRegions.Any(r=>r.index==s.regionIndex));
            var rule=p.settlementArt.rules.Single(r=>r.scale=="Village"&&r.livelihood=="coal");
            string output="../../美术/地区远征-矿村手摇井架/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);File.Copy(scene,backup+"/Expedition.unity");
            Directory.CreateDirectory(MineVillageArt.Folder);AssetDatabase.Refresh();
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            var indices=new System.Collections.Generic.Dictionary<CompactSiteProfile,int>();
            try{
                cam.cullingMask&=~(1<<31);Close();RegionSceneCapture.Capture(cam,output+"/01-矿村之前.png");
                for(int i=0;i<rule.variants.Length;i++){
                    var combo=rule.variants[i];string path=AssetDatabase.GetAssetPath(combo);File.Copy(path,backup+"/"+Path.GetFileName(path));
                    int index=Array.FindIndex(combo.modules,m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(MiningHeadframeArt.Folder+"/",StringComparison.Ordinal));
                    if(index<0)throw new InvalidDataException("矿村旧井架缺失或已替换，请勿重复安装。");
                    var module=combo.modules[index];var before=AtlasSettlementEdges.ModuleBounds(module);indices.Add(combo,index);
                    module.prefab=MineVillageArt.Make(p,module.prefab,i);var after=AtlasSettlementEdges.ModuleBounds(module);
                    if(after.min.x<before.min.x-.001f||after.max.x>before.max.x+.001f||after.min.z<before.min.z-.001f||after.max.z>before.max.z+.001f||
                        Mathf.Abs(after.min.y-before.min.y)>.001f||after.max.y>before.max.y)
                        throw new InvalidDataException("手摇井架超出原井架占地、接地或高度。");
                    EditorUtility.SetDirty(combo);
                }
                foreach(var s in sites){
                    var region=world.initialRegions.FirstOrDefault(r=>r.index==s.regionIndex);if(region==null)continue;
                    var combo=p.Template(s);int index=indices[combo];var module=combo.modules[index];
                    var holder=region.visual.transform.Find(s.name+" · "+s.scale+" ["+s.id+"]");var old=holder.GetChild(index);
                    var next=(GameObject)PrefabUtility.InstantiatePrefab(module.prefab,holder);next.transform.localPosition=module.offset;
                    next.transform.localRotation=Quaternion.Euler(0,module.yaw,0);next.transform.localScale=Vector3.one*module.scale;next.transform.SetSiblingIndex(index);Object.DestroyImmediate(old.gameObject);
                }
                Close();RegionSceneCapture.Capture(cam,output+"/02-矿村现在.png");
                var actual=p.Template(site);var frame=actual.modules[indices[actual]];
                var focus=site.position+AtlasSettlementEdges.ModuleBounds(frame).center;
                cam.orthographicSize=2.9f;cam.transform.position=focus+Quaternion.Euler(0,frame.yaw,0)*new Vector3(6,5,-7);cam.transform.LookAt(focus);
                RegionSceneCapture.Capture(cam,output+"/03-手摇井架.png");
                RegionSceneCapture.Frame(cam,site.position,23);RegionSceneCapture.Capture(cam,output+"/04-矿村沙盘.png");
                p.Validate();AssetDatabase.SaveAssets();
            }finally{cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;}
            if(world.document.text!=facts)throw new InvalidDataException("矿村外观修改了地图事实。");
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("矿村外观保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nmining-village-windlass-v1; actual="+site.id+" region="+site.regionIndex+" template="+p.Template(site).name+
                "\nminingVillages="+sites.Length+" templates="+rule.variants.Length+"\nOnly Village-coal production modules changed. XZ envelope contained, ground preserved, height reduced. Existing scene instance saved; world facts unchanged. Other scales retained. No full regeneration or journey/performance test.\n");
            Debug.Log("MINE_VILLAGE_SAVED "+plan.worldId);
            void Close(){var focus=site.position+Vector3.up;cam.orthographic=true;cam.orthographicSize=7.5f;cam.aspect=16f/9;
                cam.transform.position=focus+new Vector3(9,10,-14);cam.transform.LookAt(focus);}
        }
    }
}
