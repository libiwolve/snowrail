using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class LongJourneyArtReview
    {
        public const string ScenePath="Assets/Scenes/LongJourneyArtFinal.unity";
        public const string Folder="Assets/Art/LongJourneyFinal";
        const string ChunkFolder="Assets/StreamingAssets/WildernessChunks/LongJourneyFinal";

        public static void Build()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("请在独立工程生成，主工程打开已交付预览即可。");
            if(File.Exists(ScenePath)||Directory.Exists(Folder))throw new InvalidOperationException("已有预览资产，禁止覆盖。");
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(ChunkFolder);AssetDatabase.Refresh();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var profile=ScriptableObject.CreateInstance<JourneyArtProfile>();profile.hexSteps=true;
            profile.surveyAnchors=new[]{new Vector2(80,-40),new Vector2(620,40),new Vector2(1180,-90),new Vector2(1540,70),new Vector2(1960,-35),new Vector2(2460,55),new Vector2(2900,10)};
            profile.ridges=new[]{
                Ridge(350,310,470,170,85,-12),Ridge(850,-300,510,160,100,22),
                Ridge(1280,370,390,170,90,-35),Ridge(1640,-350,420,170,100,-35),
                Ridge(2130,340,550,180,120,13),Ridge(2590,-320,430,150,90,-35)};
            // Optional explicit input asset makes the art recipe reusable without editing this builder.
            var args=Environment.GetCommandLineArgs();int input=Array.IndexOf(args,"-journeyProfile");
            if(input>=0)
            {
                if(input+1>=args.Length)throw new ArgumentException("-journeyProfile needs a project-relative asset path");
                var source=AssetDatabase.LoadAssetAtPath<JourneyArtProfile>(args[input+1]);
                if(!source)throw new ArgumentException("Cannot load journey art profile: "+args[input+1]);
                Object.DestroyImmediate(profile);profile=Object.Instantiate(source);
            }
            if(profile.worldSize.x<=0||profile.worldSize.y<=0||profile.chunkSize<=0||profile.terrainStep<=0||profile.treeSpacing<=0||profile.treeHeight<=0||profile.heightStep<=0||profile.surveySpeed<=0)
                throw new ArgumentException("Art profile dimensions, sampling and speed must be positive");
            if(Mathf.Abs(profile.worldSize.x/profile.chunkSize-Mathf.Round(profile.worldSize.x/profile.chunkSize))>.001f ||
                Mathf.Abs(profile.worldSize.y/profile.chunkSize-Mathf.Round(profile.worldSize.y/profile.chunkSize))>.001f)
                throw new ArgumentException("Review world dimensions must be whole multiples of chunkSize");
            if(profile.surveyAnchors==null||profile.surveyAnchors.Length<2 || profile.surveyAnchors.Any(p=>p.x<0||p.x>profile.worldSize.x||Mathf.Abs(p.y)>profile.worldSize.y*.5f))
                throw new ArgumentException("Survey points must be inside the review world");
            if (!profile.dressing)
            {
                var dressing=ScriptableObject.CreateInstance<JourneyDressingProfile>();
                dressing.landmarks=new[]{
                    new JourneyLandmark{id="signal-01",displayName="风口旧信号塔",kind=JourneyLandmarkKind.SignalMast,position=new Vector2(760,-20),yaw=20},
                    new JourneyLandmark{id="line-01",displayName="断裂输电线",kind=JourneyLandmarkKind.BrokenPylons,position=new Vector2(1710,60),yaw=-35},
                    new JourneyLandmark{id="shelter-01",displayName="封雪观测屋",kind=JourneyLandmarkKind.AbandonedShelter,position=new Vector2(2390,80),yaw=15}};
                Save(dressing,"WildernessDressing");profile.dressing=dressing;
            }
            Save(profile,"JourneyArtProfile");
            var budget=ScriptableObject.CreateInstance<MapStreamingProfile>();budget.maxResidentChunks=16;budget.maxMeshMiB=16;budget.prefetchRadius=160;budget.releaseDelay=3;Save(budget,"StreamingBudget");
            var detailProfile=ScriptableObject.CreateInstance<MapDetailProfile>();detailProfile.focusRadius=100;detailProfile.referenceTreeHeight=profile.treeHeight;Save(detailProfile,"ForestDetail");
            var material=new Material(Shader.Find("Snowrail/Journey Art"));Save(material,"SnowAndForest");
            var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(32,-35,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.72f,.78f);
            var overviewMaterial=BakeTree(material);
            var root=new GameObject("长途尺度美术预览（非正式世界）");
            var detail=root.AddComponent<MapDetailController>();detail.profile=detailProfile;detail.refreshedByStreaming=true;
            var stream=root.AddComponent<MapStreamController>();stream.detail=detail;stream.profile=budget;
            var terrainRoot=new GameObject("连续雪原与六条山脊");terrainRoot.transform.SetParent(root.transform);
            var forestRoot=new GameObject("按视觉湿润度草稿分布的林区");forestRoot.transform.SetParent(root.transform);
            var patches=new List<MapDetailPatch>();var chunks=new List<MapStreamChunk>();int treeCount=0,id=0;
            for(float x=0;x<profile.worldSize.x;x+=profile.chunkSize)
            for(float z=-profile.worldSize.y*.5f;z<profile.worldSize.y*.5f;z+=profile.chunkSize,id++)
            {
                string number=id.ToString("D3");
                Emit(JourneyArtGeometry.Terrain(profile,x,z,"Terrain"+number),material,terrainRoot.transform);
                var rocks=JourneyArtDressing.Rocks(profile,x,z,id);
                if(rocks)Emit(rocks,material,terrainRoot.transform);
                var trees=JourneyArtGeometry.Trees(profile,x,z,id);treeCount+=trees.Count;if(trees.Count==0)continue;
                var holder=new GameObject("林区 "+number);holder.transform.SetParent(forestRoot.transform);
                var near=JourneyArtGeometry.Forest(trees,"Forest"+number);
                Write(near,ChunkFolder+"/Forest"+number+".bytes");
                var far=Emit(JourneyArtGeometry.Overview(trees,profile,"Overview"+number),overviewMaterial,holder.transform);
                var chunk=holder.AddComponent<MapStreamChunk>();chunk.relativeFile="LongJourneyFinal/Forest"+number+".bytes";
                chunk.localBounds=near.bounds;chunk.meshBytes=near.vertexCount*36L+near.triangles.Length*4L;chunk.material=material;chunk.overview=far;
                var patch=holder.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=far;patch.Show(true,false);
                Object.DestroyImmediate(near);patches.Add(patch);chunks.Add(chunk);
            }
            JourneyArtDressing.Landmarks(profile,material,root.transform,Folder);
            detail.patches=patches.ToArray();stream.chunks=chunks.ToArray();
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);camera.nearClipPlane=.1f;
            var focus=new GameObject("巡视观察点（不是列车）").transform;
            var preview=root.AddComponent<JourneyArtPreview>();preview.profile=profile;preview.observer=camera;preview.detailFocus=focus;preview.streaming=stream;
            var controls=root.AddComponent<JourneyReviewControls>();controls.preview=preview;
            preview.Configure(profile.BuildSurvey());detail.detailFoci=new[]{focus};detail.observers=new[]{camera};
            PlaceTown("Assets/Art/SettlementGeneration/Generate_Layout_Court.prefab",profile,0,"出发地尺度参照");
            PlaceTown("Assets/Art/SettlementGeneration/Generate_Layout_Street.prefab",profile,profile.surveyAnchors.Length-1,"远方聚落尺度参照");
            preview.view=JourneyArtView.Map;preview.ApplyView();detail.Refresh();
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.Refresh();
            Directory.CreateDirectory("Library/LongJourneyFinal");
            File.WriteAllText("Library/LongJourneyFinal/build.txt",$"ART STUDY ONLY; no train route acceptance.\nWorld={profile.worldSize}\nRidges={profile.ridges.Length}\nTrees={treeCount}\nForestChunks={chunks.Count}\nLength={preview.Length:F3}\nSpeed={profile.surveySpeed}\nNominalSeconds={preview.NominalSeconds:F3}\nPayloadBytes={chunks.Sum(c=>c.meshBytes)}\nLargestChunkBytes={chunks.Max(c=>c.meshBytes)}\n");
        }

        // Explicit independent-art revision; never touches terrain outside this review's asset folder.
        public static void RefineTerrain()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent review project");
            EditorSceneManager.OpenScene(ScenePath);
            var profile=Object.FindObjectOfType<JourneyArtPreview>().profile;int id=0;
            for(float x=0;x<profile.worldSize.x;x+=profile.chunkSize)
            for(float z=-profile.worldSize.y*.5f;z<profile.worldSize.y*.5f;z+=profile.chunkSize,id++)
            {
                string name="Terrain"+id.ToString("D3");
                var asset=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/"+name+".asset");
                if(!asset)throw new InvalidOperationException("Missing terrain art asset "+name);
                var mesh=JourneyArtGeometry.Terrain(profile,x,z,name);EditorUtility.CopySerialized(mesh,asset);
                Object.DestroyImmediate(mesh);EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        static ArtRidge Ridge(float x,float z,float rx,float rz,float h,float angle)=>new ArtRidge{center=new Vector2(x,z),radius=new Vector2(rx,rz),height=h,angle=angle};
        static void Save(Object asset,string name){asset.name=name;AssetDatabase.CreateAsset(asset,Folder+"/"+name+(asset is Material?".mat":".asset"));}
        static MeshRenderer Emit(Mesh mesh,Material material,Transform parent)
        {
            Save(mesh,mesh.name);var go=new GameObject(mesh.name);go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;return renderer;
        }
        static void PlaceTown(string path,JourneyArtProfile profile,int index,string name)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new FileNotFoundException(path);
            var town=(GameObject)PrefabUtility.InstantiatePrefab(prefab);town.name=name;
            var p=profile.surveyAnchors[index];town.transform.position=new Vector3(p.x,profile.SurfaceHeight(p.x,p.y),p.y);
        }
        static void Write(Mesh mesh,string path)
        {
            MapMeshWriter.Write(mesh,path);
        }
        static Material BakeTree(Material sourceMaterial)
        {
            const int size=192;
            var atlas=new Texture2D(size*3,size*2,TextureFormat.RGBA32,false);
            var camera=new GameObject("Bake camera").AddComponent<Camera>();camera.cullingMask=1<<30;camera.orthographic=true;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.aspect=1;
            var rt=RenderTexture.GetTemporary(size,size,24);var active=RenderTexture.active;
            var tile=new Texture2D(size,size,TextureFormat.RGBA32,false);
            string path=Folder+"/TreeAtlas.png";
            try
            {
                for(int variant=0;variant<3;variant++)
                {
                    var mesh=JourneyArtGeometry.TreeModel(variant,"Tree bake");
                    var tree=new GameObject("Tree bake");tree.layer=30;
                    tree.AddComponent<MeshFilter>().sharedMesh=mesh;tree.AddComponent<MeshRenderer>().sharedMaterial=sourceMaterial;
                    for(int mode=0;mode<2;mode++)
                    {
                        camera.orthographicSize=mode==0?2:1.44f;
                        camera.transform.position=mode==0?new Vector3(0,2,-20):new Vector3(0,20,0);
                        camera.transform.rotation=Quaternion.Euler(90,0,0);
                        if(mode==0)camera.transform.LookAt(new Vector3(0,2,0));
                        camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                        tile.ReadPixels(new Rect(0,0,size,size),0,0);tile.Apply();
                        atlas.SetPixels(variant*size,mode*size,size,size,tile.GetPixels());
                    }
                    Object.DestroyImmediate(tree);Object.DestroyImmediate(mesh);
                }
                atlas.Apply();File.WriteAllBytes(path,atlas.EncodeToPNG());
            }
            finally{camera.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tile);Object.DestroyImmediate(atlas);Object.DestroyImmediate(camera.gameObject);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
            var material=new Material(Shader.Find("Snowrail/Journey Forest Proxy"));material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);Save(material,"ForestOverview");return material;
        }

        public static void Open(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()){EditorSceneManager.OpenScene(ScenePath);Select();}}

        public static void Select(){var preview=Object.FindObjectOfType<JourneyArtPreview>();if(preview)Selection.activeGameObject=preview.gameObject;}
    }

    [CustomEditor(typeof(JourneyArtPreview))]
    public sealed class JourneyArtPreviewInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var p=(JourneyArtPreview)target;
            EditorGUILayout.HelpBox("美术尺度巡视路径，不是正式铁路。默认1倍速；加速只供查看。布局参数需要重新烘焙，巡视速度可直接调整。",MessageType.Info);
            EditorGUILayout.LabelField("原速预计用时",TimeSpan.FromSeconds(p.NominalSeconds).ToString(@"mm\:ss"));
            EditorGUI.BeginChangeCheck();float t=EditorGUILayout.Slider("巡视进度",p.Length>0?p.Distance/p.Length:0,0,1);
            if(EditorGUI.EndChangeCheck())p.Seek(t);
            if(GUILayout.Button(p.paused?"继续巡视":"暂停巡视"))p.paused=!p.paused;
            GUILayout.BeginHorizontal();
            foreach(JourneyArtView view in Enum.GetValues(typeof(JourneyArtView)))
                if(GUILayout.Button(view==JourneyArtView.Ground?"地面":view==JourneyArtView.Map?"沙盘":"总览")){p.view=view;p.ApplyView();}
            GUILayout.EndHorizontal();
            if(!Application.isPlaying)p.ApplyView();else Repaint();
        }
    }
}
