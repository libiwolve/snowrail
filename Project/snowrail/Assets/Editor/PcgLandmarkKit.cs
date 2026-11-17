using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgLandmarkKit
    {
        public const string Folder="Assets/Art/P1Landmarks";
        public const string ProfilePath="Assets/Settings/LongJourneyP1/P1Landmarks.asset";
        public static PcgLandmarkProfile Ensure(Material material)
        {
            var existing=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(ProfilePath);
            if(existing){existing.Validate();return existing;}
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var profile=ScriptableObject.CreateInstance<PcgLandmarkProfile>();profile.name="P1Landmarks";
            string[] ids={"route-marker","fallen-line","relay-remains"};
            profile.landmarks=new PcgLandmarkRequest[3];
            for(int i=0;i<3;i++)
            {
                var builder=new JourneyArtGeometry.Builder();Build(builder,i);
                string name=ids[i];var mesh=builder.Mesh(name);
                AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");
                var root=new GameObject(name);root.AddComponent<MeshFilter>().sharedMesh=mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial=material;
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");
                Object.DestroyImmediate(root);
                profile.landmarks[i]=new PcgLandmarkRequest{id="p1-"+name,prefab=prefab,routeFraction=new[]{.19f,.46f,.78f}[i],
                    leftSide=i!=1,preferredOffset=new[]{12f,28f,20f}[i]};
            }
            AssetDatabase.CreateAsset(profile,ProfilePath);AssetDatabase.SaveAssets();profile.Validate();return profile;
        }
        static readonly Color iron=new Color(.22f,.27f,.28f),rust=new Color(.42f,.25f,.16f),
            concrete=new Color(.44f,.49f,.48f),snow=new Color(.82f,.88f,.88f),paint=new Color(.61f,.51f,.25f);
        static void Build(JourneyArtGeometry.Builder b,int kind)
        {
            if(kind==0)
            {
                Box(b,new Vector3(0,-.3f,0),new Vector3(.8f,.6f,.8f),concrete);
                b.Beam(Vector3.zero,new Vector3(.12f,3.5f,0),.1f,iron);
                Box(b,new Vector3(.1f,2.7f,0),new Vector3(2,.48f,.13f),paint);
                Box(b,new Vector3(.1f,2.97f,0),new Vector3(2.05f,.08f,.2f),snow);
                Box(b,new Vector3(-.4f,1.8f,.04f),new Vector3(.7f,.3f,.11f),rust);
            }
            else if(kind==1)
            {
                Box(b,new Vector3(-2,-.3f,0),new Vector3(1.7f,.6f,1.7f),concrete);
                for(int side=-1;side<=1;side+=2)
                {
                    b.Beam(new Vector3(-2,0,side*.6f),new Vector3(-1.7f,5.4f,side*.2f),.11f,iron);
                    b.Beam(new Vector3(0,.2f,side*.5f),new Vector3(5,1.1f,side*.2f),.1f,rust);
                    for(int level=0;level<4;level++)b.Beam(new Vector3(-2+level*.06f,level*1.2f,side*.6f),new Vector3(-2+(level+1)*.06f,(level+1)*1.2f,-side*.5f),.055f,iron);
                }
                b.Beam(new Vector3(-3.5f,4.7f,0),new Vector3(-.5f,4.7f,0),.09f,rust);
                for(int i=0;i<4;i++)b.Beam(new Vector3(i*1.25f,.2f+i*.2f,-.5f),new Vector3((i+1)*1.25f,.4f+i*.2f,.5f),.07f,rust);
            }
            else
            {
                Box(b,new Vector3(0,-.3f,0),new Vector3(4.8f,.6f,3.8f),concrete);
                Box(b,new Vector3(-1.9f,.85f,0),new Vector3(.35f,1.7f,3.1f),concrete);
                Box(b,new Vector3(0,1.15f,1.5f),new Vector3(4.1f,2.3f,.3f),concrete);
                Box(b,new Vector3(.8f,.4f,-1.4f),new Vector3(2.4f,.8f,.3f),concrete);
                Box(b,new Vector3(-.8f,.7f,.3f),new Vector3(.8f,1.4f,.7f),iron);
                b.Beam(new Vector3(1.6f,0,1),new Vector3(1.8f,6.6f,1),.12f,rust);
                b.Beam(new Vector3(.6f,5.8f,1),new Vector3(2.5f,5.8f,1),.08f,iron);
                Box(b,new Vector3(0,2.34f,1.5f),new Vector3(4.2f,.12f,.42f),snow);
                Box(b,new Vector3(-1.9f,1.74f,0),new Vector3(.43f,.12f,3.2f),snow);
            }
        }
        static void Box(JourneyArtGeometry.Builder b,Vector3 c,Vector3 size,Color color)
        {
            var e=size*.5f;var v=new Vector3[8];
            for(int i=0;i<8;i++)v[i]=c+new Vector3((i&1)==0?-e.x:e.x,(i&2)==0?-e.y:e.y,(i&4)==0?-e.z:e.z);
            int[] faces={0,4,6,2,1,3,7,5,0,1,5,4,2,6,7,3,0,2,3,1,4,5,7,6};
            for(int i=0;i<faces.Length;i+=4){b.Triangle(v[faces[i]],v[faces[i+1]],v[faces[i+2]],color);b.Triangle(v[faces[i]],v[faces[i+2]],v[faces[i+3]],color);}
        }
    }
}
