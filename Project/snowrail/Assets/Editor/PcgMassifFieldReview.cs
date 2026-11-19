using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Unsaved review of a small DS heightfield; never loads or regenerates the production world.
    public static class PcgMassifFieldReview
    {
        static float[] heights;static int width,depth;
        [Serializable] sealed class View {public string name;public Vector3 position,target;public bool orthographic;public float size;public float fieldOfView=60;}
        [Serializable] sealed class AdditionalViews {public View[] views;}
        [Serializable] sealed class Report {public string scope;public View[] views;public int samples,hexCells;public float maxHeight;}
        public static void Run()
        {
            string output=null;
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-massifReview");
                if(index<0||index+1>=args.Length)throw new Exception("Explicit review folder required.");
                output=args[index+1];Directory.CreateDirectory(output);
                if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)throw new Exception("Graphics required.");
                using(var reader=new BinaryReader(File.OpenRead(Path.Combine(output,"original.f32"))))
                {
                    width=reader.ReadInt32();depth=reader.ReadInt32();
                    if(width!=361||depth!=361)throw new Exception("Unexpected review extent.");
                    heights=new float[width*depth];
                    for(int i=0;i<heights.Length;i++){heights[i]=reader.ReadSingle();if(float.IsNaN(heights[i])||float.IsInfinity(heights[i]))throw new Exception("Nonfinite height.");}
                    if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new Exception("Unexpected payload length.");
                }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var profile=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath));
                profile.chunkCells=32;profile.overviewStride=4;profile.snow=profile.rock=profile.forest=new Color(.55f,.55f,.55f);
                var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new Exception("URP gray material unavailable.");
                var material=new Material(shader);material.SetColor("_BaseColor",new Color(.55f,.55f,.55f));material.SetFloat("_Smoothness",0);
                var camera=new GameObject("Massif review camera").AddComponent<Camera>();camera.enabled=false;
                camera.nearClipPlane=.1f;camera.farClipPlane=2000;camera.fieldOfView=60;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.16f,.20f);
                var light=new GameObject("Massif review sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.15f;
                light.transform.rotation=Quaternion.Euler(38,-45,0);
                var target=new RenderTexture(1600,1000,24);target.Create();camera.targetTexture=target;
                var root=new GameObject("Unsaved massif field");var meshes=new List<Mesh>();
                var views=new[]{
                    new View{name="top",position=new Vector3(180,500,180),target=new Vector3(180,0,180),orthographic=true,size=190},
                    new View{name="oblique",position=new Vector3(430,220,-170),target=new Vector3(180,10,190),orthographic=true,size=145},
                    new View{name="train-south",position=new Vector3(180,Sample(180,90)+2,90),target=new Vector3(180,12,210),size=0},
                    new View{name="train-east",position=new Vector3(355,Sample(355,155)+2,155),target=new Vector3(205,15,205),size=0}};
                string extraViews=Path.Combine(output,"additional-views.json");
                if(File.Exists(extraViews))views=views.Concat(JsonUtility.FromJson<AdditionalViews>(File.ReadAllText(extraViews)).views).ToArray();
                if(views.Any(v=>string.IsNullOrEmpty(v.name)||v.name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||v.fieldOfView<=0||v.fieldOfView>=179)
                    ||views.Select(v=>v.name).Distinct().Count()!=views.Length)throw new Exception("Invalid review cameras.");
                var map=HexMap();
                int modeArg=Array.IndexOf(args,"-massifMode");
                string[] modes=modeArg>=0?new[]{args[modeArg+1]}:new[]{"raw","detail","overview","continuous"};
                foreach(string mode in modes)
                {
                    for(int row=0;row<(mode=="raw"?depth-1:map.Rows);row+=32)
                    for(int col=0;col<(mode=="raw"?width-1:map.Cols);col+=32)
                    {
                        Mesh mesh=mode=="raw"?RawMesh(col,row):mode=="continuous"?Continuous(map,col,row):mode=="detail"?PcgWorldTerrainGeometry.Detail(map,profile,col,row,"Review hex"):
                            PcgWorldTerrainGeometry.Overview(map,profile,col,row,"Review overview");
                        meshes.Add(mesh);var part=new GameObject("Small field chunk");part.transform.SetParent(root.transform,false);
                        part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=material;
                    }
                    foreach(var view in views)
                    {
                        camera.transform.position=view.position;
                        camera.fieldOfView=view.fieldOfView;
                        camera.transform.rotation=Quaternion.LookRotation(view.target-view.position,view.name=="top"?Vector3.forward:Vector3.up);
                        camera.orthographic=view.orthographic;if(view.orthographic)camera.orthographicSize=view.size;
                        camera.Render();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
                        var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();
                        File.WriteAllBytes(Path.Combine(output,mode+"-"+view.name+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);RenderTexture.active=previous;
                    }
                    foreach(var mesh in meshes)Object.DestroyImmediate(mesh);meshes.Clear();
                    while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                }
                File.WriteAllText(Path.Combine(output,modeArg>=0?"continuous-views.json":"views.json"),JsonUtility.ToJson(new Report{scope="Loaded 361x361 1-unit field, provenance in companion audit/control JSON. Captured modes="+string.Join(",",modes)+". 1:1 scale, gray material. Bilinear resampling to actual odd-r hex centres. Continuous candidate changes slope interpolation, not cell-centre heights; water/rail clearance compatibility NOT verified. No world regeneration, publication, saved scene or train simulation.",views=views,samples=heights.Length,hexCells=map.Cells.Length,maxHeight=map.MaxHeight},true));
                camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(material);Object.DestroyImmediate(profile);
                File.WriteAllText(Path.Combine(output,"verified.txt"),"CAPTURED: "+string.Join(",",modes)+"; "+views.Length+" camera views. Input provenance in companion audit/control JSON; visual approval separate. No saved scene or world generation.\n");EditorApplication.Exit(0);
            }
            catch(Exception e){if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static float Sample(float x,float z)
        {
            x=Mathf.Clamp(x,0,width-1);z=Mathf.Clamp(z,0,depth-1);int ix=Mathf.FloorToInt(x),iz=Mathf.FloorToInt(z);
            int nx=Mathf.Min(ix+1,width-1),nz=Mathf.Min(iz+1,depth-1);
            return Mathf.Lerp(Mathf.Lerp(heights[iz*width+ix],heights[iz*width+nx],x-ix),Mathf.Lerp(heights[nz*width+ix],heights[nz*width+nx],x-ix),z-iz);
        }
        static Mesh RawMesh(int col,int row)
        {
            int nx=Mathf.Min(32,width-1-col),nz=Mathf.Min(32,depth-1-row);var vertices=new Vector3[(nx+1)*(nz+1)];var indices=new int[nx*nz*6];
            for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)vertices[z*(nx+1)+x]=new Vector3(col+x,Sample(col+x,row+z),row+z);
            int k=0;for(int z=0;z<nz;z++)for(int x=0;x<nx;x++){int a=z*(nx+1)+x,b=a+nx+1;indices[k++]=a;indices[k++]=b;indices[k++]=b+1;indices[k++]=a;indices[k++]=b+1;indices[k++]=a+1;}
            var mesh=new Mesh{name="Original metre heightfield"};mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static MapData HexMap()
        {
            const int cols=208,rows=241;float cellW=Mathf.Sqrt(3);var cells=new MapCellDto[cols*rows];
            for(int r=0;r<rows;r++)for(int c=0;c<cols;c++)
            {
                var neighbours=new List<int>();float x=(c+(r&1)*.5f)*cellW,z=r*1.5f;
                for(int nr=Mathf.Max(0,r-1);nr<=Mathf.Min(rows-1,r+1);nr++)for(int nc=Mathf.Max(0,c-1);nc<=Mathf.Min(cols-1,c+1);nc++)
                {
                    if(nr==r&&nc==c)continue;float dx=(nc+(nr&1)*.5f)*cellW-x,dz=(nr-r)*1.5f;if(dx*dx+dz*dz<3.01f)neighbours.Add(nr*cols+nc);
                }
                cells[r*cols+c]=new MapCellDto{i=r*cols+c,x=x,z=z,h=Sample(x,z),nb=neighbours.ToArray(),dn=-1,terr=1};
            }
            return new MapData(new MapDataDto{cols=cols,rows=rows,cellW=cellW,relief=40,cells=cells});
        }
        static Mesh Continuous(MapData map,int col,int row)
        {
            return PcgConnectedTerrainGeometry.Detail(map,col,row,32,"Continuous hex-centre candidate");
        }
    }
}
