using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgWinterTreeKit
    {
        public static PcgForestPalette Build(PcgWorldPresentation world,string folder){
            var snowStyle=world.vegetation.templateSnow;if(snowStyle)snowStyle.Validate();
            var material=new Material(world.vegetation.nearMaterial){name="Winter tree fixed tint"};
            material.SetFloat("_TreeTintEnabled",1);AssetDatabase.CreateAsset(material,folder+"/TreeNear.mat");world.vegetation.nearMaterial=material;
            var prefabs=new GameObject[3,3];string[] names={"SnowCedar","ColdLarch","WhiteBirch"};
            for(int species=0;species<3;species++)for(int variant=0;variant<3;variant++){
                string name=names[species]+variant;var mesh=PcgWinterTreeGeometry.Build(species,variant,name,snowStyle);
                AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");var go=new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                prefabs[species,variant]=PrefabUtility.SaveAsPrefabAsset(go,folder+"/"+name+".prefab");Object.DestroyImmediate(go);
            }
            var source=world.world.settings.biome;
            var templates=new List<PcgBiomeTreeTemplate>();
            for(int i=0;i<source.rules.Length;i++){
                var rule=source.rules[i];if(!rule.enabled)continue;
                var t=ScriptableObject.CreateInstance<PcgBiomeTreeTemplate>();t.name=rule.name+"树木模板";t.biome=i;t.source=source;
                int species=rule.name.Contains("落叶松")?1:rule.name.Contains("白桦")||rule.name.Contains("阔叶")?2:0;
                t.prefabs=new[]{prefabs[species,0],prefabs[species,1],prefabs[species,2]};
                if(rule.name.Contains("落叶松"))t.weights=new Vector3(.46f,.26f,.28f);
                else if(rule.name.Contains("白桦")||rule.name.Contains("阔叶"))t.weights=new Vector3(.25f,.30f,.45f);
                else if(rule.name.Contains("冻沼"))t.prefabs=new[]{prefabs[0,0],prefabs[2,1],prefabs[2,2]};
                t.Validate();AssetDatabase.CreateAsset(t,folder+"/Biome"+i+"Template.asset");
                // A template does not override ecological eligibility or put trees on bare biomes.
                if(rule.treeDensity<=0||rule.steamPerCell>0)continue;
                templates.Add(t);
            }
            return PcgBiomeTemplateBaker.BakeModels(world.vegetation,templates.ToArray(),folder);
        }
        public static void Showcase(PcgWorldPresentation p,string output){
            var root=new GameObject("Winter tree templates showcase");
            var palette=p.vegetation.palette;int[] biomes={4,5,6};
            for(int s=0;s<3;s++){
                var entry=palette.entries.First(e=>e.biome==biomes[s]);
                for(int v=0;v<3;v++){
                    var go=new GameObject(entry.label+v);go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(s*6+v*1.7f,0,0);
                    go.AddComponent<MeshFilter>().sharedMesh=entry.models[v];go.AddComponent<MeshRenderer>().sharedMaterial=p.vegetation.nearMaterial;
                }
            }
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.transform.SetParent(root.transform,false);ground.transform.localPosition=new Vector3(8,-.22f,0);ground.transform.localScale=new Vector3(24,.3f,12);
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.82f,.87f,.88f);ground.GetComponent<Renderer>().sharedMaterial=mat;
            var camera=new GameObject("Template camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=5.4f;camera.aspect=16f/9;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);camera.transform.SetPositionAndRotation(new Vector3(8,7,-18),Quaternion.LookRotation(new Vector3(0,-4.8f,18)));
            PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,"templates.png"));
            Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(root);Object.DestroyImmediate(mat);
        }
    }
}
