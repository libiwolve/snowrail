using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // A site-local exterior dressing; there is no communication or interaction gameplay here.
    public static class WinterEastOutpostCommunity
    {
        const string Site = "Assets/Art/WinterSettledStations/EastOutpost/Town.prefab";
        const string Folder = "Assets/Art/WinterEastOutpostCommunity";
        public const string Marker = "[East outpost duty and communications]";
        const string Model = Folder + "/前哨值守通信外饰.prefab";

        [MenuItem("Snowrail/聚落/丰富东站值守通信站房")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式更新东站外观。");
            var town = PrefabUtility.LoadPrefabContents(Site);
            try
            {
                var stations = town.GetComponentsInChildren<Transform>(true).Where(t => t.name == "station/0").ToArray();
                if (stations.Length != 1) throw new InvalidDataException("东站缺少唯一 station/0。");
                var host = stations[0];
                if (host.Find(Marker)) { Debug.Log("东站值守通信外饰已接入，保留现有手工编辑。"); return; }
                string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-community/east");
                Directory.CreateDirectory(output);
                Backup(Site, output + "/Town-before.prefab");
                var before = BoundsOf(host);
                Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
                if (!model)
                {
                    var source = new GameObject("前哨值守通信外饰");
                    try
                    {
                        new EastOutpostFacadeBuilder(source.transform, host, before, Folder).Build();
                        model = PrefabUtility.SaveAsPrefabAsset(source, Model);
                        if (!model) throw new IOException("无法保存前哨值守通信外饰源模型。");
                    }
                    finally { Object.DestroyImmediate(source); }
                }
                // Existing source art is reused verbatim on a retry, so a manual edit is never regenerated away.
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, host);
                instance.name = Marker;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                var after = BoundsOf(host);
                if (after.min.x < before.min.x - .002f || after.max.x > before.max.x + .002f ||
                    after.min.z < before.min.z - .002f || after.max.z > before.max.z + .002f)
                    throw new InvalidDataException("东站通信外饰超出原站房 XZ 包围；未保存 Town。请检查外饰源模型。");
                if (!PrefabUtility.SaveAsPrefabAsset(town, Site)) throw new IOException("东站源 Town 保存失败。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output + "/applied.txt", "station/0 gained a linked duty/communications exterior source prefab. Existing station, tall signal tower, workshop, platforms and roads are retained. Only visual fixtures; no communication gameplay. Original bounds: " + before + "; after: " + after + ". Marker: " + Marker);
                Debug.Log("东站值守窗口、防风入口、路线公告板及外部收讯设备已保存。");
            }
            finally { PrefabUtility.UnloadPrefabContents(town); }
        }
        static void Backup(string source, string target)
        {
            if (!File.Exists(target)) File.Copy(source, target);
            if (File.Exists(source + ".meta") && !File.Exists(target + ".meta")) File.Copy(source + ".meta", target + ".meta");
        }
        internal static Bounds BoundsOf(Transform root)
        {
            bool any = false; var bounds = new Bounds();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (!filter.sharedMesh || !renderer || !renderer.enabled) continue;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var p = root.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (any) bounds.Encapsulate(p); else { bounds = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            if (!any) throw new InvalidDataException("站房没有可见模型。");
            return bounds;
        }
    }

    internal sealed class EastOutpostFacadeBuilder
    {
        readonly Transform root;
        readonly Bounds bounds;
        readonly Material iron, green, pale, wood, amber, glass, snow, copper;
        readonly List<Vector3[]> triangles = new List<Vector3[]>();
        int serial;
        public EastOutpostFacadeBuilder(Transform root, Transform host, Bounds bounds, string folder)
        {
            this.root = root; this.bounds = bounds;
            foreach (var mf in host.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = mf.GetComponent<Renderer>();
                if (!mf.sharedMesh || !renderer || !renderer.enabled) continue;
                var v = mf.sharedMesh.vertices.Select(p => Normal(host.InverseTransformPoint(mf.transform.TransformPoint(p)))).ToArray();
                var t = mf.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i += 3) triangles.Add(new[] { v[t[i]], v[t[i + 1]], v[t[i + 2]] });
            }
            iron = Mat(folder, "旧收讯铁件", new Color(.16f,.21f,.22f));
            green = Mat(folder, "前哨灰绿护板", new Color(.25f,.39f,.38f));
            pale = Mat(folder, "旧纸与刻度", new Color(.77f,.77f,.63f));
            wood = Mat(folder, "公告板旧木", new Color(.34f,.25f,.17f));
            amber = Mat(folder, "值守暖窗", new Color(.83f,.55f,.22f));
            glass = Mat(folder, "收讯仪表玻璃", new Color(.25f,.38f,.40f));
            snow = Mat(folder, "入口薄雪", new Color(.86f,.90f,.91f));
            copper = Mat(folder, "旧铜线圈", new Color(.49f,.31f,.18f));
        }
        static Material Mat(string folder, string name, Color color)
        {
            string path = folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("缺少 URP Lit 着色器。");
            m = new Material(shader) { name = name }; m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(m, path); return m;
        }
        Vector3 Normal(Vector3 p) => new Vector3((p.x-bounds.center.x)/bounds.size.x, (p.y-bounds.min.y)/bounds.size.y, (p.z-bounds.center.z)/bounds.size.z);
        Vector3 Position(Vector3 p) => new Vector3(bounds.center.x+p.x*bounds.size.x,bounds.min.y+p.y*bounds.size.y,bounds.center.z+p.z*bounds.size.z);
        // Intersect the original combined mesh in its facade plane. This is read-only and does not alter its roof.
        float Wall(float x, float y)
        {
            float hit = float.PositiveInfinity;
            foreach (var t in triangles)
            {
                var a=t[0]; var b=t[1]; var c=t[2];
                float bx=b.x-a.x, by=b.y-a.y, cx=c.x-a.x, cy=c.y-a.y, det=bx*cy-cx*by;
                if (Mathf.Abs(det)<.0000001f) continue;
                float u=((x-a.x)*cy-(y-a.y)*cx)/det, v=(bx*(y-a.y)-by*(x-a.x))/det;
                if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f) hit=Mathf.Min(hit,a.z+u*(b.z-a.z)+v*(c.z-a.z));
            }
            if(float.IsPositiveInfinity(hit)) throw new InvalidDataException("无法定位原站房前墙，停止写入："+x+", "+y);
            return Mathf.Max(-.465f, hit-.012f);
        }
        void Box(string name, Vector3 at, Vector3 size, Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name+" "+(++serial).ToString("D3");
            Object.DestroyImmediate(go.GetComponent<Collider>());go.transform.SetParent(root,false);
            go.transform.localPosition=Position(at);go.transform.localScale=Vector3.Scale(size,bounds.size);
            go.GetComponent<Renderer>().sharedMaterial=material;
        }
        void Beam(string name,Vector3 a,Vector3 b,float width,Material material)
        {
            var pa=Position(a);var pb=Position(b);var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name+" "+(++serial).ToString("D3");Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root,false);go.transform.localPosition=(pa+pb)*.5f;
            float w=width*Mathf.Min(bounds.size.x,bounds.size.z);
            go.transform.localScale=new Vector3(w,(pb-pa).magnitude,w);go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,pb-pa);
            go.GetComponent<Renderer>().sharedMaterial=material;
        }
        void Frame(string name,float x,float y,float z,float w,float h,Material backing)
        {
            Box(name+"底板",new Vector3(x,y,z),new Vector3(w,h,.012f),backing);
            foreach(int s in new[]{-1,1})
            {
                Box(name+"竖框",new Vector3(x+s*w*.5f,y,z-.009f),new Vector3(.009f,h+.012f,.012f),wood);
                Box(name+"横框",new Vector3(x,y+s*h*.5f,z-.009f),new Vector3(w+.013f,.010f,.012f),wood);
            }
        }
        public void Build()
        {
            float windowZ=Wall(-.26f,.43f), doorZ=Wall(.015f,.31f), boardZ=Wall(.28f,.43f);
            // A broad staffed observation window and its two shutters read as a duty post at map scale.
            Frame("值班观察窗",-.26f,.43f,windowZ,.24f,.23f,amber);
            foreach(float x in new[]{-.32f,-.26f,-.20f}) Box("值班窗分格",new Vector3(x,.43f,windowZ-.011f),new Vector3(.007f,.23f,.014f),green);
            Box("观察窗横档",new Vector3(-.26f,.43f,windowZ-.012f),new Vector3(.24f,.009f,.014f),green);
            foreach(float x in new[]{-.408f,-.112f})
            {
                Box("收起防风窗板",new Vector3(x,.43f,windowZ+.003f),new Vector3(.042f,.24f,.014f),green);
                foreach(float y in new[]{.35f,.51f}) Box("护板横铰",new Vector3(x,y,windowZ-.008f),new Vector3(.044f,.009f,.008f),iron);
            }
            Box("值班窗外递件台",new Vector3(-.26f,.301f,Mathf.Max(-.472f,windowZ-.016f)),new Vector3(.28f,.018f,.045f),wood);
            Box("窗台残雪",new Vector3(-.34f,.316f,Mathf.Max(-.478f,windowZ-.023f)),new Vector3(.08f,.010f,.029f),snow);

            float front=Mathf.Max(-.475f,doorZ-.075f), depth=Mathf.Max(.025f,doorZ-front+.012f);
            Frame("防风值守门",.015f,.275f,doorZ,.136f,.32f,green);
            foreach(int side in new[]{-1,1}) Box("防风入口侧挡板",new Vector3(.015f+side*.085f,.29f,front+depth*.5f),new Vector3(.014f,.38f,depth),green);
            Box("入口平檐",new Vector3(.015f,.495f,front+depth*.5f),new Vector3(.20f,.022f,depth+.016f),iron);
            Box("入口檐顶残雪",new Vector3(.002f,.511f,front+depth*.5f),new Vector3(.17f,.009f,depth+.010f),snow);
            Box("入口值守牌",new Vector3(.015f,.461f,front-.008f),new Vector3(.13f,.043f,.012f),pale);
            for(int i=0;i<3;i++)Box("值守牌短刻线",new Vector3(-.025f+i*.04f,.461f,front-.016f),new Vector3(.024f,.006f,.006f),green);
            Box("门上小观察窗",new Vector3(.015f,.351f,doorZ-.009f),new Vector3(.074f,.079f,.010f),amber);
            Box("门把手",new Vector3(.062f,.23f,doorZ-.015f),new Vector3(.008f,.045f,.012f),iron);

            Frame("路线与公告板",.285f,.46f,boardZ,.225f,.225f,wood);
            Box("值守路线图",new Vector3(.264f,.474f,boardZ-.009f),new Vector3(.149f,.177f,.006f),pale);
            var route=new[]{new Vector3(.212f,.42f,boardZ-.015f),new Vector3(.236f,.451f,boardZ-.015f),new Vector3(.288f,.451f,boardZ-.015f),new Vector3(.313f,.49f,boardZ-.015f),new Vector3(.292f,.527f,boardZ-.015f)};
            for(int i=1;i<route.Length;i++)Beam("公告图折线路线",route[i-1],route[i],.003f,green);
            foreach(var p in route)Box("路线小站标点",p,new Vector3(.012f,.012f,.006f),iron);
            Box("外部公告纸",new Vector3(.365f,.491f,boardZ-.009f),new Vector3(.047f,.073f,.006f),pale);
            for(int i=0;i<3;i++)Box("公告短刻线",new Vector3(.365f,.508f-i*.017f,boardZ-.014f),new Vector3(.031f,.004f,.003f),iron);
            Box("地图防雪小檐",new Vector3(.285f,.589f,Mathf.Max(-.470f,boardZ-.012f)),new Vector3(.25f,.014f,.045f),green);

            float deviceZ=Wall(.29f,.25f);
            Box("外接收讯箱",new Vector3(.297f,.239f,deviceZ-.003f),new Vector3(.18f,.13f,.025f),green);
            Box("仪表面板",new Vector3(.26f,.25f,deviceZ-.019f),new Vector3(.061f,.069f,.010f),glass);
            for(int i=0;i<4;i++)Box("调谐刻线",new Vector3(.24f+i*.013f,.25f,deviceZ-.026f),new Vector3(.004f,.033f,.005f),pale);
            // A segmented loop and ceramic-looking insulators, small enough to stay below the existing roof tower.
            float loopZ=Mathf.Max(-.472f,deviceZ-.025f);
            for(int ring=0;ring<2;ring++)for(int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8,b=(i+1)*Mathf.PI/8;
                Vector3 P(float angle)=>new Vector3(.351f+Mathf.Cos(angle)*(.027f+ring*.006f),.24f+Mathf.Sin(angle)*(.039f+ring*.008f),loopZ);
                Beam("外置调谐线圈",P(a),P(b),.003f,copper);
            }
            float poleZ=Wall(.40f,.42f);
            Beam("墙挂馈线立杆",new Vector3(.437f,.20f,poleZ),new Vector3(.437f,.64f,poleZ),.008f,iron);
            Box("收讯绝缘横臂",new Vector3(.42f,.623f,poleZ),new Vector3(.10f,.011f,.014f),iron);
            foreach(float x in new[]{.383f,.42f,.457f})for(int j=0;j<3;j++)
                Box("陶瓷绝缘片",new Vector3(x,.64f+j*.012f,poleZ),new Vector3(.018f,.006f,.019f),pale);
            Beam("墙面馈线",new Vector3(.437f,.39f,poleZ-.006f),new Vector3(.383f,.30f,deviceZ-.018f),.003f,iron);
        }
    }
}

