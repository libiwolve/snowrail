using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class WildernessStreamingReview
    {
        public const string ScenePath="Assets/Scenes/WildernessStreamingReview.unity";
        public const string Folder="Assets/Art/WildernessStreaming";

        public static void Build()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("请在独立工程建立样段，主工程打开已交付场景即可。");
            if(File.Exists(ScenePath))throw new InvalidOperationException("样段已存在，禁止覆盖已有编辑。");
            EditorSceneManager.OpenScene(WildernessPresentationReview.ScenePath);
            Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/StreamingAssets/WildernessChunks");AssetDatabase.Refresh();
            var detail=Object.FindObjectOfType<MapDetailController>();
            var settings=ScriptableObject.CreateInstance<MapStreamingProfile>();settings.maxResidentChunks=3;settings.maxMeshMiB=12;
            AssetDatabase.CreateAsset(settings,Folder+"/StreamingBudget.asset");
            var visual=Object.Instantiate(detail.profile);visual.name="StreamingDetail";
            AssetDatabase.CreateAsset(visual,Folder+"/StreamingDetail.asset");detail.profile=visual;
            var stream=detail.gameObject.AddComponent<MapStreamController>();stream.profile=settings;stream.detail=detail;
            var chunks=new System.Collections.Generic.List<MapStreamChunk>();
            var sourcePaths=new System.Collections.Generic.List<string>();
            foreach(var patch in detail.patches)
            {
                var renderer=patch.nearRenderer;var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                if(mesh.subMeshCount!=1)throw new InvalidOperationException("样段加载格式仅支持当前单材质树网格。");
                sourcePaths.Add(AssetDatabase.GetAssetPath(mesh));
                string file="Forest"+chunks.Count.ToString("D2")+".bytes";
                Write(mesh,"Assets/StreamingAssets/WildernessChunks/"+file);
                var decoded=MapMeshFile.Read("Assets/StreamingAssets/WildernessChunks/"+file);
                if(!decoded.vertices.SequenceEqual(mesh.vertices)||!decoded.normals.SequenceEqual(mesh.normals)||
                    !decoded.colors.SequenceEqual(mesh.colors32)||!decoded.triangles.SequenceEqual(mesh.triangles)||
                    (mesh.uv.Length>0&&!decoded.uv.SequenceEqual(mesh.uv)))throw new Exception("Mesh payload roundtrip changed geometry");
                var go=new GameObject("Stream chunk "+chunks.Count.ToString("D2"));go.transform.SetParent(renderer.transform.parent,false);
                go.transform.localPosition=renderer.transform.localPosition;go.transform.localRotation=renderer.transform.localRotation;go.transform.localScale=renderer.transform.localScale;
                var chunk=go.AddComponent<MapStreamChunk>();chunk.relativeFile=file;chunk.localBounds=mesh.bounds;
                chunk.meshBytes=mesh.vertexCount*36L+mesh.triangles.Length*4L;chunk.material=renderer.sharedMaterial;chunk.overview=patch.farRenderer;
                patch.stream=chunk;patch.nearRenderer=null;Object.DestroyImmediate(renderer.gameObject);chunks.Add(chunk);
                patch.Show(true,false);
            }
            stream.chunks=chunks.ToArray();detail.observers[0].orthographicSize=80;
            var focus=new GameObject("列车细节观察点（移动它测试加载）");focus.transform.position=chunks[0].WorldBounds.center;
            detail.detailFoci=new[]{focus.transform};
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);AssetDatabase.Refresh();
            var deps=AssetDatabase.GetDependencies(ScenePath,true);
            if(sourcePaths.Any(p=>deps.Contains(p)))throw new Exception("场景仍直接引用三维树网格，不能释放内存。");
            Directory.CreateDirectory("Library/WildernessStreaming");
            File.WriteAllText("Library/WildernessStreaming/build.txt","PASS: no direct near mesh dependencies.\nChunks="+chunks.Count+"\nTotal payload bytes="+chunks.Sum(c=>c.meshBytes));
        }
        static void Write(Mesh mesh,string path)
        {
            var v=mesh.vertices;var n=mesh.normals;var c=mesh.colors32;var t=mesh.triangles;var uv=mesh.uv;
            if(n.Length!=v.Length||c.Length!=v.Length)throw new Exception("Missing vertex attributes");
            using(var writer=new BinaryWriter(File.Create(path)))
            {
                writer.Write(MapMeshFile.Magic);writer.Write(v.Length);writer.Write(t.Length);
                for(int i=0;i<v.Length;i++)
                {
                    writer.Write(v[i].x);writer.Write(v[i].y);writer.Write(v[i].z);writer.Write(n[i].x);writer.Write(n[i].y);writer.Write(n[i].z);
                    writer.Write(c[i].r);writer.Write(c[i].g);writer.Write(c[i].b);writer.Write(c[i].a);
                    writer.Write(uv.Length==v.Length?uv[i].x:0);writer.Write(uv.Length==v.Length?uv[i].y:0);
                }
                foreach(int index in t)writer.Write(index);
            }
        }

        public static void Open()
        {if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}

        public static void Next()
        {
            var stream=Object.FindObjectOfType<MapStreamController>();
            if(!stream||stream.detail.detailFoci.Length==0)throw new InvalidOperationException("请先打开分块加载样段。");
            var focus=stream.detail.detailFoci[0];int i=Array.IndexOf(stream.chunks,stream.chunks.OrderBy(c=>(c.WorldBounds.center-focus.position).sqrMagnitude).First());
            focus.position=stream.chunks[(i+1)%stream.chunks.Length].WorldBounds.center;
        }

        public static void NearView(){View(12);}

        public static void FarView(){View(80);}
        static void View(float size)
        {
            var stream=Object.FindObjectOfType<MapStreamController>();if(!stream)throw new InvalidOperationException("请打开分块加载样段。");
            var camera=stream.detail.observers[0];var focus=stream.detail.detailFoci[0].position;
            camera.orthographicSize=size;camera.transform.position=focus+new Vector3(0,85,-65);camera.transform.LookAt(focus);
        }
    }
    [CustomEditor(typeof(MapStreamController))]
    public sealed class MapStreamInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var stream=(MapStreamController)target;
            EditorGUILayout.LabelField("已加载块",stream.ResidentCount.ToString());
            EditorGUILayout.LabelField("网格数据量（非进程总内存）",(stream.ResidentBytes/1048576f).ToString("F2")+" MiB");
            EditorGUILayout.LabelField("读取或上传中",stream.Loading.ToString());
            EditorGUILayout.LabelField("累计加载 / 释放",stream.Loads+" / "+stream.Releases);
            EditorGUILayout.LabelField("读取失败",stream.Errors.ToString());
            EditorGUILayout.LabelField("上传单步峰值",stream.PeakUploadStepMilliseconds.ToString("F2")+" ms");
            if(Application.isPlaying)Repaint();
        }
    }
}
