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
    // A material-only authoring pass; all glacier geometry and natural facts remain authoritative.
    public static class GlacierSurfaceStudy
    {
        const string Output="../../美术/地区远征-山地露冰色层";
        const string MaterialPath="Assets/Art/RegionAtlasV02/Glacier/ExposedMountainIce.mat";
        const string SurfaceName="冰川来源 · 露冰面";
        static Material Make(Material source){
            var material=new Material(source){name="ExposedMountainIce"};
            var color=new Color(.64f,.76f,.80f,1);
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);
            if(material.HasProperty("_Color"))material.SetColor("_Color",color);
            return material;
        }
        static Renderer[] Surfaces(Transform root)=>root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name==SurfaceName).Cast<Renderer>().ToArray();
        public static void Preview(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供当前已保存沙盘后台制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var root=new GameObject("东侧冰面颜色对照");var original=p.glacier.surface;var sample=Make(original);
            try{
                var facts=field.Generate(11);var build=RegionAtlasVisuals.Build(plan,p,facts,field,root.transform);while(build.MoveNext()){}
                var renderers=world.initialRegions.SelectMany(r=>Surfaces(r.visual.transform)).Concat(Surfaces(root.transform)).ToArray();
                if(renderers.Length!=4||renderers.Any(r=>r.sharedMaterial!=original))throw new InvalidDataException("当前冰面材质或数量不符，停止预览。");
                foreach(bool changed in new[]{false,true}){
                    foreach(var renderer in renderers)renderer.sharedMaterial=changed?sample:original;
                    Pictures(world,plan,field,changed?"after":"before",true);
                }
                File.WriteAllText(Output+"/preview.txt",plan.worldId+"\nMaterial-only trial RGB=.64,.76,.80; 3 saved surface renderers and temporary r3-2.\nNo world, scene, source material or profile saved. River frost keeps original shared material.\n");
                Debug.Log("GLACIER_SURFACE_PREVIEWED");
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}
                Object.DestroyImmediate(root);Object.DestroyImmediate(sample);
            }
        }
        public static void Install(){
            if(!Application.isBatchMode||!File.Exists(Output+"/preview.txt"))throw new InvalidOperationException("请先检查实拍预览。");
            CurrentSandbox.Open();var scene=EditorSceneManager.GetActiveScene();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var p=world.profile;var old=p.glacier.surface;
            if(File.Exists(Output+"/scene-before.unity")||AssetDatabase.LoadMainAssetAtPath(MaterialPath))throw new IOException("已有安装备份或材质，不能重复安装。");
            var surfaces=world.initialRegions.SelectMany(r=>Surfaces(r.visual.transform)).ToArray();
            if(surfaces.Length!=3||surfaces.Any(r=>r.sharedMaterial!=old))throw new InvalidDataException("已有冰面与源不符。");
            File.Copy(scene.path,Output+"/scene-before.unity");File.Copy(AssetDatabase.GetAssetPath(p.glacier),Output+"/profile-before.asset");
            var material=Make(old);AssetDatabase.CreateAsset(material,MaterialPath);
            p.glacier.surface=material;EditorUtility.SetDirty(p.glacier);
            foreach(var renderer in surfaces){renderer.sharedMaterial=material;EditorUtility.SetDirty(renderer);}
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("冰面材质场景保存失败。");
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();
            if(world.profile.glacier.surface!=material||world.initialRegions.SelectMany(r=>Surfaces(r.visual.transform)).Any(r=>r.sharedMaterial!=material))throw new InvalidDataException("重开后冰面源和保存实例不一致。");
            if(world.profile.scenery.riverIceLip!=old)throw new InvalidDataException("河霜材质发生变化。");
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,world.profile);
            Pictures(world,plan,field,"saved",false);
            File.WriteAllText(Output+"/installed.txt",plan.worldId+"\nThree retained glacier surface renderers now use independent ExposedMountainIce. Saved and reopened.\nRiver frost, geometry, snow, cracks and natural facts unchanged.\n");
            Debug.Log("GLACIER_SURFACE_SAVED_REOPENED");
        }
        static void Pictures(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field,string tag,bool east){
            var view=Object.FindObjectOfType<RegionAtlasView>();var camera=view.mapCamera;
            camera.aspect=16f/9;camera.orthographic=true;camera.cullingMask&=~(1<<31);
            if(east){
                var edge=plan.railNetwork.edges.Single(e=>e.id=="edge-25");var line=AtlasNetworkJunctions.Edge(plan.railNetwork,edge);
                view.FrameSandbox(plan,field,AtlasRailGeometry.At(line,110),view.nearSize,true);Shot("east-map");
                view.FrameSandbox(plan,field,AtlasRailGeometry.At(line,150),view.nearSize,true);Shot("east-descent");
            }
            var retained=AtlasRailGeometry.At(plan.railNetwork.edges.Single(e=>e.id=="edge-12").points,134);
            view.FrameSandbox(plan,field,retained,view.nearSize,true);Shot("retained-map");
            RegionSceneCapture.Frame(camera,new Vector3(432.1467f,38.74865f,247.5f),7);Shot("retained-close");
            void Shot(string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+tag+"-"+name+".png");}
        }
    }
}
