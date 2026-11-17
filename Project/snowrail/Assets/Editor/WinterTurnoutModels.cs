using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Seed editable prefabs once; normal generation consumes the saved art unchanged.
    internal static class WinterTurnoutModels
    {
        const string Folder="Assets/Art/WinterTurnoutScenery";
        const string Woods="Assets/Art/WinterGrainRailFurnitureV01/",Relics="Assets/Art/WinterSettledStations/WildernessRelics/";
        public static PcgTurnoutScenery Install()
        {
            const string path=Folder+"/Turnout.asset";
            var saved=AssetDatabase.LoadAssetAtPath<PcgTurnoutScenery>(path);if(saved)return saved;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Material Mat(string name){var m=AssetDatabase.LoadAssetAtPath<Material>(name+".mat");if(!m)throw new FileNotFoundException(name);return m;}
            var steel=Mat(Woods+"旧桥钢");var wood=Mat(Woods+"车挡枕木");var snow=Mat(Woods+"梁顶薄雪");
            var red=Mat(Woods+"退色红标");var yellow=Mat(Relics+"旧赭黄漆");var dark=Mat(Relics+"暗缝");
            var disk=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/PressedPlate.asset");
            if(!disk){disk=Plate();AssetDatabase.CreateAsset(disk,Folder+"/PressedPlate.asset");}
            GameObject Build(string name,bool board){
                string file=Folder+"/"+name+".prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(file);if(existing)return existing;
                var root=new GameObject(name);
                void Piece(string n,Vector3 at,Vector3 scale,Material m,float roll=0,bool round=false){
                    GameObject go;
                    if(round){go=new GameObject(n);go.AddComponent<MeshFilter>().sharedMesh=disk;go.AddComponent<MeshRenderer>();}
                    else{go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;Object.DestroyImmediate(go.GetComponent<Collider>());}
                    go.transform.SetParent(root.transform,false);go.transform.localPosition=at;go.transform.localScale=scale;
                    go.transform.localRotation=Quaternion.Euler(0,0,roll);go.GetComponent<MeshRenderer>().sharedMaterial=m;
                }
                void Bar(string n,Vector3 a,Vector3 b,float w,float depth,Material m){
                    Vector3 d=b-a;Piece(n,(a+b)*.5f,new Vector3(w,d.magnitude,depth),m,-Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg);
                }
                try{
                    if(board){
                        Piece("下埋旧木柱",new Vector3(0,1,0),new Vector3(.14f,2.6f,.13f),wood);
                        Piece("钢抱箍",new Vector3(0,.60f,0),new Vector3(.16f,.13f,.16f),steel);
                        Piece("包边冲压牌",new Vector3(0,2.05f,.06f),new Vector3(.91f,1.03f,.085f),yellow,0,true);
                        Piece("深色搪瓷面",new Vector3(0,2.05f,.11f),new Vector3(.79f,.91f,.02f),dark,0,true);
                        Bar("分岔标杆",new Vector3(0,1.74f,.135f),new Vector3(0,2.04f,.135f),.085f,.018f,snow);
                        foreach(int s in new[]{-1,1})Bar("分岔笔画",new Vector3(0,2.02f,.136f),new Vector3(s*.25f,2.32f,.136f),.085f,.02f,snow);
                        Piece("顶沿残雪",new Vector3(-.012f,2.567f,.068f),new Vector3(.34f,.035f,.11f),snow);
                        foreach(int s in new[]{-1,1})Piece("铆钉",new Vector3(s*.275f,1.89f,.131f),new Vector3(.033f,.033f,.015f),steel,0,true);
                        Piece("背面横箍",new Vector3(0,2.19f,-.026f),new Vector3(.71f,.07f,.055f),steel);
                    }else{
                        foreach(int s in new[]{-1,1}){
                            Piece("埋地底枕",new Vector3(s*.22f,-.02f,0),new Vector3(.17f,.32f,.79f),wood);
                            Piece("枕木残雪",new Vector3(s*.22f,.148f,-.23f),new Vector3(.16f,.025f,.27f),snow);
                        }
                        Piece("铸铁机脚",new Vector3(0,.20f,0),new Vector3(.63f,.13f,.45f),steel);
                        Piece("转轴箱",new Vector3(0,.39f,0),new Vector3(.37f,.35f,.34f),dark);
                        Piece("圆轴盖",new Vector3(0,.48f,.18f),new Vector3(.25f,.25f,.08f),steel,0,true);
                        Bar("扳柄",new Vector3(0,.49f,.245f),new Vector3(-.46f,1.17f,.245f),.085f,.10f,steel);
                        Piece("铸铁配重",new Vector3(-.34f,.98f,.245f),new Vector3(.31f,.31f,.17f),red,0,true);
                        Bar("旧木握把",new Vector3(-.42f,1.13f,.245f),new Vector3(-.54f,1.32f,.245f),.10f,.11f,wood);
                        Piece("雪尺立柱",new Vector3(.245f,.83f,-.13f),new Vector3(.09f,1.35f,.09f),steel);
                        Piece("赭黄识别环",new Vector3(.245f,1.31f,-.13f),new Vector3(.10f,.19f,.10f),yellow);
                        Piece("雪尺帽",new Vector3(.245f,1.52f,-.13f),new Vector3(.14f,.04f,.14f),snow);
                    }
                    return PrefabUtility.SaveAsPrefabAsset(root,file);
                }finally{Object.DestroyImmediate(root);}
            }
            var profile=ScriptableObject.CreateInstance<PcgTurnoutScenery>();profile.warningBoard=Build("雪道分岔预告牌",true);profile.switchStand=Build("旧式手扳道岔机",false);
            if(!profile.warningBoard||!profile.switchStand)throw new IOException("道岔模型保存失败");
            AssetDatabase.CreateAsset(profile,path);AssetDatabase.SaveAssets();return profile;
        }

        // Octagonal pressed steel, axis +Z facing the approaching driver.
        static Mesh Plate(){
            var ring=new Vector3[8];for(int i=0;i<8;i++){float a=(22.5f+i*45)*Mathf.Deg2Rad;ring[i]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(.5f/Mathf.Cos(22.5f*Mathf.Deg2Rad));}
            var b=new JourneyArtGeometry.Builder();var f=Vector3.forward*.5f;
            for(int i=0;i<8;i++){var a=ring[i];var c=ring[(i+1)%8];b.Triangle(f,a+f,c+f,Color.white);b.Triangle(-f,c-f,a-f,Color.white);
                b.Triangle(a-f,c-f,c+f,Color.white);b.Triangle(a-f,c+f,a+f,Color.white);}
            return b.Mesh("八角冲压件");
        }
    }
}
