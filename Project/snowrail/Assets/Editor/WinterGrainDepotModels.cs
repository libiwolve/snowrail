using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterGrainDepotModels
    {
        public static GameObject Build(string folder)
        {
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            Material Mat(string name,Color color)
            {
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.12f);
                AssetDatabase.CreateAsset(mat,folder+"/"+name+".mat");return mat;
            }
            var timber=Mat("灰木",new Color(.32f,.28f,.22f));var iron=Mat("旧铁",new Color(.20f,.25f,.25f));
            var cloth=Mat("粮袋",new Color(.61f,.55f,.39f));var snow=Mat("檐雪",new Color(.86f,.9f,.91f));
            var root=new GameObject("十二米装粮台");
            void Box(string name,Vector3 position,Vector3 size,Material material)
                =>SettlementCompositionBaker.Box(root.transform,name,position,size,material);
            Box("装卸木台",new Vector3(0,.22f,0),new Vector3(3.2f,.44f,12),timber);
            Box("站台侧沿",new Vector3(-1.55f,.43f,0),new Vector3(.10f,.12f,12),iron);
            root.AddComponent<Snowrail.Map.Presentation.PcgPlatformRegion>().railSideEdge=root.transform.Find("站台侧沿").GetComponent<MeshFilter>();
            foreach(float z in new[]{-4.5f,0,4.5f})foreach(float x in new[]{-.9f,1.25f})
                Box("装卸棚柱",new Vector3(x,1.85f,z),new Vector3(.14f,2.8f,.14f),timber);
            Box("遮雪棚顶",new Vector3(.25f,3.30f,0),new Vector3(2.75f,.18f,10.3f),iron);
            Box("棚顶积雪",new Vector3(.25f,3.42f,0),new Vector3(2.72f,.12f,10.25f),snow);
            foreach(float z in new[]{-4.5f,0,4.5f})Box("棚顶横梁",new Vector3(.15f,3.13f,z),new Vector3(2.4f,.15f,.18f),timber);
            var sacks=new JourneyArtGeometry.Builder();
            for(int stack=0;stack<3;stack++)
            {
                float z=-3.7f+stack*2.6f;
                Box("粮袋托盘",new Vector3(.55f,.54f,z),new Vector3(1.5f,.18f,1.75f),timber);
                for(int tier=0;tier<2;tier++)for(int row=0;row<2;row++)for(int col=0;col<2;col++)
                {
                    var centre=new Vector3(.14f+col*.65f+tier*.03f,.64f+tier*.43f,z-.45f+row*.8f);
                    for(int side=0;side<6;side++)
                    {
                        float a=side*Mathf.PI/3,b=(side+1)*Mathf.PI/3;
                        var va=new Vector3(Mathf.Cos(a)*.32f,.08f,Mathf.Sin(a)*.37f);
                        var vb=new Vector3(Mathf.Cos(b)*.32f,.08f,Mathf.Sin(b)*.37f);
                        var ta=new Vector3(va.x*.8f,.38f,va.z*.8f);var tb=new Vector3(vb.x*.8f,.38f,vb.z*.8f);
                        sacks.Triangle(centre+va,centre+ta,centre+tb,Color.white);sacks.Triangle(centre+va,centre+tb,centre+vb,Color.white);
                        sacks.Triangle(centre+Vector3.up*.43f,centre+tb,centre+ta,Color.white);
                    }
                }
            }
            var mesh=sacks.Mesh("六面粮袋");AssetDatabase.CreateAsset(mesh,folder+"/GrainSacks.asset");
            var bags=new GameObject("待运粮食");bags.transform.SetParent(root.transform,false);bags.AddComponent<MeshFilter>().sharedMesh=mesh;bags.AddComponent<MeshRenderer>().sharedMaterial=cloth;
            Box("称重台",new Vector3(.4f,.65f,4.8f),new Vector3(1.2f,.35f,1.25f),iron);
            Box("台秤立杆",new Vector3(.95f,1.35f,5.15f),new Vector3(.10f,1.2f,.10f),iron);
            Box("机械秤头",new Vector3(.95f,1.9f,5.15f),new Vector3(.48f,.4f,.2f),cloth);
            WinterGrainCargo.Add(root,folder);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/GrainLoadingApron.prefab");Object.DestroyImmediate(root);return prefab;
        }
    }
}
