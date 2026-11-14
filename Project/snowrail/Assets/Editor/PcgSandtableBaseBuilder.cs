using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class PcgSandtableBaseBuilder
    {
        internal static PcgSandtableBase Build(PcgSandtableBaseProfile profile,IEnumerable<MapStreamChunk> chunks)
        {
            profile.Validate();
            var terrain=chunks.Where(c=>c&&c.relativeFile!=null&&c.relativeFile.Replace('\\','/').Contains("/Terrain/")).ToArray();
            if(terrain.Length==0)throw new InvalidOperationException("托板必须从实际地形范围生成。");
            var bounds=terrain[0].WorldBounds;foreach(var c in terrain.Skip(1))bounds.Encapsulate(c.WorldBounds);
            var root=new GameObject("[Sandtable Base] 薄木托板").AddComponent<PcgSandtableBase>();root.profile=profile;
            float top=bounds.min.y+.02f,width=bounds.size.x+profile.border*2,depth=bounds.size.z+profile.border*2;
            root.transform.position=new Vector3(bounds.center.x,top,bounds.center.z);
            void Box(string name,float y,float height,float x,float z,Material material)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform,false);go.transform.localPosition=Vector3.up*y;go.transform.localScale=new Vector3(x,height,z);
                go.GetComponent<Renderer>().sharedMaterial=material;
            }
            float lip=Mathf.Min(1.4f,profile.thickness*.18f),step=Mathf.Min(2,profile.thickness*.2f);
            Box("哑光木面",-lip*.5f,lip,width,depth,profile.topMaterial);
            Box("深色木边",-lip-(profile.thickness-lip-step)*.5f,profile.thickness-lip-step,width,depth,profile.edgeMaterial);
            Box("内收下沿",-profile.thickness+step*.5f,step,width-2*profile.lowerStep,depth-2*profile.lowerStep,profile.topMaterial);
            root.WorldBounds=new Bounds(new Vector3(bounds.center.x,top-profile.thickness*.5f,bounds.center.z),new Vector3(width,profile.thickness,depth));
            root.gameObject.SetActive(profile.show);return root;
        }
    }
}
