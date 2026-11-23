using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowrail.ArtTools
{
    // Isolated art-review workflow. Never regenerates or saves SandboxMap.
    public static class RiverbendTownTools
    {
        const string Root = "Assets/Art/RiverbendTown";
        const string ScenePath = "Assets/Scenes/RiverbendTownReview.unity";
        const string PrefabPath = Root + "/RiverbendTown.prefab";
        [Serializable] class Swatch { public string name; public float[] color; public float[] emission; }
        [Serializable] class Palette { public Swatch[] materials; }

        [MenuItem("Snowrail/Art/Open Riverbend Review")]
        public static void OpenReview()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Snowrail/Art/Place Riverbend at Scene View Center")]
        public static void Place()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) throw new InvalidOperationException("Build Riverbend assets first.");
            var town = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(town, "Place Riverbend town");
            town.transform.position = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            Selection.activeGameObject = town;
            EditorSceneManager.MarkSceneDirty(town.scene);
        }

        [MenuItem("Snowrail/Art/Rebuild Riverbend Review Assets")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var palette = JsonUtility.FromJson<Palette>(File.ReadAllText(Root + "/palette.json"));
            var albedo = WriteAtlas(palette, false);
            var emission = WriteAtlas(palette, true);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader unavailable.");
            string matPath = Root + "/Materials/RiverbendPalette.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = shader;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_Metallic", 0);
            mat.SetFloat("_Smoothness", .18f);
            mat.SetFloat("_Cull", 0); // thin roof snow, boards and ground ribbons are intentional
            mat.SetColor("_EmissionColor", Color.white);
            mat.SetTexture("_EmissionMap", emission);
            mat.EnableKeyword("_EMISSION");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            ImportModel("Town", mat);
            ImportModel("Context", mat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("RiverbendTown");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/RiverbendTown.fbx"));
            model.name = "Buildings and lanes";
            model.transform.SetParent(root.transform, false);
            var origin = Find(model, "Anchor_Origin").position;
            model.transform.position -= origin;
            var east = (Find(model, "Anchor_East").position - Find(model, "Anchor_Origin").position).normalized;
            var north = (Find(model, "Anchor_North").position - Find(model, "Anchor_Origin").position).normalized;
            var up = (Find(model, "Anchor_Up").position - Find(model, "Anchor_Origin").position).normalized;
            if (Vector3.Dot(up, Vector3.up) < .99f) throw new InvalidOperationException("FBX up-axis conversion failed.");
            // Convert to a consistent Unity frame using measured FBX anchors.
            var axisCorrection = Quaternion.Inverse(Quaternion.LookRotation(north, up));
            model.transform.rotation = axisCorrection;
            model.transform.position = -(axisCorrection * origin);
            // Keep the reusable prefab root at identity; corrections belong to its FBX child.
            east = axisCorrection * east;
            north = axisCorrection * north;
            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            var town = (GameObject)PrefabUtility.InstantiatePrefab(saved);
            var context = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/RiverbendContext.fbx"));
            context.name = "REVIEW ONLY - ground river railway forest";
            context.transform.rotation = axisCorrection;
            context.transform.position = -(axisCorrection * origin);
            Vector3 P(float x, float y, float z) { return east*x + north*y + Vector3.up*(z-.32f); }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.60f,.68f,.75f);
            RenderSettings.ambientEquatorColor = new Color(.42f,.47f,.50f);
            RenderSettings.ambientGroundColor = new Color(.24f,.25f,.26f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.fog = false;
            var light = new GameObject("Winter sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1,.91f,.79f); light.intensity = 1.2f;
            light.transform.rotation = Quaternion.LookRotation(-P(-12,-16,28).normalized, Vector3.up);
            light.shadows = LightShadows.Soft; light.shadowBias = .025f; light.shadowNormalBias = .12f;
            RenderSettings.sun = light;
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true; cam.orthographicSize = 12f;
            cam.nearClipPlane = .1f; cam.farClipPlane = 150;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.19f,.24f,.28f);
            cam.allowHDR = true; cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; data.renderShadows = true;
            var target = P(-2,1.3f,1.2f);
            cam.transform.position = target + (P(22,-32,35)-target)*.60f;
            cam.transform.LookAt(target);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../美术/河湾暖站-v01"));
            Directory.CreateDirectory(outDir);
            Capture(cam, Path.Combine(outDir,"04-unity-town.png"));
            cam.orthographicSize = 6.0f;
            target = P(-3,2.2f,1.8f);
            cam.transform.position = target + (P(10,-18,16)-target)*.85f;
            cam.transform.LookAt(target);
            Capture(cam, Path.Combine(outDir,"05-unity-detail.png"));
            // Reopen the saved overview, so the delivered scene matches the main screenshot.
            EditorSceneManager.OpenScene(ScenePath);
            Verify();
            Debug.Log("RIVERBEND_BUILD_COMPLETE " + ScenePath);
        }

        static Transform Find(GameObject model, string name)
        {
            return model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        }
        static Texture2D WriteAtlas(Palette palette, bool emission)
        {
            const int size=128, tile=16;
            var tex = new Texture2D(size,size,TextureFormat.RGBA32,false);
            var colors = new Color[size*size];
            for (int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                int index=(y/tile)*8+x/tile;
                var values=index<palette.materials.Length ? (emission?palette.materials[index].emission:palette.materials[index].color) : null;
                colors[y*size+x]=values==null?Color.black:new Color(values[0],values[1],values[2],1).gamma;
            }
            tex.SetPixels(colors); tex.Apply();
            string path=Root+"/Materials/"+(emission?"Emission":"Albedo")+"Palette.png";
            File.WriteAllBytes(path,tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=true; importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Point; importer.wrapMode=TextureWrapMode.Clamp;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void ImportModel(string name, Material mat)
        {
            string path=Root+"/Models/Riverbend"+name+".fbx";
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale=1; importer.useFileScale=true;
            importer.importCameras=false; importer.importLights=false; importer.importAnimation=false;
            importer.isReadable=false; importer.addCollider=false;
            importer.importNormals=ModelImporterNormals.Import;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"Riverbend_Palette"),mat);
            importer.SaveAndReimport();
        }
        static void Capture(Camera cam, string path)
        {
            var rt = new RenderTexture(1500,1100,24,RenderTextureFormat.ARGB32);
            rt.antiAliasing=1; rt.Create();
            var old=RenderTexture.active;
            try
            {
                cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0); tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            }
            finally { cam.targetTexture=null; RenderTexture.active=old; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }

        public static void Verify()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(!prefab) throw new InvalidOperationException("Town prefab missing.");
            if(Quaternion.Angle(prefab.transform.rotation, Quaternion.identity)>.01f)
                throw new InvalidOperationException("Prefab root must have zero rotation.");
            var renderers=prefab.GetComponentsInChildren<MeshRenderer>(true);
            int triangles=0;
            Bounds bounds=new Bounds(); bool first=true;
            foreach(var r in renderers)
            {
                if(r.sharedMaterials.Length!=1 || !r.sharedMaterial || r.sharedMaterial.shader.name!="Universal Render Pipeline/Lit")
                    throw new InvalidOperationException("Unexpected material on "+r.name);
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh) throw new InvalidOperationException("Missing mesh on "+r.name);
                triangles+=(int)mesh.GetIndexCount(0)/3;
                if(first) { bounds=r.bounds; first=false; } else bounds.Encapsulate(r.bounds);
            }
            if(renderers.Length!=25 || triangles<10000 || triangles>50000)
                throw new InvalidOperationException("Unexpected town geometry count.");
            if(bounds.size.x<10 || bounds.size.x>40 || bounds.size.y<3 || bounds.size.y>12)
                throw new InvalidOperationException("Unexpected town world scale: "+bounds.size);
            string report="Unity "+Application.unityVersion+"\nPrefab: "+PrefabPath+"\nModules: "+renderers.Length+
                "\nTriangles: "+triangles+"\nBounds: "+bounds.size+"\nShared URP materials: 1\n"+
                "Scene: "+ScenePath+"\nPipeline: "+GraphicsSettings.currentRenderPipeline+"\n"+
                string.Join("\n",prefab.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Anchor_")).Select(t=>t.name+": "+t.position));
            File.WriteAllText(Root+"/unity-verification.txt",report);
            AssetDatabase.Refresh();
            Debug.Log("RIVERBEND_VERIFIED\n"+report);
        }
    }
}
