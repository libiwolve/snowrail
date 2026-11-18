using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class SettlementArtAssets
    {
        public const string Folder=RegionAtlasScene.Art+"/SettlementArt";
        const string Houses="Assets/Art/TerraceTown9445/Modules/";
        const string City="Assets/Art/WinterCityVariedV03/Modules/";
        public static void Install(RegionAtlasProfile profile)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var settings=AssetDatabase.LoadAssetAtPath<AtlasSettlementArtProfile>(Folder+"/Settings.asset");
            if(!settings){
                var fish=Production(profile,true);var timber=Production(profile,false);
                settings=ScriptableObject.CreateInstance<AtlasSettlementArtProfile>();var rules=new List<AtlasSettlementArtRule>();
                foreach(string scale in new[]{"City","Town","Village","Dwelling"})foreach(string job in new[]{"coal","fishing","forestry","shelter"}){
                    var rule=new AtlasSettlementArtRule{scale=scale,livelihood=job,variants=new CompactSiteProfile[2]};rules.Add(rule);
                    for(int v=0;v<2;v++){
                        var site=ScriptableObject.CreateInstance<CompactSiteProfile>();site.radius=profile.Template(scale).radius;
                        site.identity=(job=="coal"?"矿业":job=="fishing"?"渔业":job=="forestry"?"林业":"荒野")+" · "+scale+" · "+(v+1);
                        var modules=new List<CompactSiteModule>();float mirror=v==0?1:-1;
                        string production=job=="coal"?"Assets/Art/WinterCoalMineExterior/煤矿竖井与提升架.prefab":job=="fishing"?AssetDatabase.GetAssetPath(fish):job=="forestry"?AssetDatabase.GetAssetPath(timber):Houses+"FirewoodShelter.prefab";
                        if(scale=="City"){
                            Add(City+(v==0?"8层寒地住宅":"4层寒地住宅")+".prefab",-3,1.5f,4,8,0);
                            Add(City+(v==0?"4层寒地住宅":"8层寒地住宅")+".prefab",2,3,3.6f,6,60);
                            Add(City+"3层寒地住宅.prefab",3,-1.8f,3,4,-60);
                            Add(production,-2,-3.8f,4.8f,4.8f,0);
                            Add(City+"集中供热厂.prefab",0,0,1.8f,2.8f,0);
                            if(job=="fishing")Add("Assets/Art/WinterHumanTraces/废弃小捕捞船.prefab",3,-5,2.5f,1.5f,60);
                            if(job=="coal")Add("Assets/Art/WinterCoalMineExterior/露天煤棚与矿车.prefab",-5,-.8f,2,1.3f,0);
                        }else if(scale=="Town"){
                            Add(Houses+(v==0?"dwelling8":"dwelling6")+".prefab",-2,1.8f,3.2f,3.6f,0);
                            Add(Houses+"dwelling3.prefab",2,2,2.7f,3,60);
                            Add(production,.3f,-2.3f,4.3f,3.6f,0);
                            Add("Assets/Art/WinterTimberBoiler/中央六边锅炉.prefab",-3,-1.2f,1.3f,2,0);
                        }else if(scale=="Village"){
                            Add(Houses+"dwelling3.prefab",-2,1,2.4f,2.8f,0);
                            Add(Houses+"dwelling2.prefab",1,1.4f,2,2.4f,60);
                            Add(production,0,-2.3f,3.2f,3.2f,0);
                        }else{
                            Add(Houses+(v==0?"dwelling2":"dwelling1")+".prefab",-.9f,.6f,1.9f,2.4f,0);
                            Add(production,1,-.9f,1.7f,2.3f,0);
                        }
                        site.modules=modules.ToArray();AssetDatabase.CreateAsset(site,Folder+"/"+scale+"-"+job+"-"+v+".asset");rule.variants[v]=site;
                        void Add(string path,float x,float z,float width,float height,float yaw){modules.Add(Fit(path,new Vector3(x*mirror,0,z),width,height,yaw*mirror));}
                    }
                }
                settings.rules=rules.ToArray();AssetDatabase.CreateAsset(settings,Folder+"/Settings.asset");
            }
            profile.settlementArt=settings;EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
        }
        static CompactSiteModule Fit(string path,Vector3 center,float width,float height,float yaw)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("缺少聚落代表模型："+path);
            var b=Bounds(prefab);float scale=Mathf.Min(width/Mathf.Max(b.size.x,b.size.z),height/b.size.y);
            var rotation=Quaternion.Euler(0,yaw,0);
            return new CompactSiteModule{prefab=prefab,scale=scale,yaw=yaw,offset=center-rotation*new Vector3(b.center.x,b.min.y,b.center.z)*scale};
        }
        public static Bounds Bounds(GameObject prefab)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>()){
                var b=filter.sharedMesh.bounds;var matrix=prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++){
                    var corner=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if(first){bounds=new Bounds(corner,Vector3.zero);first=false;}else bounds.Encapsulate(corner);
                }
            }
            if(first||bounds.size.y<=0)throw new InvalidOperationException("聚落模型没有有效几何："+prefab.name);return bounds;
        }
        static GameObject Production(RegionAtlasProfile p,bool fishing)
        {
            string key=fishing?"FishRacksAndSmokehouse":"TimberSawYard";var root=new GameObject(key);
            var wood=new AtlasMesh();var metal=new AtlasMesh();var snow=new AtlasMesh();var catchMesh=new AtlasMesh();
            void Box(AtlasMesh mesh,float x,float y,float z,float sx,float sy,float sz,float angle=0)=>mesh.Box(new Vector3(x,y,z),new Vector3(sx,sy,sz),Quaternion.Euler(0,angle,0));
            if(fishing){
                foreach(float x in new[]{-1.8f,.6f})Box(wood,x,1.15f,0,.13f,2.3f,.13f);
                Box(wood,-.6f,2.15f,0,2.7f,.13f,.14f);
                for(int i=0;i<8;i++){float x=-1.65f+i*.3f;Box(metal,x,1.25f,.02f,.02f,1.6f,.025f);}
                for(int i=0;i<6;i++)Box(metal,-.6f,.55f+i*.28f,.02f,2.1f,.018f,.025f);
                for(int i=0;i<5;i++){float x=-1.45f+i*.4f;Box(catchMesh,x,1.75f,-.04f,.12f,.4f,.1f);catchMesh.Triangle(new Vector3(x,1.55f,-.10f),new Vector3(x-.1f,1.43f,-.10f),new Vector3(x+.1f,1.43f,-.10f));}
                Box(wood,1.65f,.6f,0,1.15f,1.2f,1.2f);Box(metal,1.95f,1.5f,.25f,.18f,.75f,.18f);
                Box(snow,1.65f,1.25f,0,1.35f,.1f,1.4f);Box(wood,-.8f,.22f,1,.9f,.44f,.65f);Box(snow,-.8f,.46f,1,.8f,.06f,.56f);
            }else{
                for(int row=0;row<3;row++)for(int i=0;i<4-row;i++)Box(wood,-1.5f+i*.3f+row*.15f,.15f+row*.26f,-.55f,.27f,.25f,2.2f);
                Box(snow,-1.05f,.82f,-.55f,.65f,.08f,1.95f);
                Box(wood,1,.62f,.2f,1.7f,.16f,1.1f);
                foreach(float x in new[]{.35f,1.65f})foreach(float z in new[]{-.2f,.6f})Box(wood,x,.3f,z,.12f,.6f,.12f);
                Box(wood,1,.78f,.2f,2,.15f,.3f);Box(metal,1,1.1f,.2f,.08f,.65f,.75f);
                Box(wood,.9f,.15f,-1.25f,1.6f,.3f,.5f);Box(snow,.9f,.34f,-1.25f,1.5f,.07f,.45f);
            }
            try{
                Save(wood,"Wood",p.landscape.timber);Save(metal,"Metal",p.landscape.railSteel);Save(snow,"Snow",p.landscape.snow);Save(catchMesh,"Catch",p.landscape.rock);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+key+".prefab");
                void Save(AtlasMesh mesh,string name,Material material){var go=mesh.Build(name,root.transform,material);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+key+"-"+name+".asset");UnityEngine.Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());}
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
