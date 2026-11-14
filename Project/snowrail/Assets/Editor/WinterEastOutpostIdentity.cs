using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // East-only source art: the railway maintenance bay, not a new gameplay facility.
    public static class WinterEastOutpostIdentity
    {
        const string Source = "Assets/Art/WinterSettledStations/EastOutpost/ServiceModels/workshop.prefab";
        const string Folder = "Assets/Art/WinterEastOutpostIdentity";
        const string Marker = "前哨检修作业";

        [MenuItem("Snowrail/聚落/丰富东站检修工房")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出运行后更新聚落源模型。");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-identity/east");
            Directory.CreateDirectory(output);
            if (!File.Exists(output + "/workshop-before.prefab")) File.Copy(Source, output + "/workshop-before.prefab");
            var root = PrefabUtility.LoadPrefabContents(Source);
            try
            {
                if (root.transform.Find(Marker)) { Debug.Log("东站检修作业已接入，保留现有编辑。"); return; }
                var before = BoundsOf(root.transform);
                Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
                var iron = Material("旧炉铁", new Color(.17f,.21f,.22f));
                var metal = Material("磨损钢面", new Color(.42f,.47f,.46f));
                var timber = Material("维修木台", new Color(.36f,.26f,.19f));
                var wall = Material("旧蓝绿墙板", new Color(.32f,.43f,.42f));
                var rust = Material("锈红标识", new Color(.48f,.25f,.18f));
                var pale = Material("旧标识浅色", new Color(.74f,.75f,.65f));
                var snow = Material("残雪", new Color(.85f,.9f,.91f));

                // Open the front of the existing workshop, retaining its back, roof and footing.
                foreach (Transform t in root.transform.Cast<Transform>().ToArray())
                {
                    bool front = t.localPosition.z < before.center.z;
                    if (t.name == "铁皮检修房" || front && new[]{"山墙","墙面竖肋","检修卷门","门板横档","用途标牌","高窗"}.Contains(t.name))
                        Object.DestroyImmediate(t.gameObject);
                }
                var group = new GameObject(Marker).transform;
                group.SetParent(root.transform,false);
                group.localPosition = new Vector3(before.center.x,before.min.y,before.center.z);
                group.localScale = before.size;
                GameObject Shape(string name,PrimitiveType type,Vector3 at,Vector3 size,Material mat,Quaternion? rotation=null)
                {
                    var go=GameObject.CreatePrimitive(type);go.name=name;
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.SetParent(group,false);go.transform.localPosition=at;
                    go.transform.localScale=size;go.transform.localRotation=rotation??Quaternion.identity;
                    go.GetComponent<Renderer>().sharedMaterial=mat;return go;
                }
                void Box(string name,Vector3 at,Vector3 size,Material mat)=>Shape(name,PrimitiveType.Cube,at,size,mat);
                void Beam(string name,Vector3 a,Vector3 b,float width,Material mat)=>Shape(name,PrimitiveType.Cube,(a+b)*.5f,
                    new Vector3(width,(b-a).magnitude,width),mat,Quaternion.FromToRotation(Vector3.up,b-a));
                void Wheel(string name,Vector3 at,float diameter,float thickness,Material mat)=>Shape(name,PrimitiveType.Cylinder,at,
                    new Vector3(diameter,thickness*.5f,diameter),mat,Quaternion.Euler(0,0,90));

                Box("检修间深色地台",new Vector3(0,.12f,0),new Vector3(.88f,.018f,.88f),iron);
                foreach(int side in new[]{-1,1})
                {
                    Box("侧面保温板",new Vector3(side*.44f,.42f,0),new Vector3(.035f,.57f,.88f),wall);
                    for(int i=0;i<4;i++)Box("侧墙接缝",new Vector3(side*.462f,.42f,-.30f+i*.2f),new Vector3(.012f,.56f,.016f),metal);
                    Box("前口立柱",new Vector3(side*.43f,.43f,-.43f),new Vector3(.035f,.61f,.035f),iron);
                    Box("门柱识别板",new Vector3(side*.431f,.38f,-.453f),new Vector3(.052f,.24f,.014f),pale);
                    for(int i=0;i<3;i++)Box("警示旧色条",new Vector3(side*.431f,.30f+i*.075f,-.462f),new Vector3(.053f,.032f,.009f),rust);
                }
                Box("前檐检修梁",new Vector3(0,.73f,-.43f),new Vector3(.89f,.055f,.045f),iron);
                Box("检修梁锈漆牌",new Vector3(0,.731f,-.458f),new Vector3(.28f,.06f,.012f),rust);
                // Axle on low supports: immediately distinguishes the bay from cargo storage.
                for(int side=-1;side<=1;side+=2)
                {
                    Box("轮对支撑架",new Vector3(side*.27f,.19f,-.15f),new Vector3(.10f,.13f,.18f),metal);
                    Wheel("检修轮对",new Vector3(side*.28f,.32f,-.16f),.28f,.045f,iron);
                    Wheel("轮毂磨损面",new Vector3(side*.31f,.32f,-.16f),.11f,.02f,metal);
                }
                Beam("横置车轴",new Vector3(-.34f,.32f,-.16f),new Vector3(.34f,.32f,-.16f),.055f,metal);
                // Hoist is carried by the roof beam; the chain stops above the axle.
                Box("滑车座",new Vector3(-.11f,.69f,-.30f),new Vector3(.11f,.055f,.10f),rust);
                Beam("手拉葫芦链",new Vector3(-.11f,.67f,-.30f),new Vector3(-.11f,.43f,-.30f),.012f,iron);
                Beam("吊钩",new Vector3(-.11f,.43f,-.30f),new Vector3(-.065f,.405f,-.30f),.018f,metal);

                Box("后壁检修台",new Vector3(-.05f,.36f,.30f),new Vector3(.65f,.045f,.22f),timber);
                foreach(int side in new[]{-1,1})Box("台腿",new Vector3(side*.30f,.23f,.30f),new Vector3(.035f,.24f,.16f),iron);
                Box("壁挂工具板",new Vector3(-.06f,.56f,.405f),new Vector3(.63f,.28f,.025f),timber);
                for(int i=0;i<5;i++)
                {
                    float x=-.30f+i*.115f;
                    Box("挂置扳手",new Vector3(x,.55f,.382f),new Vector3(.018f,.15f,.02f),metal);
                    Box("扳手头",new Vector3(x,.615f,.38f),new Vector3(.046f,.032f,.026f),metal);
                }
                Box("台钳底",new Vector3(-.24f,.406f,.25f),new Vector3(.12f,.045f,.09f),iron);
                Box("台钳钳口",new Vector3(-.24f,.45f,.25f),new Vector3(.12f,.05f,.035f),metal);
                // Two spare cable reels tucked along the right wall.
                for(int i=0;i<2;i++)
                {
                    float z=.12f+i*.20f;
                    Shape("卷线芯",PrimitiveType.Cylinder,new Vector3(.32f,.235f,z),new Vector3(.13f,.055f,.13f),iron,Quaternion.Euler(0,0,90));
                    foreach(int s in new[]{-1,1})Wheel("木盘边",new Vector3(.32f+s*.062f,.235f,z),.18f,.015f,timber);
                }
                Box("门槛积雪",new Vector3(.22f,.139f,-.43f),new Vector3(.27f,.013f,.08f),snow);
                Box("横靠撬杆",new Vector3(-.37f,.33f,.12f),new Vector3(.02f,.38f,.02f),iron);

                var after=BoundsOf(root.transform);
                if(after.min.x<before.min.x-.01f||after.max.x>before.max.x+.01f||after.min.z<before.min.z-.01f||after.max.z>before.max.z+.01f)
                    throw new InvalidDataException("检修作业外观越出既有建筑占地。");
                if(!PrefabUtility.SaveAsPrefabAsset(root,Source))throw new IOException("东站检修工房保存失败。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output+"/applied.txt","East workshop source updated: open maintenance bay, axle, hoist, tool board, workbench and cable reels. Existing roof, footing and XZ envelope retained. No new gameplay facility or terrain changes.");
                Debug.Log("东站检修工房外观已保存。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Material Material(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(material)return material;
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少 URP 材质着色器。");
            material=new Material(shader){name=name};material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",.15f);
            AssetDatabase.CreateAsset(material,path);return material;
        }
        static Bounds BoundsOf(Transform root)
        {
            bool first=true;var result=new Bounds();
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh)continue;
                foreach(var v in filter.sharedMesh.vertices)
                {
                    var p=root.InverseTransformPoint(filter.transform.TransformPoint(v));
                    if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);
                }
            }
            if(first)throw new InvalidDataException("工房缺少现有模型。");return result;
        }
    }
}
