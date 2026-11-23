using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class FishTradeArt
    {
        const string Folder=RegionAtlasScene.Art+"/FishTrade";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasFishTradeProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasFishTradeProfile>();AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            var paint=Paint("盐蚀蓝漆",new Color(.20f,.36f,.40f));
            var canvas=Paint("旧赭红帆布",new Color(.48f,.24f,.16f));
            cfg.villageBuyer=Make(false,p,paint,canvas);cfg.townDepot=Make(true,p,paint,canvas);
            p.fishTrade=cfg;EditorUtility.SetDirty(cfg);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            BuildSavedSources();
        }
        public static void BuildSavedSources(){Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}}
        public static void PreviewOnLatest(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var file=Path.Combine(Path.GetDirectoryName(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt")),"Atlas.json");
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(file));
            foreach(var s in plan.sites){s.fishTradeRole=null;s.tradePartnerId=null;s.fishHaulCells=null;}
            AtlasFishTrade.Populate(plan,p);
            AtlasSettlementExpansion.Populate(plan,p,true);
            Debug.Log("FISH_TRADE_PREVIEW "+string.Join(", ",plan.sites.Where(s=>!string.IsNullOrEmpty(s.fishTradeRole)).Select(s=>s.id+":"+s.fishTradeRole)));
        }
        static Material Paint(string id,Color color){
            string path=Folder+"/"+id+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);
                m.SetFloat("_Smoothness",.16f);AssetDatabase.CreateAsset(m,path);}return m;
        }
        static GameObject Make(bool depot,RegionAtlasProfile p,Material blue,Material canvas){
            string name=depot?"沿轨鱼货集散台":"风雪收鱼秤棚";
            var root=new GameObject(name);var wood=p.landscape.timber;var steel=p.bridges.steel;var snow=p.landscape.snow;
            try{
                float w=depot?2.9f:1.85f, h=depot?1.85f:1.5f;
                float platform=depot?.30f:.12f;
                Box("枕木台面",0,platform*.5f,0,w,platform,1.38f,wood);
                foreach(int side in new[]{-1,1}){
                    float x=(w*.5f-.15f)*side;
                    Box("棚柱",x,h*.5f,.51f,.10f,h,.11f,wood);
                    Box("前棚柱",x,(h-.19f)*.5f,-.45f,.09f,h-.19f,.1f,wood);
                    Box("防风后板",x*.53f,h*.47f,.52f,w*.46f,h*.64f,.08f,blue);
                }
                Box("后横梁",0,h,.52f,w,.1f,.12f,wood);
                Box("斜顶",0,h-.055f,.03f,w+.12f,.1f,1.38f,depot?blue:canvas,-10);
                Box("背风雪片",-w*.13f,h+.03f,.27f,w*.66f,.045f,.72f,snow,-10);
                // Shallow open crates leave the contents unreadable at map scale.
                void Crate(float x,float floor,float z,float width){
                    Box("箱底",x,floor+.05f,z,width,.1f,.42f,wood);
                    foreach(int side in new[]{-1,1}){
                        Box("箱耳",x+side*(width*.5f-.035f),floor+.19f,z,.07f,.32f,.42f,wood);
                        foreach(float y in new[]{.14f,.28f})Box("箱板",x,floor+y,z+side*.18f,width,.085f,.06f,blue);
                    }
                }
                if(depot){
                    Crate(-.83f,platform,-.1f,.78f);Crate(-.83f,platform+.36f,-.1f,.78f);
                    Crate(.04f,platform,.07f,.74f);
                    Box("装车斜板",.87f,.17f,-.78f,.68f,.08f,.92f,wood,-19);
                    foreach(float z in new[]{-.64f,-.88f,-1.10f})Box("止滑条",.87f,.23f+(z+.78f)*.34f,z,.62f,.045f,.055f,steel,-19);
                    Box("吊架立柱",1.18f,1.26f,.2f,.12f,2.52f,.12f,wood);
                    Box("外伸吊梁",1.18f,2.47f,-.36f,.14f,.15f,1.26f,steel);
                    Box("吊绳",1.18f,1.85f,-.9f,.035f,1.16f,.035f,steel);
                    Box("空挂钩",1.12f,1.30f,-.90f,.16f,.05f,.05f,steel);
                }else{
                    Box("收鱼案",-.17f,.73f,0,1.36f,.11f,.55f,wood);
                    foreach(float x in new[]{-.71f,.38f})Box("案腿",x,.39f,0,.085f,.67f,.32f,wood);
                    Box("秤梁",.42f,1.24f,-.26f,.82f,.055f,.07f,steel);
                    Box("秤座",.45f,.99f,-.25f,.08f,.47f,.09f,steel);
                    Box("秤砣",.74f,1.13f,-.25f,.15f,.19f,.13f,steel);
                    Box("盘索",.11f,1.10f,-.25f,.035f,.26f,.035f,steel);
                    Box("秤盘",.11f,.97f,-.25f,.34f,.05f,.31f,blue);
                    Crate(-.53f,platform,-.48f,.57f);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");
                void Box(string label,float x,float y,float z,float sx,float sy,float sz,Material mat,float pitch=0){
                    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(g.GetComponent<Collider>());
                    g.name=label;g.transform.SetParent(root.transform,false);g.transform.localPosition=new Vector3(x,y,z);
                    g.transform.localScale=new Vector3(sx,sy,sz);g.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    g.GetComponent<MeshRenderer>().sharedMaterial=mat;
                }
            }finally{Object.DestroyImmediate(root);}
        }
    }
}
