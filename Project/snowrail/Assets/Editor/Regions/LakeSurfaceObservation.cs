using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    // Read-only diagnosis of the retained lake next to the r1-1 approach.
    public static class LakeSurfaceObservation
    {
        const string Output="../../美术/地区远征-湖面显示核对";
        public static void Run(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))
                throw new InvalidOperationException("需要已保存的当前沙盘，不能在此生成世界。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var entry=world.initialRegions.Single(e=>e.index==5);
            var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
            var surfaces=entry.visual.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("连片湖冰 ")).ToArray();
            var notes=new List<string>{plan.worldId,"Retained r1-1 meshes; no world initialization, generation, scene save or gameplay change."};
            var samples=new List<string>{"col\trow\tx\tz\tsurface\tbed\tfrozen\tcoarseLakeSurface"};
            int total=0,near=0;float maxError=0;
            for(int first=0;first<plan.cellRows;first+=16){
                var expected=new List<Vector3>();
                for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                    var cell=data.cells[row*plan.cellColumns+col];
                    if(!cell.water||!cell.frozen||cell.river)continue;
                    var p=plan.CellPosition(5,col,row,cell.height);expected.Add(p);total++;
                    if(p.x<300||p.x>355||p.z<270||p.z>330)continue;
                    var source=plan.nature.At(p);near++;
                    if(!source.lake||Mathf.Abs(source.lakeSurface-cell.height)>.001f||cell.groundHeight>cell.height)
                        throw new InvalidDataException("保存细格与自然湖面不一致。");
                    samples.Add(col+"\t"+row+"\t"+p.x+"\t"+p.z+"\t"+cell.height+"\t"+cell.groundHeight+"\t"+cell.frozen+"\t"+source.lakeSurface);
                }
                var filter=surfaces.SingleOrDefault(f=>f.name=="连片湖冰 "+first);
                if(expected.Count==0){if(filter)throw new InvalidDataException("意外湖面网格。");continue;}
                if(!filter||filter.sharedMesh.vertexCount!=expected.Count*18)throw new InvalidDataException("保存湖面网格缺格。");
                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var normals=mesh.normals;
                for(int i=0;i<expected.Count;i++)for(int face=0;face<6;face++){
                    float error=Vector3.Distance(filter.transform.TransformPoint(vertices[i*18+face*3]),expected[i]);maxError=Mathf.Max(maxError,error);
                    if(error>.001f||normals[i*18+face*3].y<.99f)throw new InvalidDataException("湖面中心或法线不匹配。");
                }
                var renderer=filter.GetComponent<MeshRenderer>();var material=renderer.sharedMaterial;
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||material!=world.profile.scenery.lakeSurface||!material.shader.isSupported||ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidDataException("湖面表现连接无效。");
                notes.Add(filter.name+" cells="+expected.Count+" vertices="+mesh.vertexCount+" material="+AssetDatabase.GetAssetPath(material)+" shader="+material.shader.name+" bounds="+renderer.bounds);
            }
            if(near==0)throw new InvalidDataException("诊断范围没有湖格。");
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;
            var position=camera.transform.position;var rotation=camera.transform.rotation;var clear=camera.clearFlags;var background=camera.backgroundColor;
            float size=camera.orthographicSize,aspect=camera.aspect;bool orthographic=camera.orthographic;int mask=camera.cullingMask;
            try{
                camera.cullingMask&=~(1<<31);RegionSceneCapture.Frame(camera,new Vector3(330,8,300),23);
                Shot("01-保留湖面");camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.magenta;Shot("02-紫色背景");
                foreach(var f in surfaces)f.GetComponent<MeshRenderer>().enabled=false;
                Shot("03-临时隐藏湖面");
            }finally{
                foreach(var f in surfaces)f.GetComponent<MeshRenderer>().enabled=true;
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;camera.aspect=aspect;camera.orthographic=orthographic;
                camera.cullingMask=mask;camera.clearFlags=clear;camera.backgroundColor=background;
            }
            notes.Add("lakeCells="+total+" focusLakeCells="+near+" maxMeshCenterError="+maxError);
            notes.Add("Camera and renderers restored in memory. No assets or scene saved.");
            File.WriteAllLines(Output+"/result.txt",notes);File.WriteAllLines(Output+"/cells.tsv",samples);
            Debug.Log("LAKE_SURFACE_OBSERVATION_PASS "+notes[notes.Count-2]);
            void Shot(string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");}
        }
    }
}
