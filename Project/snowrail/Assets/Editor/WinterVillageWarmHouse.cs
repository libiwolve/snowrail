using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterVillageWarmHouse
    {
        const string Village = "Assets/Art/WinterSettlementVariedCityV04/Village.prefab";
        const string Folder = "Assets/Art/WinterVillageWarmHouse";
        const string Source = Folder + "/林村公共取暖烘干房.prefab";
        public const string Marker = "[Village communal warm porch]";

        [MenuItem("Snowrail/聚落/丰富林村公共取暖房")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式更新林村外观。");
            var site = PrefabUtility.LoadPrefabContents(Village);
            try
            {
                var hosts = site.GetComponentsInChildren<Transform>(true).Where(t => t.name == "heat/0").ToArray();
                if (hosts.Length != 1) throw new InvalidDataException("林村缺少唯一 heat/0。");
                var host = hosts[0];
                if (host.Find(Marker)) { Debug.Log("林村公共取暖房已接入，保留手工编辑。"); return; }
                string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-living/village");
                Directory.CreateDirectory(output);
                Backup(Village, output + "/Village-before.prefab");
                var original = host.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
                Bounds envelope = BoundsOf(host, original);
                Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
                if (!prefab)
                {
                    var model = new GameObject("林村公共取暖烘干房");
                    try
                    {
                        new VillageWarmHouseModel(model.transform, Folder).Build();
                        prefab = PrefabUtility.SaveAsPrefabAsset(model, Source);
                        if (!prefab) throw new IOException("公共取暖房源模型保存失败。");
                    }
                    finally { Object.DestroyImmediate(model); }
                }
                var fresh = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host);
                fresh.name = Marker;
                fresh.transform.localRotation = Quaternion.identity;
                fresh.transform.localScale = Vector3.one;
                var modelBounds = BoundsOf(fresh.transform, fresh.GetComponentsInChildren<MeshRenderer>(true));
                float scale = .985f * Mathf.Min(envelope.size.x / modelBounds.size.x, envelope.size.y / modelBounds.size.y, envelope.size.z / modelBounds.size.z);
                fresh.transform.localScale = Vector3.one * scale;
                fresh.transform.localPosition = new Vector3(envelope.center.x - modelBounds.center.x * scale,
                    envelope.min.y - modelBounds.min.y * scale, envelope.center.z - modelBounds.center.z * scale);
                var after = BoundsOf(host, fresh.GetComponentsInChildren<MeshRenderer>(true));
                const float tolerance = .002f;
                if (after.min.x < envelope.min.x - tolerance || after.max.x > envelope.max.x + tolerance ||
                    after.min.y < envelope.min.y - tolerance || after.max.y > envelope.max.y + tolerance ||
                    after.min.z < envelope.min.z - tolerance || after.max.z > envelope.max.z + tolerance)
                    throw new InvalidDataException("公共取暖房超出原 heat/0 包围；未保存 Village。");
                foreach (var renderer in original)
                {
                    renderer.enabled = false;
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                if (!PrefabUtility.SaveAsPrefabAsset(site, Village)) throw new IOException("林村源 prefab 保存失败。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output + "/applied.txt", "Village heat/0 only: retained Heating host, disabled original renderers locally, linked an editable warm-house exterior with brick stove, capped chimney, drying garments and benches. Original envelope " + envelope + "; fitted " + after + ". No new gameplay or interior scene. Marker " + Marker);
                Debug.Log("林村公共取暖房暖廊外观已保存。");
            }
            finally { PrefabUtility.UnloadPrefabContents(site); }
        }
        static void Backup(string source, string target)
        {
            if (!File.Exists(target)) File.Copy(source, target);
            if (File.Exists(source + ".meta") && !File.Exists(target + ".meta")) File.Copy(source + ".meta", target + ".meta");
        }
        static Bounds BoundsOf(Transform root, IEnumerable<MeshRenderer> renderers)
        {
            bool any = false; var bounds = new Bounds();
            foreach (var renderer in renderers)
            {
                var mf = renderer.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) throw new InvalidDataException(renderer.name + " 缺少网格。");
                foreach (var vertex in mf.sharedMesh.vertices)
                {
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(vertex));
                    if (any) bounds.Encapsulate(p); else { bounds = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            if (!any) throw new InvalidDataException("没有可用模型包围。");
            return bounds;
        }
    }

    internal sealed class VillageWarmHouseModel
    {
        readonly Transform root;
        readonly Material brick, mortar, wood, iron, wall, snow, warm, blue, ochre;
        readonly Mesh coat;
        int serial;
        public VillageWarmHouseModel(Transform root, string folder)
        {
            this.root = root;
            brick = Mat(folder,"旧暖红砖",new Color(.43f,.27f,.20f));
            mortar = Mat(folder,"烟灰砖缝",new Color(.24f,.22f,.20f));
            wood = Mat(folder,"磨亮暖廊木",new Color(.43f,.32f,.22f));
            iron = Mat(folder,"炉门旧铁",new Color(.17f,.20f,.20f));
            wall = Mat(folder,"炉房灰绿墙",new Color(.34f,.43f,.39f));
            snow = Mat(folder,"不齐薄雪",new Color(.86f,.90f,.91f));
            warm = Mat(folder,"炉火暖窗",new Color(.82f,.51f,.20f));
            blue = Mat(folder,"晾干灰蓝衣",new Color(.26f,.37f,.42f));
            ochre = Mat(folder,"旧赭棉布",new Color(.51f,.39f,.25f));
            string path = folder + "/挂晾外衣.asset";
            coat = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!coat) { coat = CoatMesh(); coat.name = "挂晾外衣"; AssetDatabase.CreateAsset(coat,path); }
        }
        static Material Mat(string folder,string name,Color color)
        {
            string path=folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat)return mat;
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少 URP Lit 着色器。");
            mat=new Material(shader){name=name};mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(mat,path);return mat;
        }
        GameObject Box(string name,Vector3 p,Vector3 size,Material mat,Quaternion? rotation=null)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name+" "+(++serial).ToString("D3");Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root,false);go.transform.localPosition=p;go.transform.localRotation=rotation??Quaternion.identity;go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        void Beam(string name,Vector3 a,Vector3 b,float width,Material mat)
        { Box(name,(a+b)*.5f,new Vector3(width,(b-a).magnitude,width),mat,Quaternion.FromToRotation(Vector3.up,b-a)); }
        void Bench(Vector3 p,float length)
        {
            for(int i=0;i<3;i++)Box("取暖长凳坐板",p+new Vector3(0,.45f,-.15f+i*.15f),new Vector3(length,.065f,.12f),wood);
            foreach(int s in new[]{-1,1})Box("长凳腿",p+new Vector3(s*(length*.5f-.13f),.23f,0),new Vector3(.10f,.46f,.40f),iron);
            Box("长凳靠背",p+new Vector3(0,.77f,.20f),new Vector3(length,.22f,.065f),wood);
            foreach(int s in new[]{-1,1})Box("靠背撑",p+new Vector3(s*(length*.5f-.12f),.62f,.19f),new Vector3(.055f,.70f,.06f),iron);
        }
        void Glove(Vector3 p,Material cloth,bool left)
        {
            Box("晾干棉手套",p,new Vector3(.13f,.24f,.055f),cloth,Quaternion.Euler(0,0,left?-8:8));
            Box("手套拇指",p+new Vector3(left?-.082f:.082f,-.005f,0),new Vector3(.065f,.13f,.055f),cloth,Quaternion.Euler(0,0,left?-24:24));
            Box("手套厚袖口",p+new Vector3(0,.14f,0),new Vector3(.14f,.075f,.06f),wood);
            Box("木夹",p+new Vector3(0,.205f,0),new Vector3(.025f,.08f,.05f),ochre);
        }
        public void Build()
        {
            // Enclosed heat plant at the rear; the shallow front porch is an exterior community place.
            Box("落地木踏台",new Vector3(0,.075f,0),new Vector3(3.37f,.15f,3.18f),wood);
            Box("封闭供暖后屋",new Vector3(0,1.30f,.72f),new Vector3(3.22f,2.45f,1.62f),wall);
            foreach(int s in new[]{-1,1})
            {
                Box("后屋厚护角",new Vector3(s*1.55f,1.32f,-.09f),new Vector3(.13f,2.42f,.13f),wood);
                Box("暖廊前柱",new Vector3(s*1.53f,1.09f,-1.45f),new Vector3(.13f,2.04f,.13f),wood);
                Beam("暖廊斜撑",new Vector3(s*1.53f,1.39f,-1.44f),new Vector3(s*1.08f,2.01f,-1.44f),.085f,wood);
            }
            var roof=Quaternion.Euler(-6,0,0);
            Box("后屋低坡木顶",new Vector3(0,2.62f,.68f),new Vector3(3.53f,.14f,1.93f),wood,roof);
            Box("后屋薄雪",new Vector3(-.025f,2.724f,.69f),new Vector3(3.45f,.075f,1.88f),snow,roof);
            var porchRoof=Quaternion.Euler(-10,0,0);
            Box("前暖廊低檐",new Vector3(0,2.17f,-.84f),new Vector3(3.50f,.12f,1.64f),wood,porchRoof);
            Box("暖廊局部残雪",new Vector3(-.56f,2.255f,-.81f),new Vector3(2.19f,.055f,1.56f),snow,porchRoof);
            Box("檐口横梁",new Vector3(0,1.99f,-1.43f),new Vector3(3.18f,.16f,.14f),wood);
            // A brick stove projects into the covered outdoor porch, with a thick masonry flue behind it.
            Box("厚砖炉主体",new Vector3(-.93f,.87f,-.43f),new Vector3(1.03f,1.42f,1.05f),mortar);
            for(int row=0;row<7;row++)for(int col=0;col<4;col++)
            {
                float x=-1.40f+col*.26f;
                Box("炉前错缝砖",new Vector3(x+(row%2)*.026f,.26f+row*.19f,-.963f),new Vector3(.237f,.165f,.045f),brick);
            }
            for(int row=0;row<7;row++)for(int col=0;col<4;col++)
                Box("炉侧厚砖",new Vector3(-.403f,.26f+row*.19f,-.86f+col*.25f),new Vector3(.045f,.165f,.228f),brick);
            Box("炉体厚顶沿",new Vector3(-.93f,1.61f,-.43f),new Vector3(1.15f,.14f,1.14f),brick);
            Box("铸铁炉门",new Vector3(-.94f,.75f,-1.004f),new Vector3(.55f,.49f,.06f),iron);
            Box("炉门暖光缝",new Vector3(-.94f,.77f,-1.042f),new Vector3(.35f,.19f,.015f),warm);
            foreach(float x in new[]{-1.055f,-.94f,-.825f})Box("炉门护栅",new Vector3(x,.77f,-1.055f),new Vector3(.022f,.21f,.022f),iron);
            Box("炉门拉手",new Vector3(-.68f,.72f,-1.07f),new Vector3(.035f,.17f,.06f),iron);
            Box("炉前灰斗",new Vector3(-.94f,.34f,-1.10f),new Vector3(.60f,.20f,.26f),iron);
            Box("后墙暖屋门",new Vector3(.06f,1.02f,-.105f),new Vector3(.69f,1.79f,.07f),wood);
            Box("门上暖窗",new Vector3(.06f,1.43f,-.149f),new Vector3(.38f,.39f,.018f),warm);
            Box("暖窗中框",new Vector3(.06f,1.43f,-.166f),new Vector3(.035f,.42f,.025f),wood);
            Box("暖房短砖烟囱",new Vector3(-1.00f,2.72f,.43f),new Vector3(.52f,2.0f,.57f),brick);
            foreach(float y in new[]{2.89f,3.18f,3.47f})Box("烟囱砌缝",new Vector3(-1,y,.43f),new Vector3(.535f,.028f,.585f),mortar);
            Box("烟囱出烟暗口",new Vector3(-1,3.80f,.43f),new Vector3(.42f,.20f,.47f),iron);
            foreach(int s in new[]{-1,1})Box("烟囱帽支脚",new Vector3(-1+s*.23f,3.86f,.43f),new Vector3(.04f,.25f,.05f),iron);
            Box("小烟囱防雪帽",new Vector3(-1,4.01f,.43f),new Vector3(.76f,.09f,.81f),iron);
            Box("烟囱帽雪",new Vector3(-1.03f,4.072f,.43f),new Vector3(.68f,.045f,.73f),snow);
            Bench(new Vector3(.91f,.15f,-.36f),1.04f);
            // The drying rail is visible beneath the porch eaves and above the bench.
            Beam("晾干横杆",new Vector3(-.18f,1.83f,-.69f),new Vector3(1.42f,1.83f,-.69f),.035f,iron);
            foreach(float x in new[]{-.18f,1.42f})Beam("晾杆吊件",new Vector3(x,1.83f,-.69f),new Vector3(x,2.10f,-.69f),.025f,iron);
            Glove(new Vector3(.00f,1.60f,-.69f),ochre,true);
            Glove(new Vector3(.23f,1.60f,-.69f),ochre,false);
            var jacket=new GameObject("挂晾的厚外衣");jacket.transform.SetParent(root,false);jacket.transform.localPosition=new Vector3(.75f,1.48f,-.69f);
            jacket.transform.localScale=new Vector3(.64f,.61f,1);jacket.AddComponent<MeshFilter>().sharedMesh=coat;jacket.AddComponent<MeshRenderer>().sharedMaterial=blue;
            Beam("外衣木衣架",new Vector3(.48f,1.72f,-.68f),new Vector3(.75f,1.82f,-.68f),.025f,wood);
            Beam("外衣木衣架",new Vector3(.75f,1.82f,-.68f),new Vector3(1.02f,1.72f,-.68f),.025f,wood);
            Box("晾干围巾",new Vector3(1.20f,1.43f,-.69f),new Vector3(.15f,.73f,.045f),ochre);
            Box("围巾折边",new Vector3(1.20f,1.78f,-.68f),new Vector3(.17f,.07f,.08f),wood);
            for(int i=0;i<3;i++)Box("围巾穗",new Vector3(1.15f+i*.05f,1.025f,-.69f),new Vector3(.025f,.095f,.035f),ochre);
            Box("凳边水壶底",new Vector3(1.28f,.69f,-.32f),new Vector3(.17f,.21f,.16f),iron);
            Beam("水壶提梁",new Vector3(1.20f,.80f,-.32f),new Vector3(1.28f,.91f,-.32f),.022f,iron);
            Beam("水壶提梁",new Vector3(1.28f,.91f,-.32f),new Vector3(1.36f,.80f,-.32f),.022f,iron);
            Box("门前蹭雪垫",new Vector3(.02f,.166f,-1.23f),new Vector3(.62f,.03f,.46f),iron);
            for(int i=0;i<5;i++)Box("蹭雪垫木条",new Vector3(-.23f+i*.12f,.191f,-1.23f),new Vector3(.055f,.035f,.43f),wood);
        }
        static Mesh CoatMesh()
        {
            var outline=new[]{new Vector2(-.18f,.5f),new Vector2(.18f,.5f),new Vector2(.48f,.29f),new Vector2(.38f,.03f),
                new Vector2(.24f,.16f),new Vector2(.25f,-.5f),new Vector2(-.25f,-.5f),new Vector2(-.24f,.16f),new Vector2(-.38f,.03f),new Vector2(-.48f,.29f)};
            var vertices=new List<Vector3>();var tri=new List<int>();
            void Triangle(Vector3 a,Vector3 b,Vector3 c){int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);tri.Add(n);tri.Add(n+1);tri.Add(n+2);}
            for(int i=0;i<outline.Length;i++)
            {
                var a=outline[i];var b=outline[(i+1)%outline.Length];
                var af=new Vector3(a.x,a.y,-.018f);var bf=new Vector3(b.x,b.y,-.018f);var ab=new Vector3(a.x,a.y,.018f);var bb=new Vector3(b.x,b.y,.018f);
                Triangle(new Vector3(0,0,-.018f),af,bf);Triangle(new Vector3(0,0,.018f),bb,ab);Triangle(af,ab,bf);Triangle(bf,ab,bb);
            }
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}

