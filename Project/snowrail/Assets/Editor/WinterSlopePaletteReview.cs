using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class WinterSlopePaletteReview
    {
        const string Folder="Assets/Art/WinterMountainSnow";
        public static void Build()
        {
            try
            {
                // Existing authored settings are reusable; never overwrite a hand-edited palette.
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Folder+"/Presentation.asset");
                if(!p)
                {
                    if(Directory.Exists(Folder))throw new IOException("山坡配方目录已存在但缺少完整配方，请检查后继续。");
                    Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                    var palette=ScriptableObject.CreateInstance<PcgTerrainSlopePalette>();
                    AssetDatabase.CreateAsset(palette,Folder+"/SnowAndRock.asset");
                    var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterSettledStations/Presentation.asset");
                    if(!source)throw new InvalidOperationException("缺少双站源配方。");
                    p=UnityEngine.Object.Instantiate(source);p.slopePalette=palette;
                    AssetDatabase.CreateAsset(p,Folder+"/Presentation.asset");AssetDatabase.SaveAssets();
                }
                if(!p.slopePalette)throw new InvalidOperationException("山坡表现配方未连接积雪与裸岩配置。");
                p.slopePalette.Validate();
                Environment.SetEnvironmentVariable("SNOWRAIL_RANGE_VERSION","V03Snow");
                Environment.SetEnvironmentVariable("SNOWRAIL_RANGE_PRESENTATION",Folder+"/Presentation.asset");
                WinterRangeForestPreview.Build();
            }
            catch(Exception e)
            {
                Debug.LogException(e);File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"),"failure.txt"),e.ToString());EditorApplication.Exit(1);
            }
        }
        internal static int CheckSharedColors(Mesh near,Mesh far)
        {
            var positions=near.vertices;var normals=near.normals;var colors=near.colors32;
            var byPoint=new Dictionary<Vector3,Color32>();
            for(int i=0;i<positions.Length;i++)if(normals[i].y>1e-5f)byPoint[positions[i]]=colors[i];
            positions=far.vertices;normals=far.normals;colors=far.colors32;int checkedPoints=0;
            for(int i=0;i<positions.Length;i++)if(normals[i].y>1e-5f&&byPoint.TryGetValue(positions[i],out var expected))
            {
                if(!colors[i].Equals(expected))throw new InvalidOperationException("近远景同一地表点的积雪颜色不同："+positions[i]);
                checkedPoints++;
            }
            if(checkedPoints==0)throw new InvalidOperationException("近远景没有可核对的共同顶点。");
            return checkedPoints;
        }
    }
}
