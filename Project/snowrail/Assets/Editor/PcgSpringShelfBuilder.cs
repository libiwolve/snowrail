using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
    public static class PcgSpringShelfBuilder {
        public const string Name="沿泉口生长的矿华阶沿";
        [Serializable] public sealed class Receipt { public int[] cells; public int vertices; public float maximumRadialExtent,maximumLift; }
        public static void Build(Transform root,PcgThermalShoreProfile shore,MapProtectedSurface surface,PcgThermalShoreBuilder.Vent[] vents,PcgShoreApproachPlanner.PathData path,string folder){
            var style=shore.shelves;if(!style)return;
            style.Validate();if(path==null||path.points==null||path.points.Length<2)throw new InvalidOperationException("矿华阶沿需要已选泉眼的干岸步道。");
            var selected=new List<PcgThermalShoreBuilder.Vent>{vents.Single(v=>v.cell==path.vent)};
            while(selected.Count<Mathf.Min(vents.Length,style.maximumSites)){
                var next=vents.Where(v=>!selected.Contains(v)).OrderByDescending(v=>selected.Min(s=>(v.position-s.position).sqrMagnitude)).ThenBy(v=>v.cell).First();selected.Add(next);
            }
            var b=new JourneyArtGeometry.Builder();float maxR=0,maxH=0;
            foreach(var v in selected){
                var rng=new System.Random(v.cell);float R=shore.depositRadius*style.radiusFraction;
                // Open the broken side toward the existing footpath at its destination.
                var delta=path.points.Last()-v.position;
                float yaw=v.cell==path.vent?Mathf.Atan2(delta.z,delta.x):(float)rng.NextDouble()*6.2832f;
                float height=style.crestHeight*(v.cell==path.vent?1f:.60f+.30f*(float)rng.NextDouble());
                float twist=(float)rng.NextDouble()*.7f; const int count=13;
                // A low, interrupted sinter lip. The terraces follow one asymmetric spine,
                // not stacked closed rings. The opening exposes the previously baked fissure.
                var prev=new Vector3[6];
                for(int i=0;i<=count;i++){
                    float t=i/(float)count,a=1.18f+t*3.68f;
                    float crest=Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.65f)*(.76f+.12f*Mathf.Sin(2*a+twist)+.12f*Mathf.Sin(3*a+1));
                    float warp=.89f+.07f*Mathf.Sin(3*a+twist)+.035f*Mathf.Cos(5*a);
                    Vector3 P(float radius,float lift){
                        float u=R*(Mathf.Cos(a)*radius*warp*.69f-.11f*radius),w=R*Mathf.Sin(a)*radius*warp*.77f;
                        float x=v.position.x+u*Mathf.Cos(yaw)-w*Mathf.Sin(yaw),z=v.position.z+u*Mathf.Sin(yaw)+w*Mathf.Cos(yaw);
                        float rad=Mathf.Sqrt(u*u+w*w);if(rad>shore.depositRadius||!surface.TrySample(x,z,out float y))throw new InvalidDataException("阶沿超出已有泉口或共享地表。");
                        maxR=Mathf.Max(maxR,rad);maxH=Mathf.Max(maxH,lift);return new Vector3(x,y+lift,z);
                    }
                    float notch=Mathf.Clamp01(Mathf.Abs(t-.66f)*8f);float h=height*.77f*crest*Mathf.Lerp(.05f,1f,notch)*Mathf.Lerp(.45f,1.25f,t);var cur=new[]{P(.98f,.018f),P(.81f,.032f+h*.32f),P(.71f,.033f+h*.32f),
                        P(.67f,.040f+h*.76f),P(.56f,.043f+h*.77f),P(.28f+.13f*t,.039f)};
                    if(i>0&&i!=9)for(int j=0;j<5;j++){
                        Color color=j==4?style.damp:(j==1||j==3?style.rim:style.lamina);
                        color=Color.Lerp(color,style.damp,.09f*(.5f+.5f*Mathf.Sin(i*1.6f+twist)));
                        b.Triangle(prev[j],cur[j+1],cur[j],color);b.Triangle(prev[j],prev[j+1],cur[j+1],color);
                    }
                    // Close only the small radial end faces; neither crosses the gap.
                    if(i==0||i==8||i==9||i==count)for(int j=1;j<5;j++){if(i==0||i==9)b.Triangle(cur[0],cur[j+1],cur[j],style.lamina);else b.Triangle(cur[0],cur[j],cur[j+1],style.lamina);}
                    prev=cur;
                }
            }
            var mesh=b.Mesh("SpringSinterLedges");AssetDatabase.CreateAsset(mesh,folder+"/Sinter.asset");
            var go=new GameObject(Name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=shore.groundMaterial;
            File.WriteAllText(folder+"/sinter.json",JsonUtility.ToJson(new Receipt{cells=selected.Select(v=>v.cell).ToArray(),vertices=mesh.vertexCount,maximumRadialExtent=maxR,maximumLift=maxH},true));
        }
    }
}
