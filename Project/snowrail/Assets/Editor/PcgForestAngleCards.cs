using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools
{
    // Angle atlas supplies all viewing directions, including straight down, from one quad.
    public static class PcgForestAngleCards
    {
        static readonly Vector2[] Corners={Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        public static Mesh Build(IReadOnlyList<PcgForestTree> trees,string name)
        {
            if(trees.Count==0)throw new System.ArgumentException("Empty forest chunk");
            int count=trees.Count*4;var pos=new Vector3[count];var uv=new Vector2[count];var sizes=new Vector2[count];var color=new Color32[count];var ix=new int[trees.Count*6];
            var jitter=new Vector2[count];
            Bounds bounds=default;
            for(int i=0;i<trees.Count;i++)
            {
                var t=trees[i];int j=i*4,k=i*6;
                for(int q=0;q<4;q++)jitter[j+q]=t.colorJitter;
                for(int q=0;q<4;q++){pos[j+q]=t.position;uv[j+q]=Corners[q];sizes[j+q]=new Vector2(t.height*.72f,t.height);color[j+q]=new Color32(0,(byte)t.variant,(byte)(255-t.palette),255);}
                ix[k]=j;ix[k+1]=j+1;ix[k+2]=j+2;ix[k+3]=j;ix[k+4]=j+2;ix[k+5]=j+3;
                // The shader rotates a 1.3h square in 3D. Its circumscribed sphere bounds every orientation.
                var b=new Bounds(t.position+Vector3.up*(t.height*.5f),Vector3.one*(1.3f*Mathf.Sqrt(2)*t.height+.002f));
                if(i==0)bounds=b;else bounds.Encapsulate(b);
            }
            var mesh=new Mesh{name=name,indexFormat=count<=65535?IndexFormat.UInt16:IndexFormat.UInt32};
            mesh.vertices=pos;mesh.uv=uv;mesh.uv2=sizes;
            // Missing vertex attributes are backend dependent. An explicit zero selects the root quad.
            mesh.uv3=new Vector2[count];mesh.uv4=jitter;mesh.colors32=color;mesh.triangles=ix;mesh.bounds=bounds;return mesh;
        }
    }
}
