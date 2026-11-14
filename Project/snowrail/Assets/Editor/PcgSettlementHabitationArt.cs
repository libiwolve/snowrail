using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Works on standalone house copies. Shared residential modules and footprint geometry are retained.
    internal static class PcgSettlementHabitationArt
    {
        internal static void Dress(GameObject root,SettlementHouseCondition state,PcgSettlementHabitationProfile profile,string meshFolder)
        {
            if(!profile.enabled)return;
            var renderers=root.GetComponentsInChildren<MeshRenderer>(true);
            if(state==SettlementHouseCondition.Maintained)
            {
                if(renderers.Any(r=>r.name=="封闭外墙"))
                {
                    var warm=renderers.Where(r=>r.name.Contains("窗")&&r.sharedMaterial&&r.sharedMaterial.name.Contains("保温窗暖色"))
                        .OrderBy(r=>r.bounds.center.y).ThenBy(r=>r.bounds.center.x).ToArray();
                    foreach(var window in warm.Skip(profile.maintainedWindowLimit))window.sharedMaterial=profile.coldGlass;
                }
                return;
            }
            int windows=0;
            foreach(var r in renderers)
            {
                string name=r.name;
                bool glass=r.sharedMaterials.Any(m=>m&&(m.name.Contains("小暖窗")||m.name.Contains("保温窗暖色")))&&name.Contains("窗");
                if(!glass)continue;
                r.sharedMaterial=profile.coldGlass;
                // The replacement shutter stays inside the existing glass volume; no extra clearance is invented.
                if(windows++%3!=1)
                {
                    r.sharedMaterial=profile.shutterWood;
                    var t=r.transform;var scale=t.localScale;
                    if(scale.x<scale.z)scale.z*=.87f;else scale.x*=.87f;
                    t.localScale=scale;
                }
            }
            if(windows==0)
            {
                foreach(var renderer in renderers)
                    if(renderer.sharedMaterial&&renderer.sharedMaterial.name=="RiverbendPalette")renderer.sharedMaterial=profile.legacyHouseMaterial;
                // Also support authored vertex-coloured houses without changing the original mesh.
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh=filter.sharedMesh;if(!mesh)continue;var colors=mesh.colors;
                    if(colors.Length!=mesh.vertexCount)continue;
                    bool changed=false;var vertices=mesh.vertices;var normals=mesh.normals;var bounds=mesh.bounds;
                    for(int i=0;i<colors.Length;i++)
                    {
                        var c=colors[i];
                        if(c.r>.68f&&c.g>.35f&&c.b<c.r*.55f)
                        {colors[i]=new Color(.24f,.29f,.30f,c.a);changed=true;}
                        else if(state==SettlementHouseCondition.Weathered&&c.r>.72f&&c.g>.72f&&c.b>.72f&&
                            normals.Length==vertices.Length&&normals[i].y>.35f&&vertices[i].x>bounds.center.x&&vertices[i].z>bounds.center.z-bounds.size.z*.2f)
                        {colors[i]=new Color(.34f,.38f,.39f,c.a);changed=true;}
                    }
                    if(!changed)continue;
                    var copy=Object.Instantiate(mesh);copy.name=mesh.name+" - cold windows";copy.colors=colors;
                    string path=meshFolder+"/"+Guid.NewGuid().ToString("N")+".asset";AssetDatabase.CreateAsset(copy,path);filter.sharedMesh=copy;
                }
            }
            if(state!=SettlementHouseCondition.Weathered)return;
            foreach(var r in renderers.Where(r=>r.name=="四坡雪顶"))
            {
                var filter=r.GetComponent<MeshFilter>();var source=filter.sharedMesh;var vertices=source.vertices;
                var snow=new System.Collections.Generic.List<int>();var exposed=new System.Collections.Generic.List<int>();
                var triangles=source.triangles;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var center=(vertices[triangles[i]]+vertices[triangles[i+1]]+vertices[triangles[i+2]])/3;
                    var target=center.x>source.bounds.center.x&&center.z<source.bounds.center.z+source.bounds.size.z*.2f?exposed:snow;
                    target.Add(triangles[i]);target.Add(triangles[i+1]);target.Add(triangles[i+2]);
                }
                if(exposed.Count==0||snow.Count==0)throw new InvalidOperationException("四坡屋面没有形成独立风蚀面。");
                var mesh=Object.Instantiate(source);mesh.name="风蚀四坡雪顶";mesh.subMeshCount=2;mesh.SetTriangles(snow,0);mesh.SetTriangles(exposed,1);
                AssetDatabase.CreateAsset(mesh,meshFolder+"/"+Guid.NewGuid().ToString("N")+".asset");filter.sharedMesh=mesh;
                r.sharedMaterials=new[]{r.sharedMaterial,profile.exposedRoof};
            }
            foreach(var r in renderers.Where(r=>r.name=="厚雪屋顶"||r.name=="积雪屋面"||r.name=="低层坡雪屋面"))
            {
                var original=r.sharedMaterial;r.sharedMaterial=profile.exposedRoof;
                // Uneven surviving snow plates sit within the original roof slab; closed exterior shells remain closed.
                for(int part=0;part<2;part++)
                {
                    var patch=GameObject.CreatePrimitive(PrimitiveType.Cube);patch.name="风蚀屋面残雪";
                    Object.DestroyImmediate(patch.GetComponent<Collider>());
                    patch.transform.SetParent(r.transform,false);
                    patch.transform.localPosition=new Vector3(part==0?-.31f:.26f,.405f,part==0?-.08f:.14f);
                    patch.transform.localScale=new Vector3(part==0?.30f:.40f,.20f,part==0?.78f:.52f);
                    patch.GetComponent<MeshRenderer>().sharedMaterial=original;
                }
            }
            foreach(var r in renderers.Where(r=>r.name=="封闭外墙"||r.name=="封闭住宅墙体"))
            {
                // Keep the original facade colour identity; broad patches read as lost insulation from the tabletop.
                var t=r.transform;
                foreach(float x in new[]{-.30f,.28f})
                {
                    var patch=GameObject.CreatePrimitive(PrimitiveType.Cube);patch.name="脱落护板旧底层";
                    Object.DestroyImmediate(patch.GetComponent<Collider>());patch.transform.SetParent(t,false);
                    patch.transform.localPosition=new Vector3(x,x<0?.12f:-.20f,-.5001f);
                    patch.transform.localScale=new Vector3(x<0?.18f:.24f,x<0?.25f:.17f,.0002f);
                    patch.GetComponent<MeshRenderer>().sharedMaterial=profile.exposedRoof;
                }
            }
        }
    }
}
