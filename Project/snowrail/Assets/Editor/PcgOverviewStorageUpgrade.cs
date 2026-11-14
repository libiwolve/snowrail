using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgOverviewStorageUpgrade
    {
        const string Asset="Assets/LocalP1World/SharedSurface/Overview.asset";
        [Serializable] sealed class Result { public int meshes,vertices; public long beforeBytes,afterBytes; public string backup; public bool imagesEqual; }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_OVERVIEW_STORAGE");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent output required.");
                Directory.CreateDirectory(output);EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                if(!presentation||!presentation.terrainMaterial||presentation.terrainMaterial.shader.name!="Snowrail/Journey Art")throw new Exception("Only the current position/normal/color terrain shader may omit UV.");
                var terrain=Object.FindObjectsOfType<MapStreamController>().Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SharedSurface/Terrain",StringComparison.Ordinal)));
                var meshes=AssetDatabase.LoadAllAssetsAtPath(Asset).OfType<Mesh>().ToArray();
                if(meshes.Length!=terrain.chunks.Length||terrain.chunks.Any(c=>!meshes.Contains(c.overview.GetComponent<MeshFilter>().sharedMesh)))throw new Exception("Saved terrain mesh set mismatch.");
                foreach(var layer in Object.FindObjectsOfType<MapStreamController>()){layer.enabled=false;layer.detail.enabled=false;foreach(var c in layer.chunks)c.overview.enabled=true;}
                var camera=Camera.main;camera.orthographic=true;camera.orthographicSize=55;
                var focus=terrain.chunks.Single(c=>c.relativeFile.EndsWith("Terrain0198.bytes",StringComparison.Ordinal)).WorldBounds.center;
                camera.transform.position=focus+new Vector3(45,75,-70);camera.transform.LookAt(focus);
                var result=new Result{backup=Path.GetFullPath("../.unity-riverbend-sandbox-backups/overview-storage-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"))};
                Directory.CreateDirectory(result.backup);File.Copy(Asset,Path.Combine(result.backup,"Overview.asset"));File.Copy(Asset+".meta",Path.Combine(result.backup,"Overview.asset.meta"));
                var before=Capture(camera);File.WriteAllBytes(Path.Combine(output,"before.png"),before);
                foreach(var mesh in meshes)
                {
                    var vertices=mesh.vertices;var normals=mesh.normals;var colors=mesh.colors32;var triangles=mesh.triangles;var bounds=mesh.bounds;
                    if(mesh.uv.Length!=mesh.vertexCount)throw new Exception("Mesh already packed or has unexpected layout: "+mesh.name);
                    result.beforeBytes+=PcgTerrainMeshAppearance.Payload(mesh);
                    mesh.SetUVs(0,new List<Vector2>());
                    if(!vertices.SequenceEqual(mesh.vertices)||!normals.SequenceEqual(mesh.normals)||!colors.SequenceEqual(mesh.colors32)||!triangles.SequenceEqual(mesh.triangles)||mesh.bounds!=bounds)
                        throw new Exception("Removing unused UV changed rendered attributes: "+mesh.name);
                    result.afterBytes+=PcgTerrainMeshAppearance.Payload(mesh);result.vertices+=mesh.vertexCount;result.meshes++;EditorUtility.SetDirty(mesh);
                }
                var after=Capture(camera);File.WriteAllBytes(Path.Combine(output,"after.png"),after);result.imagesEqual=before.SequenceEqual(after);
                if(!result.imagesEqual)throw new Exception("Far terrain actual render changed after removing unused UV.");
                AssetDatabase.SaveAssets();
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(result,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"PASS: all saved terrain overview meshes preserve positions/normals/colors/indices/bounds; actual far-view PNG bytes identical after UV removal. Saved existing assets in place; no scene save, PCG generation or forest rebuild. Payload is vertex/index storage, not total process memory.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static byte[] Capture(Camera camera)
        {
            var target=RenderTexture.GetTemporary(1280,800,24);var previous=RenderTexture.active;var texture=new Texture2D(1280,800,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1280,800),0,0);texture.Apply();return texture.EncodeToPNG();}
            finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);}
        }
    }
}
