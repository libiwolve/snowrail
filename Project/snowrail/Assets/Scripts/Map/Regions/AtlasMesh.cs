using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Regions
{
    public sealed class AtlasMesh
    {
        readonly List<Vector3> v=new List<Vector3>();readonly List<int> t=new List<int>();
        public void Triangle(Vector3 a,Vector3 b,Vector3 c){int n=v.Count;v.Add(a);v.Add(b);v.Add(c);t.Add(n);t.Add(n+1);t.Add(n+2);}
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){Triangle(a,b,c);Triangle(a,c,d);}
        public void Box(Vector3 p,Vector3 size,Quaternion rotation)
        {
            var a=new Vector3[8];for(int i=0;i<8;i++)a[i]=p+rotation*Vector3.Scale(size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            Quad(a[0],a[4],a[6],a[2]);Quad(a[1],a[3],a[7],a[5]);Quad(a[0],a[1],a[5],a[4]);Quad(a[2],a[6],a[7],a[3]);Quad(a[0],a[2],a[3],a[1]);Quad(a[4],a[5],a[7],a[6]);
        }
        public GameObject Build(string name,Transform parent,Material material)
        {
            if(v.Count==0)return null;
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return Attach(name,parent,material,mesh);
        }
        public static GameObject Attach(string name,Transform parent,Material material,Mesh mesh)
        {var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;go.AddComponent<AtlasGeneratedMeshOwner>();return go;}
    }
}
