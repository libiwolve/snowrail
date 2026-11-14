using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Adjust the baked rail cross sections from an immutable baseline, preserving route and height.</summary>
    public static class RailWidthTools
    {
        const string Folder = "Assets/Art/Railway/RiverbendStyle";
        const string ProfilePath = Folder + "/RailWidth.asset";
        static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a,b); }

        [MenuItem("Snowrail/Art/应用现役铁路宽度配置")]
        public static void Apply()
        {
            var profile = AssetDatabase.LoadAssetAtPath<RailWidthProfile>(ProfilePath);
            if (!profile) profile = CreateProfile();
            if(profile.widthScale < .4f || profile.widthScale > 1) throw new InvalidOperationException("铁路宽度比例须在 0.4 到 1 之间。");
            var groups = profile.meshes.ChunkByRoute();
            var pending = new Dictionary<RailWidthMeshPair,Vector3[]>();
            foreach (var group in groups)
            {
                var bed = group.Single(p=>p.part=="Ballast"); var steel=group.Single(p=>p.part=="Steel"); var sleepers=group.Single(p=>p.part=="Sleepers");
                var b=bed.original.vertices; var s=steel.original.vertices; var w=sleepers.original.vertices;
                if(b.Length%12!=0 || s.Length!=b.Length*2 || w.Length%24!=0) throw new Exception("非预期铁路拓扑，停止调整。");
                var bn=(Vector3[])b.Clone();var sn=(Vector3[])s.Clone();var wn=(Vector3[])w.Clone();
                for(int i=0;i<b.Length/12;i++)
                {
                    int k=i*12, cross=CrossIndex(b,k,.92f);var a=(b[k]+b[k+cross])*.5f;var z=(b[k+2]+b[k+4-cross])*.5f;
                    NarrowStrip(b,bn,k,a,z,profile.widthScale,.92f);
                    NarrowStrip(s,sn,i*24,a,z,profile.widthScale,.075f);NarrowStrip(s,sn,i*24+12,a,z,profile.widthScale,.075f);
                }
                for(int k=0;k<w.Length;k+=24)
                {
                    var center=(w[k]+w[k+1]+w[k+2]+w[k+3])*.25f;
                    var d1=w[k+1]-w[k];var d2=w[k+3]-w[k];d1.y=d2.y=0;
                    var side=(d1.sqrMagnitude>d2.sqrMagnitude?d1:d2).normalized;
                    for(int j=k;j<k+24;j++) wn[j]=w[j]+side*Vector3.Dot(w[j]-center,side)*(profile.widthScale-1);
                }
                pending.Add(bed,bn);pending.Add(steel,sn);pending.Add(sleepers,wn);
            }
            foreach(var pair in pending) Save(pair.Key,pair.Value);
            AssetDatabase.SaveAssets();
            Debug.Log("RAIL_WIDTH_APPLIED scale="+profile.widthScale+" gauge="+(.68f*profile.widthScale)+" bed="+(.92f*profile.widthScale));
        }

        // Each saved route is stored in Ballast/Steel/Sleepers order.
        static IEnumerable<RailWidthMeshPair[]> ChunkByRoute(this RailWidthMeshPair[] pairs)
        {
            if(pairs.Length%3!=0) throw new Exception("铁路配置缺少部件。");
            for(int i=0;i<pairs.Length;i+=3) yield return new[]{pairs[i],pairs[i+1],pairs[i+2]};
        }
        static RailWidthProfile CreateProfile()
        {
            Directory.CreateDirectory(Folder+"/WidthBaseline");AssetDatabase.Refresh();
            var profile=ScriptableObject.CreateInstance<RailWidthProfile>(); var pairs=new List<RailWidthMeshPair>();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/MapPhaseOne/RiverbendRailway.prefab");
            foreach(Transform route in prefab.transform)
            {
                if(!route.name.StartsWith("Route "))continue;
                foreach(string part in new[]{"Ballast","Steel","Sleepers"})
                {
                    var target=route.Find(part).GetComponent<MeshFilter>().sharedMesh;
                    string name="Original"+pairs.Count.ToString("D3");var original=Object.Instantiate(target);original.name=name;
                    AssetDatabase.CreateAsset(original,Folder+"/WidthBaseline/"+name+".asset");
                    pairs.Add(new RailWidthMeshPair{part=part,original=original,target=target});
                }
            }
            if(pairs.Count!=72)throw new Exception("现役铁路应有 24 组路线、72 个宽度相关网格。");
            profile.meshes=pairs.ToArray();AssetDatabase.CreateAsset(profile,ProfilePath);return profile;
        }
        static int CrossIndex(Vector3[] vertices,int start,float width)
        {
            int cross=Mathf.Abs(FlatDistance(vertices[start],vertices[start+1])-width)<Mathf.Abs(FlatDistance(vertices[start],vertices[start+3])-width)?1:3;
            if(Mathf.Abs(FlatDistance(vertices[start],vertices[start+cross])-width)>.002f) throw new Exception("铁路截面不符合基准宽度。");
            return cross;
        }
        static void NarrowStrip(Vector3[] source,Vector3[] output,int start,Vector3 a,Vector3 b,float scale,float originalWidth)
        {
            int cross=CrossIndex(source,start,originalWidth);
            for(int i=start;i<start+12;i++)
            {
                int closest=0;float best=float.PositiveInfinity;
                for(int j=0;j<4;j++) {float distance=FlatDistance(source[i],source[start+j]);if(distance<best){best=distance;closest=j;}}
                var center=closest==0||closest==cross?a:b;
                output[i]=new Vector3(center.x+(source[i].x-center.x)*scale,source[i].y,center.z+(source[i].z-center.z)*scale);
            }
        }
        static void Save(RailWidthMeshPair pair,Vector3[] vertices)
        {
            var mesh=Object.Instantiate(pair.original);mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
            mesh.name=Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(pair.target));
            EditorUtility.CopySerialized(mesh,pair.target);EditorUtility.SetDirty(pair.target);Object.DestroyImmediate(mesh);
        }
        public static void Review()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SandboxMap.unity");
            var root=Object.FindObjectsOfType<Transform>().Single(t=>t.name=="[PCG]");
            var profile=AssetDatabase.LoadAssetAtPath<RailWidthProfile>(ProfilePath);
            if(profile) foreach(var pair in profile.meshes) Save(pair,pair.original.vertices);
            TerraceTownReview.Capture(root,new Vector3(302,5.5f,65),22,"01-rail-before.png",60);
            Apply();
            Verify();
            TerraceTownReview.Capture(root,new Vector3(302,5.5f,65),22,"02-rail-after.png",60);
            TerraceTownReview.Capture(root,new Vector3(37.2f,16,46.5f),16,"03-slope-after.png",20);
            Debug.Log("RAIL_WIDTH_REVIEW_PASS");
        }
        public static void Verify()
        {
            var profile=AssetDatabase.LoadAssetAtPath<RailWidthProfile>(ProfilePath);
            foreach(var pair in profile.meshes)
            {
                var before=pair.original.vertices;var after=pair.target.vertices;
                if(!pair.original.triangles.SequenceEqual(pair.target.triangles) || before.Length!=after.Length)throw new Exception("铁路拓扑改变。");
                for(int i=0;i<before.Length;i++)if(before[i].y!=after[i].y || float.IsNaN(after[i].x))throw new Exception("铁路高度改变或坐标无效。");
                if(pair.target.name!=Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(pair.target)))throw new Exception("铁路资源名称不一致。");
                if(pair.part=="Ballast") for(int i=0;i<before.Length;i+=12)
                {
                    int cross=CrossIndex(before,i,.92f);
                    if(Mathf.Abs(FlatDistance(after[i],after[i+cross])-.92f*profile.widthScale)>.002f)throw new Exception("路基宽度不正确。");
                    if(Vector3.Distance((before[i]+before[i+cross])*.5f,(after[i]+after[i+cross])*.5f)>.0001f)throw new Exception("铁路中心偏移。");
                }
                if(pair.part=="Steel") for(int i=0;i<before.Length;i+=24)
                {
                    int c1=CrossIndex(before,i,.075f),c2=CrossIndex(before,i+12,.075f);
                    var a=(after[i]+after[i+c1])*.5f;var b=(after[i+12]+after[i+12+c2])*.5f;
                    if(Mathf.Abs(FlatDistance(a,b)-.68f*profile.widthScale)>.002f)throw new Exception("钢轨间距不正确。");
                }
                if(pair.part=="Sleepers") for(int i=0;i<before.Length;i+=24)
                {
                    float width=Mathf.Max(FlatDistance(after[i],after[i+1]),FlatDistance(after[i],after[i+3]));
                    if(Mathf.Abs(width-.88f*profile.widthScale)>.002f)throw new Exception("枕木宽度不正确。");
                }
            }
            foreach(var file in Directory.GetFiles("Assets/Art/TerraceTown9445/Meshes","Scene*.asset"))
                if(AssetDatabase.LoadAssetAtPath<Mesh>(file).name!=Path.GetFileNameWithoutExtension(file))throw new Exception("聚落网格命名不一致。");
            var site=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>("Assets/Art/TerraceTown9445/坡台暖院.asset");
            if(!site || site.name!="坡台暖院")throw new Exception("聚落配置重命名未生效。");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            if(!settings.siteAppearances.Contains(site))throw new Exception("重命名后丢失聚落配置引用。");
            Debug.Log("RAIL_WIDTH_AND_ASSET_NAMES_VERIFIED");
        }
    }
}
