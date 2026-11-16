using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class FishingCityBoatArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/CityBoats";
        public const string Original="Assets/Art/WinterHumanTraces/废弃小捕捞船.prefab";
        public static void Install()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var old=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            var target=SettlementArtAssets.Bounds(old);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="City"&&r.livelihood=="fishing");
            for(int v=0;v<rule.variants.Length;v++){
                var combo=rule.variants[v];
                var module=combo.modules.Single(m=>m.prefab==old||AssetDatabase.GetAssetPath(m.prefab).StartsWith(Folder+"/",StringComparison.Ordinal));
                module.prefab=Make(p,target,v);EditorUtility.SetDirty(combo);
            }
            p.Validate();AssetDatabase.SaveAssets();
        }
        static GameObject Make(RegionAtlasProfile p,Bounds target,int variant)
        {
            string stem="旧捕捞船-"+variant;var root=new GameObject(stem);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var paint=new AtlasMesh();var snow=new AtlasMesh();
            try{
                var tilt=Quaternion.Euler(0,0,variant==0?-6:7);
                Vector3 P(float x,float y,float z)=>tilt*new Vector3(x,y,z);
                float[] z={-2.4f,-1.4f,-.3f,.9f,1.8f,2.5f};
                float[] w={.55f,.95f,1.05f,.95f,.65f,.02f};
                for(int i=0;i<5;i++)foreach(float side in new[]{-1f,1f}){
                    var a=P(side*w[i]*.45f,.12f,z[i]);var b=P(side*w[i+1]*.45f,.12f,z[i+1]);
                    var c=P(side*w[i+1],.84f,z[i+1]);var d=P(side*w[i],.84f,z[i]);
                    Double(wood,a,b,Vector3.Lerp(b,c,.48f),Vector3.Lerp(a,d,.48f));
                    bool broken=side==(variant==0?1:-1)&&i==2;
                    if(!broken){Double(paint,Vector3.Lerp(a,d,.48f),Vector3.Lerp(b,c,.48f),c,d);Beam(wood,d,c,.085f);}
                    else {Beam(wood,d,Vector3.Lerp(d,c,.22f),.09f);Beam(wood,Vector3.Lerp(d,c,.84f),c,.075f);}
                    if(i>0){Beam(wood,P(0,.13f,z[i]),P(side*w[i]*.7f,.3f,z[i]),.075f);Beam(wood,P(side*w[i]*.7f,.3f,z[i]),P(side*w[i],.84f,z[i]),.075f);}
                    if(!broken&&i%2==0)Beam(snow,d+Vector3.up*.05f,Vector3.Lerp(d,c,.67f)+Vector3.up*.05f,.070f);
                }
                Double(wood,P(-.55f,.84f,-2.4f),P(.55f,.84f,-2.4f),P(.25f,.12f,-2.4f),P(-.25f,.12f,-2.4f));
                for(int i=0;i<4;i++)wood.Box(P(-.42f+i*.28f,.16f,-.2f),new Vector3(.23f,.07f,i==2?2.5f:3.7f),tilt);
                Beam(wood,P(0,.08f,-2.4f),P(0,.08f,2.5f),.12f);
                // Roofless wheelhouse: empty openings and unequal posts expose the damage.
                foreach(float x in new[]{-.5f,.5f})foreach(float depth in new[]{-2.05f,-.9f})
                    Beam(wood,P(x,.3f,depth),P(x,depth< -1?1.7f:1.4f,depth),.10f);
                foreach(float x in new[]{-.5f,.5f}){
                    wood.Box(P(x,.63f,-1.47f),new Vector3(.08f,.54f,1.15f),tilt);
                    Beam(wood,P(x,1.05f,-2.05f),P(x,1.05f,-.9f),.075f);
                }
                Beam(wood,P(-.5f,1.4f,-.9f),P(.5f,1.4f,-.9f),.08f);
                wood.Box(P(-.2f,1.72f,-1.65f),new Vector3(.64f,.07f,.75f),tilt);
                snow.Box(P(-.24f,1.77f,-1.68f),new Vector3(.52f,.045f,.62f),tilt);
                Beam(iron,P(-.6f,.3f,.1f),P(-.6f,1.6f,.1f),.075f);
                Beam(iron,P(-.6f,1.6f,.1f),P(.65f,1.2f,.85f),.07f);
                Beam(iron,P(.65f,1.2f,.85f),P(.68f,.4f,.86f),.024f);
                for(int i=0;i<4;i++){
                    Beam(iron,P(.78f,.75f,.15f+i*.24f),P(.90f,.27f,.22f+i*.24f),.018f);
                    Beam(iron,P(.78f+i*.04f,.75f-i*.16f,.15f),P(.78f+i*.04f,.75f-i*.16f,.87f),.018f);
                }
                snow.Box(P(.15f,.24f,.45f),new Vector3(.55f,.08f,1.1f),tilt);
                wood.Box(P(-.12f,.31f,.75f),new Vector3(.14f,.065f,1.5f),tilt*Quaternion.Euler(0,28,0));
                wood.Build("破舷与空舱肋骨",root.transform,p.landscape.timber);
                iron.Build("旧吊杆与垂网",root.transform,p.bridges.steel);
                paint.Build("剥落蓝船壳",root.transform,AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/HumanTraces/StrandedBoats/FadedHull.mat"));
                snow.Build("舱内残雪",root.transform,p.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);
                // Match the previous local envelope so existing offsets, foundation and clearance stay valid.
                var scale=new Vector3(target.size.x/from.size.x,target.size.y/from.size.y,target.size.z/from.size.z);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>target.min+Vector3.Scale(v-from.min,scale)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    string path=Folder+"/"+stem+"-"+f.name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(saved){saved.Clear();saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;saved.normals=mesh.normals;saved.bounds=mesh.bounds;Object.DestroyImmediate(mesh);f.sharedMesh=saved;EditorUtility.SetDirty(saved);}
                    else AssetDatabase.CreateAsset(mesh,path);
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                var result=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+stem+".prefab");
                var bounds=SettlementArtAssets.Bounds(result);
                if(Vector3.Distance(bounds.min,target.min)>.001f||Vector3.Distance(bounds.max,target.max)>.001f)throw new InvalidDataException("旧渔船超出原占地。");
                return result;
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));
        static void Double(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){m.Quad(a,b,c,d);m.Quad(d,c,b,a);}
    }
}
