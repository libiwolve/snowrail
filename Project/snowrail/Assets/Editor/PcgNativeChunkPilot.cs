using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

// Independent pilot: a disk-native, engine-owned mesh load for two actual PCG chunks.
public static class PcgNativeChunkPilot
{
    static readonly string[] sources={"P1TerrainLocal/Terrain0040","P1ForestLocal/Forest0215"};
    const string AssetsFolder="Assets/P1NativeChunkPilot";
    static string output;static int current;
    static AssetBundleCreateRequest opening;static AssetBundleRequest loading;static AssetBundle bundle;
    static Camera camera;static MeshFilter filter;static RenderTexture rt;static double start;
    static readonly List<string> results=new List<string>();
    static string Code=>Path.GetFileName(sources[current]).ToLowerInvariant();
    static string HandlePath(string k)=>Path.Combine(Application.streamingAssetsPath,"WildernessChunks",k+".bytes");
    internal static Mesh FromPayload(MapMeshFile data,string name)
    {
        using(var upload=new MapMeshUpload(data,name)){
            while(upload.NextStage!="gpu upload")if(upload.Step())throw new Exception("Unexpected mesh phase.");
            return upload.Take();
        }
    }
    public static void Run()
    {
        try{
            output=Environment.GetEnvironmentVariable("P1_CHUNK_PILOT");
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent graphics Editor required.");
            Directory.CreateDirectory(output);
            if(!File.Exists(Path.Combine(output,"bundles","bundles"))){
            if(!AssetDatabase.IsValidFolder(AssetsFolder))AssetDatabase.CreateFolder("Assets","P1NativeChunkPilot");
            var builds=new List<AssetBundleBuild>();
            foreach(string k in sources){
                string id=Path.GetFileName(k).ToLowerInvariant(),path=AssetsFolder+"/"+id+".asset";
                var mesh=FromPayload(MapMeshFile.Read(HandlePath(k)),id);
                var serialized=new SerializedObject(mesh);var readable=serialized.FindProperty("m_IsReadable");
                if(readable==null)throw new Exception("Missing CPU readability property.");
                readable.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();
                if(AssetDatabase.LoadMainAssetAtPath(path)){
                    if(Environment.GetEnvironmentVariable("P1_CHUNK_BAKE_EXISTING")!="1")throw new Exception("Pilot asset already exists: "+path);
                    Object.DestroyImmediate(mesh);
                }else AssetDatabase.CreateAsset(mesh,path);
                builds.Add(new AssetBundleBuild{assetBundleName=id,assetNames=new[]{path},addressableNames=new[]{id}});
            }
            AssetDatabase.SaveAssets();
            string bundles=Path.Combine(output,"bundles");Directory.CreateDirectory(bundles);
            var manifest=BuildPipeline.BuildAssetBundles(bundles,builds.ToArray(),BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.StandaloneWindows64);
            if(!manifest||manifest.GetAllAssetBundles().Length!=sources.Length)throw new Exception("Bundle build failed.");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            camera=new GameObject("Camera").AddComponent<Camera>();
            rt=new RenderTexture(640,480,24);rt.Create();camera.targetTexture=rt;camera.orthographic=true;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.08f,.12f);camera.nearClipPlane=.01f;camera.farClipPlane=10000;
            var go=new GameObject("Pilot mesh");filter=go.AddComponent<MeshFilter>();
            var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.color=new Color(.7f,.6f,.5f);
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            Open();EditorApplication.update+=Poll;
        }catch(Exception e){Fail(e);}
    }
    static void Open(){opening=AssetBundle.LoadFromFileAsync(Path.Combine(output,"bundles",Code));start=EditorApplication.timeSinceStartup;}
    static void Poll()
    {
        try{
            if(EditorApplication.timeSinceStartup-start>90)throw new Exception("Native load timeout");
            if(opening!=null){
                if(!opening.isDone)return;bundle=opening.assetBundle;opening=null;
                if(!bundle)throw new Exception("Bundle failed to open.");
                loading=bundle.LoadAssetAsync<Mesh>(Code);return;
            }
            if(!loading.isDone)return;
            Mesh mesh=loading.asset as Mesh;loading=null;
            if(!mesh||mesh.isReadable)throw new Exception("Native read-only mesh was not loaded.");
            var data=MapMeshFile.Read(HandlePath(sources[current]));var reference=FromPayload(data,Code+" reference");
            if(mesh.vertexCount!=reference.vertexCount||mesh.bounds!=reference.bounds||mesh.subMeshCount!=1||mesh.GetIndexCount(0)!=data.triangles.Length)throw new Exception("Changed mesh ranges.");
            reference.UploadMeshData(false);
            string layout(Mesh m)=>m.indexFormat+" / "+string.Join(",",m.GetVertexAttributes().Select(a=>a.attribute+":"+a.format+"x"+a.dimension+"#"+a.stream));
            File.WriteAllText(Path.Combine(output,Code+"-layouts.txt"),layout(reference)+"\n"+layout(mesh));
            var referenceGeometry=AttributeHash(reference);var nativeGeometry=AttributeHash(mesh);
            var bounds=mesh.bounds;camera.orthographicSize=Mathf.Max(1,bounds.extents.magnitude*1.03f);
            camera.transform.position=bounds.center+new Vector3(.38f,1,-.8f).normalized*(bounds.extents.magnitude*3+10);camera.transform.LookAt(bounds.center);
            filter.sharedMesh=null;var clear=Capture();filter.sharedMesh=reference;var a=Capture();filter.sharedMesh=mesh;var b=Capture();
            bool samePixels=a.SequenceEqual(b)&&!a.SequenceEqual(clear);
            File.WriteAllText(Path.Combine(output,Code+"-compare.txt"),"Expanded triangle attributes (indices resolved): "+referenceGeometry+" / "+nativeGeometry+"\nNonempty pixels identical: "+samePixels);
            if(!samePixels||referenceGeometry!=nativeGeometry)throw new Exception("Rendered pixels or triangle attributes differ: "+Code);
            filter.sharedMesh=null;Object.DestroyImmediate(reference);bundle.Unload(true);bundle=null;
            if(mesh)throw new Exception("Native mesh survived bundle eviction.");
            results.Add(Code+" vertices="+data.vertices.Length+" indices="+data.triangles.Length+" exact arrays+visible pixels+release PASS");
            if(++current<sources.Length){Open();return;}
            EditorApplication.update-=Poll;File.WriteAllLines(Path.Combine(output,"verified.txt"),results);EditorApplication.Exit(0);
        }catch(Exception e){Fail(e);}
    }
    static byte[] Capture()
    {
        camera.Render();camera.Render();var prev=RenderTexture.active;RenderTexture.active=rt;
        var img=new Texture2D(640,480,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,640,480),0,0);img.Apply();
        var bytes=img.GetRawTextureData<byte>().ToArray();Object.DestroyImmediate(img);RenderTexture.active=prev;return bytes;
    }
    static byte[] ReadGpu(GraphicsBuffer a)
    {
        if(a==null||!a.IsValid())throw new Exception("Missing native GPU buffer.");
        var read=AsyncGPUReadback.Request(a);read.WaitForCompletion();
        if(read.hasError)throw new Exception("GPU readback failed.");return read.GetData<byte>().ToArray();
    }
    internal static string AttributeHash(Mesh m)
    {
        var attrs=m.GetVertexAttributes().OrderBy(a=>a.attribute).ToArray();var streams=new byte[m.vertexBufferCount][];
        for(int i=0;i<streams.Length;i++)using(var b=m.GetVertexBuffer(i))streams[i]=ReadGpu(b);
        byte[] indices;using(var b=m.GetIndexBuffer())indices=ReadGpu(b);
        using(var raw=new MemoryStream()){
            for(int j=0;j<m.GetIndexCount(0);j++){
                int index=m.indexFormat==IndexFormat.UInt32?BitConverter.ToInt32(indices,j*4):BitConverter.ToUInt16(indices,j*2);
                foreach(var a in attrs){
                    int n=a.format==VertexAttributeFormat.Float32?4:a.format==VertexAttributeFormat.UNorm8?1:0;
                    if(n==0)throw new Exception("Unexpected packed format: "+a.format);
                    raw.Write(streams[a.stream],m.GetVertexBufferStride(a.stream)*index+m.GetVertexAttributeOffset(a.attribute),n*a.dimension);
                }
            }
            raw.Position=0;using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(raw));
        }
    }
    static void Fail(Exception e){EditorApplication.update-=Poll;if(output!=null)File.WriteAllText(Path.Combine(output,"failed.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
}
