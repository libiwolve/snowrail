using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgSnowReliefArt
    {
        public const string Folder="Assets/LocalSandboxCache/EastSnowRelief";
        public const string ScenePath=Folder+"/EastSnowRelief.unity";
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_RELIEF_ART");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||File.Exists(ScenePath))throw new Exception("Fresh independent art output required");
                var scene=EditorSceneManager.OpenScene(PcgEasternSnowLandscape.ScenePath);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/EasternSnowLandscape/SnowLandscape.asset");
                var map=p.world.mapSource.Load();
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var mat=Paint(map,p.sharedSurface);
                var recipe=Object.Instantiate(p);recipe.name="WindSnowLandscape";recipe.terrainMaterial=mat;AssetDatabase.CreateAsset(recipe,Folder+"/WindSnowLandscape.asset");
                var mountain=GameObject.Find("东岭 · 雪地与成片树林");
                foreach(var m in mountain.GetComponentsInChildren<MeshRenderer>())if(m.name.StartsWith("EastSnow"))m.sharedMaterial=mat;
                var camera=GameObject.Find("东岭画面").GetComponent<Camera>();
                void Pose(Vector3 focus,Vector3 offset,float scale,bool ortho){camera.orthographic=ortho;if(ortho)camera.orthographicSize=scale;else camera.fieldOfView=scale;camera.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));}
                var eye=new Vector3(1833.1396f,7.9114f,535.7837f);var side=new Vector3(-.85658f,.012f,.51601f).normalized;
                Pose(eye+side*75,-side*75,54,false);PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,"train-window.png"));
                Pose(new Vector3(1810,13,574),new Vector3(55,104,-104),84,true);PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,"east-ridge.png"));
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Cannot save art scene");
                AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(output,"saved.txt"),ScenePath);EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        // Sample real G1c heights over several metres. R/G are gradients and B is local shelter.
        // The mask tapers around low shore terrain and the edge of the art-directed ridge.
        static Material Paint(MapData map,PcgTerrainSurfaceProfile region){
            var tex=PaintField(map,region,Folder,6.8f,11.5f);
            var sh=Shader.Find("Snowrail/Snow relief");if(!sh||ShaderUtil.ShaderHasError(sh))throw new Exception("Snow relief shader unavailable");
            var mat=new Material(sh){name="Windward snow"};mat.SetTexture("_Shape",tex);
            mat.SetVector("_FieldRect",new Vector4(region.regionCentre.x-tex.width*.5f,region.regionCentre.y-tex.height*.5f,tex.width,tex.height));AssetDatabase.CreateAsset(mat,Folder+"/EasternSnow.mat");return mat;
        }
        internal static Texture2D PaintField(MapData map,PcgTerrainSurfaceProfile region,string folder,float foot,float shoulder){
            const int w=384,h=352;float x0=region.regionCentre.x-w*.5f,z0=region.regionCentre.y-h*.5f;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true,true){name="EasternSlopeField",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            float Height(float x,float z){
                float row=(z-map.Cells[0].Z)/1.5f;int r=Mathf.Clamp(Mathf.FloorToInt(row),0,map.Rows-2);
                float Row(int rr){float col=(x-map.Cells[rr*map.Cols].X)/map.CellW;int c=Mathf.Clamp(Mathf.FloorToInt(col),0,map.Cols-2);return Mathf.Lerp(map.Cells[rr*map.Cols+c].Height,map.Cells[rr*map.Cols+c+1].Height,col-c);}
                return Mathf.Lerp(Row(r),Row(r+1),row-r);
            }
            var colors=new Color32[w*h];
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                float x=x0+i+.5f,z=z0+j+.5f,y=Height(x,z);
                float dx=.63f*(Height(x+3,z)-Height(x-3,z))/6+.37f*(Height(x+9,z)-Height(x-9,z))/18;
                float dz=.63f*(Height(x,z+3)-Height(x,z-3))/6+.37f*(Height(x,z+9)-Height(x,z-9))/18;
                float bowl=(Height(x+9,z)+Height(x-9,z)+Height(x,z+9)+Height(x,z-9))*.25f-y;
                float d=Vector2.Distance(new Vector2(x,z),region.regionCentre);
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(region.regionOuterRadius,region.regionInnerRadius,d))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(foot,shoulder,y));
                if(PcgWorldTerrainGeometry.SampleCell(map,x,z).HasWater)blend=0;
                colors[j*w+i]=new Color(Mathf.Clamp01(.5f+dx/3.2f),Mathf.Clamp01(.5f+dz/3.2f),Mathf.Clamp01(.5f+bowl*.18f),blend);
            }
            tex.SetPixels32(colors);tex.Apply(true,true);AssetDatabase.CreateAsset(tex,folder+"/EasternSlopeField.asset");return tex;
        }
    }
}
