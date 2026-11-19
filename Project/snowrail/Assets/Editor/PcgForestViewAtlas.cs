using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    // The RGB and depth arrays have identical coverage and independent mip chains per view.
    // Depth is relative to the centre of the tree, so all angles can share the existing root quad.
    public static class PcgForestViewAtlas
    {
        public const string Folder="Assets/LocalSandboxCache/ForestAngleAtlas";
        public const string MaterialPath=Folder+"/ForestAngles.mat";
        public static Material Bake(PcgForestProfile profile,string folder=Folder){
            string materialPath=folder+"/ForestAngles.mat";
            if(File.Exists(materialPath))throw new IOException("Use the existing atlas or a new output folder.");
            const int size=96,views=168;
            int palettes=profile.palette?profile.palette.entries.Length+1:1;float h=profile.referenceHeight, span=h*1.3f;
            bool shaped=profile.palette&&profile.palette.useBiomeShapes;
            var center=Vector3.up*(h*.5f);var root=new GameObject("Isolated atlas tree");root.layer=30;
            var filter=root.AddComponent<MeshFilter>();var renderer=root.AddComponent<MeshRenderer>();
            var camera=new GameObject("Angle atlas capture").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;
            camera.cullingMask=1<<30;camera.orthographicSize=span*.5f;camera.aspect=1;camera.allowHDR=false;camera.allowMSAA=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
            var rt=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var prev=RenderTexture.active;camera.targetTexture=rt;
            var read=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            var rgb=new Texture2DArray(size,size,views*palettes,TextureFormat.RGBA32,true,true){name="TreeViews",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var depths=new Texture2DArray(size,size,views*(shaped?palettes:1),TextureFormat.R8,true,true){name="TreeDepths",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var normals=profile.relightOverview?new Texture2DArray(size,size,views*palettes,TextureFormat.RGBA32,true,true){name="TreeNormals",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear}:null;
            var captureShader=Shader.Find("Hidden/Snowrail/Tree depth capture");var shader=Shader.Find("Snowrail/Journey Forest Angle Atlas");
            if(!shader||!shader.isSupported||!captureShader||!captureShader.isSupported)throw new InvalidOperationException("Unsupported atlas shaders.");
            var depthMat=new Material(captureShader);depthMat.SetVector("_BakeCenter",center);
            var surfaceShader=Shader.Find("Hidden/Snowrail/Tree surface capture");
            if(normals&&(!surfaceShader||!surfaceShader.isSupported))throw new InvalidOperationException("Tree surface capture unsupported");
            var surfaceMat=normals?new Material(surfaceShader):null;
            try{
                for(int palette=0;palette<palettes;palette++)for(int v=0;v<3;v++){
                    filter.sharedMesh=profile.palette?profile.palette.Model(palette,v,profile.variants):profile.variants[v];
                    for(int p=0;p<7;p++)for(int a=0;a<8;a++){
                        float yaw=a*Mathf.PI*.25f,angle=p*Mathf.PI/12;
                        Vector3 eye=new Vector3(Mathf.Sin(yaw)*Mathf.Cos(angle),Mathf.Sin(angle),-Mathf.Cos(yaw)*Mathf.Cos(angle));
                        var right=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));var up=Vector3.Cross(-eye,right);
                        camera.transform.SetPositionAndRotation(center+eye*20,Quaternion.LookRotation(-eye,up));
                        if(surfaceMat)surfaceMat.SetFloat("_Normals",0);
                        renderer.sharedMaterial=surfaceMat?surfaceMat:profile.nearMaterial;var colors=Pixels();
                        Color32[] normalPixels=null;
                        if(surfaceMat){surfaceMat.SetFloat("_Normals",1);normalPixels=Pixels();}
                        depthMat.SetVector("_BakeEye",new Vector4(eye.x,eye.y,eye.z,1/span));
                        renderer.sharedMaterial=depthMat;var values=Pixels();int count=0;var data=new byte[size*size];
                        for(int i=0;i<values.Length;i++){
                            data[i]=values[i].r;if(data[i]==0){colors[i]=default;if(normalPixels!=null)normalPixels[i]=default;}
                            else{colors[i].a=255;count++;if(data[i]>=254)throw new Exception("Clipped depth");}
                        }
                        if(count<30||count>size*size*.85f)throw new Exception("Empty or unclipped depth mask: "+count);
                        int slice=v*56+p*8+a;
                        rgb.SetPixels32(colors,palette*views+slice,0);if(shaped||palette==0)depths.SetPixelData(data,0,(shaped?palette*views:0)+slice);
                        if(normals)normals.SetPixels32(normalPixels,palette*views+slice,0);
                    }
                }
                rgb.Apply(true,true);depths.Apply(true,true);
                if(normals)normals.Apply(true,true);
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(rgb,folder+"/TreeViews.asset");AssetDatabase.CreateAsset(depths,folder+"/TreeDepths.asset");
                var mat=new Material(shader){name="ForestAngles"};mat.SetTexture("_Views",rgb);mat.SetTexture("_Depths",depths);
                if(normals){AssetDatabase.CreateAsset(normals,folder+"/TreeNormals.asset");mat.SetTexture("_Normals",normals);mat.SetFloat("_Relight",1);}
                mat.SetFloat("_PaletteDepths",shaped?1:0);mat.SetFloat("_TreeTintEnabled",profile.colorVariation!=Vector2.zero?1:0);
                AssetDatabase.CreateAsset(mat,materialPath);AssetDatabase.SaveAssets();return mat;
            }finally{camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(root);Object.DestroyImmediate(read);Object.DestroyImmediate(depthMat);if(surfaceMat)Object.DestroyImmediate(surfaceMat);}
            Color32[] Pixels(){camera.Render();RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,size,size),0,0,false);read.Apply(false);return read.GetPixels32();}
        }
    }
}

