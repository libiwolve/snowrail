using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
internal sealed class WinterTownRoofArt {
    readonly Transform frame; readonly MeshFilter[] faces; readonly Material iron,wood,accent,snow,light;
    float floor,span;
    static readonly Vector3 up=Vector3.up;
    internal WinterTownRoofArt(GameObject town,string anchor,string name,Material[] materials){
        var host=town.GetComponentsInChildren<Transform>(true).Single(t=>t.name==anchor);
        faces=host.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh&&f.GetComponent<Renderer>()&&f.GetComponent<Renderer>().enabled).ToArray();
        var go=new GameObject(name);frame=go.transform;frame.SetParent(town.transform,false);
        frame.rotation=Quaternion.Euler(0,host.eulerAngles.y,0);frame.position=host.position;
        var verts=faces.SelectMany(m=>m.sharedMesh.vertices.Select(v=>frame.InverseTransformPoint(m.transform.TransformPoint(v)))).ToArray();
        var b=new Bounds(verts[0],Vector3.zero);foreach(var v in verts)b.Encapsulate(v);
        var centre=frame.TransformPoint(new Vector3(b.center.x,0,b.center.z));frame.position=centre;
        span=Mathf.Min(.52f,Mathf.Min(b.size.x,b.size.z)*.24f);
        if(span<.12f)throw new Exception("建筑实有屋面太窄: "+anchor);
        iron=materials[0];wood=materials[1];accent=materials[2];snow=materials[3];light=materials[4];
    }
    float Roof(float x,float z){
        float top=float.NegativeInfinity;
        foreach(var mf in faces){var mesh=mf.sharedMesh;var verts=mesh.vertices.Select(v=>frame.InverseTransformPoint(mf.transform.TransformPoint(v))).ToArray();var tri=mesh.triangles;
            for(int k=0;k<tri.Length;k+=3){var a=verts[tri[k]];var b=verts[tri[k+1]];var c=verts[tri[k+2]];
                float dx1=b.x-a.x,dz1=b.z-a.z,dx2=c.x-a.x,dz2=c.z-a.z,det=dx1*dz2-dx2*dz1;if(Mathf.Abs(det)<1e-8f)continue;
                float u=((x-a.x)*dz2-(z-a.z)*dx2)/det,v=(dx1*(z-a.z)-dz1*(x-a.x))/det;
                if(u>=-.001f&&v>=-.001f&&u+v<=1.001f)top=Mathf.Max(top,a.y+u*(b.y-a.y)+v*(c.y-a.y));}}
        if(float.IsNegativeInfinity(top))throw new Exception("屋顶挂点落空:"+frame.name);return top;
    }
    GameObject Shape(string name,PrimitiveType type,Vector3 p,Vector3 size,Material mat){
        var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(frame,false);g.transform.localPosition=p;g.transform.localScale=size;
        Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<MeshRenderer>().sharedMaterial=mat;return g;
    }
    void Box(string n,float x,float y,float z,float a,float b,float c,Material m){Shape(n,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(a,b,c),m);}
    void Bar(string n,Vector3 a,Vector3 b,float w, Material m){
        var g=Shape(n,PrimitiveType.Cube,(a+b)*.5f,new Vector3(w,(b-a).magnitude,w),m);g.transform.localRotation=Quaternion.FromToRotation(up,b-a);
    }
    void Drum(string n,float x,float y,float z,float diameter,float height,Material m){
        Shape(n,PrimitiveType.Cylinder,new Vector3(x,y,z),new Vector3(diameter,height*.5f,diameter),m);}
    void Supports(float rise,Material m){
        float s=span;var feet=new[]{new Vector3(-s,0,-s),new Vector3(s,0,-s),new Vector3(s,0,s),new Vector3(-s,0,s)};
        for(int i=0;i<4;i++){feet[i].y=Roof(feet[i].x,feet[i].z);};floor=feet.Max(v=>v.y)+rise;
        for(int i=0;i<4;i++){var p=feet[i];var q=feet[(i+1)%4];var cap=new Vector3(p.x,floor,p.z);
            Bar("承重脚",p-up*.04f,cap,.09f,m);Bar("斜撑",p+up*.08f,new Vector3(q.x,floor,q.z),.065f,m);}
        Box("承台",0,floor,0,2.4f*s,.13f,2.4f*s,m);
    }
    internal void WaterTower(){
        Supports(.9f,wood);float h=1.1f,d=span*2.8f;
        Drum("货站储水箱",0,floor+h*.5f+.08f,0,d,h,accent);
        foreach(float y in new[]{.16f,.72f,1.13f})Drum("铸铁箍",0,floor+y,0,d+.055f,.055f,iron);
        Drum("积雪顶盖",0,floor+1.23f,0,d+.14f,.15f,snow);
        for(int i=0;i<6;i++)Bar("检修梯踏",new Vector3(-.17f,floor+.17f+i*.17f,-d*.52f),new Vector3(.17f,floor+.17f+i*.17f,-d*.52f),.04f,iron);
    }
    internal void Boiler(){
        float s=span*.64f;
        for(int i=0;i<2;i++){float x=i==0?-s:s,y=Roof(x,0),h=i==0?2.8f:2f,d=i==0?.36f:.28f;
            Drum("锅炉烟囱",x,y+h*.5f-.03f,0,d,h,iron);
            foreach(float j in new[]{.62f,.81f})Drum("耐热砖环",x,y+h*j,0,d+.025f,.18f,accent);
            Drum("烟囱帽",x,y+h-.05f,0,d+.09f,.115f,iron);}
    }
    internal void Beacon(){
        Supports(.22f,iron);float h=4f,s=span;
        for(int k=0;k<4;k++){float a=k*Mathf.PI/2+.7854f,b=a+Mathf.PI/2;
            Vector3 Pt(float angle,float height){float r=Mathf.Lerp(s*1.22f,.12f,height/h);return new Vector3(r*Mathf.Cos(angle),floor+height,r*Mathf.Sin(angle));}
            Bar("塔腿",Pt(a,0),Pt(a,h),.09f,iron);
            for(int j=0;j<4;j++){float y=j*h/4;Bar("三角腹杆",Pt(a,y),Pt(b,y+h/4),.052f,iron);Bar("横撑",Pt(a,y),Pt(b,y),.055f,accent);}
        }
        Drum("信标底座",0,floor+h,0,.45f,.15f,iron);Drum("琥珀信标",0,floor+h+.23f,0,.32f,.33f,light);
        Drum("防雪帽",0,floor+h+.45f,0,.48f,.11f,snow);Bar("短天线",new Vector3(0,floor+h+.5f,0),new Vector3(0,floor+h+1.1f,0),.045f,iron);
    }
    internal void Receivers(){
        Supports(.22f,iron);Bar("馈线杆",new Vector3(0,floor,0),new Vector3(0,floor+1.55f,0),.12f,iron);
        Bar("接收主梁",new Vector3(-1.05f,floor+1.35f,0),new Vector3(1.05f,floor+1.35f,0),.07f,accent);
        for(int i=-3;i<=3;i++){float x=i*.30f,l=.25f+(3-i)*.06f;Bar("收讯横振子",new Vector3(x,floor+1.35f,-l),new Vector3(x,floor+1.35f,l),.045f,iron);}
    }
}
}
