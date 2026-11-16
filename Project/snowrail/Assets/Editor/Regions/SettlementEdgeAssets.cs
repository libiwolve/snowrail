using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class SettlementEdgeAssets
    {
        const string Folder=RegionAtlasScene.Art+"/SettlementEdges";
        public static void Install(RegionAtlasProfile p)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSettlementEdgeProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasSettlementEdgeProfile>();cfg.fragments=new GameObject[4];
                for(int i=0;i<4;i++)cfg.fragments[i]=Fragment(p,i);
                AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            p.settlementEdges=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }
        static GameObject Fragment(RegionAtlasProfile p,int kind)
        {
            string key=new[]{"BrokenFence","BuriedWall","AbandonedCrates","FallenGate"}[kind];
            var root=new GameObject(key);var wood=new AtlasMesh();var stone=new AtlasMesh();var snow=new AtlasMesh();var iron=new AtlasMesh();
            void Box(AtlasMesh mesh,Vector3 center,Vector3 size,float tilt=0)=>mesh.Box(center,size,Quaternion.Euler(0,0,tilt));
            if(kind==0){
                Box(wood,new Vector3(-.6f,.45f,0),new Vector3(.1f,.9f,.12f));
                Box(wood,new Vector3(.45f,.33f,0),new Vector3(.1f,.66f,.12f),-12);
                Box(wood,new Vector3(-.22f,.56f,0),new Vector3(.8f,.1f,.08f),5);
                Box(wood,new Vector3(.25f,.2f,.15f),new Vector3(.7f,.09f,.08f),-25);
                Box(snow,new Vector3(-.25f,.64f,0),new Vector3(.65f,.07f,.12f),5);
                Box(wood,new Vector3(-.1f,.06f,.32f),new Vector3(.85f,.08f,.1f),0);
            }else if(kind==1){
                Box(stone,new Vector3(0,.12f,0),new Vector3(1.4f,.24f,.34f));
                Box(stone,new Vector3(-.38f,.34f,0),new Vector3(.58f,.21f,.34f));
                Box(stone,new Vector3(-.53f,.54f,0),new Vector3(.3f,.19f,.33f));
                Box(snow,new Vector3(-.36f,.47f,-.02f),new Vector3(.65f,.06f,.4f));
                Box(snow,new Vector3(.25f,.27f,0),new Vector3(.75f,.07f,.4f));
                Box(stone,new Vector3(.45f,.07f,.36f),new Vector3(.28f,.14f,.23f));
            }else if(kind==2){
                Box(wood,new Vector3(-.32f,.21f,0),new Vector3(.52f,.42f,.55f));
                Box(wood,new Vector3(.33f,.14f,.12f),new Vector3(.5f,.28f,.46f));
                Box(snow,new Vector3(-.29f,.44f,0),new Vector3(.5f,.09f,.59f));
                Box(snow,new Vector3(.32f,.31f,.1f),new Vector3(.55f,.09f,.5f));
                foreach(float x in new[]{-.5f,-.16f})Box(iron,new Vector3(x,.21f,-.28f),new Vector3(.035f,.42f,.025f));
                Box(wood,new Vector3(.2f,.05f,-.38f),new Vector3(.75f,.07f,.16f),0);
            }else{
                Box(wood,new Vector3(-.58f,.53f,0),new Vector3(.12f,1.06f,.12f),6);
                Box(iron,new Vector3(-.46f,.62f,.04f),new Vector3(.2f,.04f,.15f));
                Box(wood,new Vector3(.16f,.08f,.05f),new Vector3(.92f,.1f,.65f));
                for(int j=0;j<4;j++)Box(iron,new Vector3(-.2f+j*.22f,.15f,.05f),new Vector3(.045f,.035f,.65f));
                Box(snow,new Vector3(.3f,.19f,.12f),new Vector3(.55f,.06f,.47f));
            }
            try{
                Save(wood,"Wood",p.landscape.timber);Save(stone,"Stone",p.landscape.rock);Save(snow,"Snow",p.landscape.snow);Save(iron,"Iron",p.landscape.railSteel);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+key+".prefab");
                void Save(AtlasMesh mesh,string name,Material material){var go=mesh.Build(name,root.transform,material);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+key+"-"+name+".asset");UnityEngine.Object.DestroyImmediate(go.GetComponent<AtlasGeneratedMeshOwner>());}
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
