using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Optional sparse scenery. Generates no events, tasks, stations or authoritative site records.</summary>
    public static class JourneyArtDressing
    {
        public static Mesh Rocks(JourneyArtProfile p,float x,float z,int id)
        {
            if(!p.dressing)return null;
            var b=new JourneyArtGeometry.Builder();var random=new System.Random(p.seed+id*233+3127);int count=0;
            for(float dx=9;dx<p.chunkSize;dx+=p.dressing.rockSpacing)
            for(float dz=9;dz<p.chunkSize;dz+=p.dressing.rockSpacing)
            {
                if(random.NextDouble()>p.dressing.rockProbability)continue;
                float px=x+dx+(float)random.NextDouble()*8,pz=z+dz+(float)random.NextDouble()*8;
                if(!p.dressing.IsClear(new Vector2(px,pz),16))continue;
                if(Vector2.Distance(new Vector2(px,pz),p.surveyAnchors[0])<35||Vector2.Distance(new Vector2(px,pz),p.surveyAnchors[p.surveyAnchors.Length-1])<35)continue;
                float size=Mathf.Lerp(p.dressing.rockSize.x,p.dressing.rockSize.y,(float)random.NextDouble());
                Rock(b,new Vector3(px,p.SurfaceHeight(px,pz)-.15f,pz),size,(float)random.NextDouble()*6.28f);count++;
            }
            return count==0?null:b.Mesh("Rocks"+id.ToString("D3"));
        }

        static void Rock(JourneyArtGeometry.Builder b,Vector3 position,float size,float angle)
        {
            var top=position+new Vector3(size*.15f,size*.75f,0);
            var snow=new Color(.76f,.83f,.84f);var stone=new Color(.32f,.38f,.40f);
            for(int i=0;i<5;i++)
            {
                float a=angle+i*Mathf.PI*2/5,c=angle+(i+1)*Mathf.PI*2/5;
                var u=new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size*.7f);
                var v=new Vector3(Mathf.Cos(c)*size,0,Mathf.Sin(c)*size*.7f);
                var p0=position+u;var p1=position+v;
                var q0=position+u*.65f+Vector3.up*size*.45f;var q1=position+v*.65f+Vector3.up*size*.45f;
                b.Triangle(p0,q1,p1,stone);b.Triangle(p0,q0,q1,stone);b.Triangle(q0,top,q1,snow);
            }
        }

        public static void Landmarks(JourneyArtProfile profile,Material material,Transform parent,string folder)
        {
            if(!profile.dressing||profile.dressing.landmarks==null)return;
            foreach(var entry in profile.dressing.landmarks)
            {
                var go=new GameObject(entry.displayName+" ["+entry.id+"]");go.transform.SetParent(parent,false);
                go.transform.position=new Vector3(entry.position.x,profile.SurfaceHeight(entry.position.x,entry.position.y),entry.position.y);
                go.transform.rotation=Quaternion.Euler(0,entry.yaw,0);
                var b=new JourneyArtGeometry.Builder();var iron=new Color(.28f,.29f,.27f);var rust=new Color(.45f,.29f,.20f);
                if(entry.kind==JourneyLandmarkKind.SignalMast)Mast(b,Vector3.zero,13,iron,rust);
                else if(entry.kind==JourneyLandmarkKind.BrokenPylons)
                {
                    Mast(b,new Vector3(-12,0,0),11,iron,rust);
                    // A fallen mast lies where it collapsed; no functioning power line is implied.
                    b.Beam(new Vector3(3,1,0),new Vector3(17,.3f,7),.2f,rust);
                    b.Beam(new Vector3(3,1,1),new Vector3(17,.3f,8),.2f,iron);
                    for(int i=0;i<5;i++)b.Beam(new Vector3(3+i*2.8f,1, i*1.4f),new Vector3(5+i*2.8f,.7f,2+i*1.4f),.09f,iron);
                }
                else
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/TerraceTown9445/Modules/workshop.prefab");
                    if(!prefab)throw new InvalidOperationException("Missing workshop module for abandoned shelter");
                    var shelter=(GameObject)PrefabUtility.InstantiatePrefab(prefab);shelter.transform.SetParent(go.transform,false);
                    var bounds=shelter.GetComponentsInChildren<Renderer>()[0].bounds;
                    foreach(var renderer in shelter.GetComponentsInChildren<Renderer>())bounds.Encapsulate(renderer.bounds);
                    shelter.transform.position+=go.transform.position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                    Mast(b,new Vector3(7,0,0),7,iron,rust);
                }
                var mesh=b.Mesh("Landmark_"+entry.id);AssetDatabase.CreateAsset(mesh,folder+"/"+mesh.name+".asset");
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
        }

        static void Mast(JourneyArtGeometry.Builder b,Vector3 origin,float height,Color iron,Color rust)
        {
            for(int side=0;side<3;side++)
            {
                float a=side*Mathf.PI*2/3,next=(side+1)*Mathf.PI*2/3;
                Vector3 foot=origin+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*1.3f;
                Vector3 other=origin+new Vector3(Mathf.Cos(next),0,Mathf.Sin(next))*1.3f;
                Vector3 top=origin+Vector3.up*height;
                b.Beam(foot,top,.13f,iron);
                for(int level=0;level<4;level++)b.Beam(Vector3.Lerp(foot,top,level*.22f),Vector3.Lerp(other,top,(level+1)*.22f),.07f,rust);
            }
            b.Beam(origin+new Vector3(-2,height*.8f,0),origin+new Vector3(2,height*.8f,0),.12f,iron);
            b.Beam(origin+new Vector3(-1.5f,height*.94f,0),origin+new Vector3(1.5f,height*.94f,0),.10f,rust);
        }
    }
}
