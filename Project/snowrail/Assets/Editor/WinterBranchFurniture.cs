using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterBranchFurniture
    {
        const string Folder="Assets/Art/WinterGrainRailFurnitureV01";
        internal static PcgBranchFurnitureProfile CreateDefault()
        {
            var found=AssetDatabase.LoadAssetAtPath<PcgBranchFurnitureProfile>(Folder+"/Furniture.asset");
            if(found)return found;
            if(Directory.Exists(Folder))throw new IOException("保留已有不完整家具资产，请检查："+Folder);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Material Mat(string name,Color color)
            {
                var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.15f);
                AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
            }
            var iron=Mat("旧桥钢",new Color(.24f,.29f,.29f));var wood=Mat("车挡枕木",new Color(.40f,.32f,.24f));
            var snow=Mat("梁顶薄雪",new Color(.86f,.9f,.92f));var marker=Mat("退色红标",new Color(.50f,.21f,.17f));
            var buffer=new GameObject("终端木铁车挡");
            void Box(GameObject root,string name,Vector3 p,Vector3 size,Material material)
            {
                var box=SettlementCompositionBaker.Box(root.transform,name,p,size,material);
                box.transform.localPosition=p;box.transform.localRotation=Quaternion.identity;
            }
            foreach(float x in new[]{-.22f,.22f})
            {
                Box(buffer,"铁支脚",new Vector3(x,.20f,0),new Vector3(.08f,.4f,.10f),iron);
                Box(buffer,"贴轨底座",new Vector3(x,.015f,0),new Vector3(.12f,.03f,.65f),iron);
                var brace=new GameObject("斜撑");brace.transform.SetParent(buffer.transform,false);
                var a=new Vector3(x,.03f,-.29f);var b=new Vector3(x,.37f,0);
                brace.transform.localPosition=(a+b)*.5f;brace.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
                Box(brace,"铁撑",Vector3.zero,new Vector3(.055f,(b-a).magnitude,.055f),iron);
            }
            Box(buffer,"横向缓冲枕木",new Vector3(0,.38f,.06f),new Vector3(.92f,.19f,.18f),wood);
            Box(buffer,"枕木积雪",new Vector3(0,.485f,.06f),new Vector3(.91f,.025f,.18f),snow);
            Box(buffer,"终端红标",new Vector3(0,.59f,.06f),new Vector3(.20f,.16f,.035f),marker);
            var bufferPrefab=PrefabUtility.SaveAsPrefabAsset(buffer,Folder+"/TerminalBuffer.prefab");Object.DestroyImmediate(buffer);
            var edge=new GameObject("短桥侧边梁_每米");
            Box(edge,"钢腹板",new Vector3(0,.075f,0),new Vector3(.045f,.15f,1),iron);
            Box(edge,"上翼缘",new Vector3(0,.15f,0),new Vector3(.09f,.025f,1),iron);
            Box(edge,"下翼缘",new Vector3(0,.0125f,0),new Vector3(.09f,.025f,1),iron);
            Box(edge,"窄沿积雪",new Vector3(0,.17f,0),new Vector3(.08f,.015f,1),snow);
            var edgePrefab=PrefabUtility.SaveAsPrefabAsset(edge,Folder+"/BridgeEdge.prefab");Object.DestroyImmediate(edge);
            var profile=ScriptableObject.CreateInstance<PcgBranchFurnitureProfile>();profile.terminalBuffer=bufferPrefab;profile.bridgeEdge=edgePrefab;
            AssetDatabase.CreateAsset(profile,Folder+"/Furniture.asset");AssetDatabase.SaveAssets();return profile;
        }

        internal static GameObject Build(PcgBranchPresentation config,TrainRailSpline spline,float railTop,Vector2[] spans,Transform parent)
        {
            if(!config.addFurniture)return null;
            var p=config.furniture;
            if(!p||!p.terminalBuffer||!p.bridgeEdge||p.terminalArc<.5f||p.edgeSegmentLength<.1f||p.edgeInset<.045f||spans==null)
                throw new InvalidOperationException("已启用支线家具，但配置/车挡/桥边梁/跨度缺失或尺寸无效。");
            var root=new GameObject("车挡与短桥边梁");root.transform.SetParent(parent,false);
            GameObject Place(GameObject prefab,string name,Vector3 at,Quaternion rotation,Vector3 scale)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.name=name;go.transform.localPosition=at;go.transform.localRotation=rotation;go.transform.localScale=scale;return go;
            }
            spline.Sample(p.terminalArc,out var end,out var forward);
            Place(p.terminalBuffer,"粮运终端车挡",end+Vector3.up*railTop,Quaternion.LookRotation(forward),Vector3.one);
            float side=config.world.railEngineering.deckHalfWidth-p.edgeInset;
            if(side-.045f<=config.world.railSurface.HalfWidth)throw new InvalidOperationException("桥边梁侵入现役轨枕横向空间。");
            float deck=railTop-config.world.railSurface.railHeight-config.world.railSurface.sleeperHeight;
            foreach(var span in spans)
            {
                int count=Mathf.CeilToInt((span.y-span.x)/p.edgeSegmentLength);
                for(int i=0;i<count;i++)foreach(int sign in new[]{-1,1})
                {
                    float a=Mathf.Lerp(span.x,span.y,(float)i/count),b=Mathf.Lerp(span.x,span.y,(float)(i+1)/count);
                    var pa=spline.PositionAt(a)+PcgBridgeGeometry.Side(spline,a)*side*sign+Vector3.up*deck;
                    var pb=spline.PositionAt(b)+PcgBridgeGeometry.Side(spline,b)*side*sign+Vector3.up*deck;
                    Place(p.bridgeEdge,"桥侧边梁",(pa+pb)*.5f,Quaternion.LookRotation(pb-pa),new Vector3(1,1,(pb-pa).magnitude));
                }
            }
            return root;
        }
    }
}
