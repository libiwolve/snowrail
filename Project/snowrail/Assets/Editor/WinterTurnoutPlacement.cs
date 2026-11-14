using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Train;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterTurnoutPlacement
    {
        internal const string RootName="岔口轨旁设备";
        internal static TrainRailSpline Trunk(RailCurveSource source,PcgBranchDocument doc)
        {
            if(doc.allowedEntry!="trunk-decreasing")throw new InvalidDataException("此预告牌尚未配置该来车方向。");
            var curve=source.Curves.Single(c=>c.pathId==doc.junction.trunkPathId);
            return new TrainRailSpline(PcgBranchPresentation.Points(curve).Select(v=>v-source.RootOffset).ToArray(),curve.step,1,0,0,0);
        }
        public static void Build(PcgWorldPresentation p,MapProtectedSurface surface,RailCurveSource rail,PcgBranchExteriorLayer layer,MapStreamChunk[] forests)
        {
            var kit=p.turnoutScenery;if(!kit||!kit.show)return;
            if(!kit.warningBoard||!kit.switchStand||kit.warningLead<=kit.standLead||kit.minimumClearance<=0)throw new InvalidDataException("岔口外观配置不完整。");
            var doc=layer.configuration.Read(rail);var trunk=Trunk(rail,doc);var map=surface.Map;
            var poles=p.tracksideLine?PcgTracksideLineArt.Plan(map,surface,rail,p.tracksideLine):new List<PcgTracksideLineArt.Pole>();
            var records=new Dictionary<MapStreamChunk,MapForestFile>();
            var root=new GameObject(RootName);root.transform.SetParent(layer.transform,false);
            try{Place(kit.warningBoard,kit.warningLead);Place(kit.switchStand,kit.standLead);}
            catch{UnityEngine.Object.DestroyImmediate(root);throw;}
            void Place(GameObject prefab,float lead){
                var model=SettlementCompositionBaker.BoundsOf(prefab);
                float radius=new Vector2(Mathf.Max(Mathf.Abs(model.min.x),Mathf.Abs(model.max.x)),Mathf.Max(Mathf.Abs(model.min.z),Mathf.Abs(model.max.z))).magnitude;
                foreach(int side in new[]{kit.leftSide?-1:1,kit.leftSide?1:-1})
                foreach(float adjust in new[]{0f,1f,-1f}){
                    float arc=doc.junction.sArc+lead+adjust;
                    if(arc<1||arc>trunk.Length-1)continue;
                    var at=trunk.PositionAt(arc);var approach=trunk.PositionAt(arc-1)-trunk.PositionAt(arc+1);approach.y=0;approach.Normalize();
                    var q=at+Vector3.Cross(Vector3.up,approach)*(side*kit.lateralOffset);
                    if(map.Placement.RailDistance(q.x,q.z,kit.minimumClearance+radius+.1f)<kit.minimumClearance+radius||
                        map.Placement.Blocks(q.x,q.z,false,radius)||!surface.TrySample(q.x,q.z,out q.y))continue;
                    bool dry=true;
                    for(int i=0;i<8&&dry;i++){
                        float angle=i*Mathf.PI/4;float x=q.x+radius*Mathf.Cos(angle),z=q.z+radius*Mathf.Sin(angle);
                        dry=!PcgWorldTerrainGeometry.SampleCell(map,x,z).HasWater&&surface.TrySample(x,z,out float y)&&Mathf.Abs(y-q.y)<.18f;
                    }
                    if(!dry||PcgWorldTerrainGeometry.SampleCell(map,q.x,q.z).HasWater)continue;
                    Vector2 XZ(Vector3 v)=>new Vector2(v.x,v.z);
                    if(poles.Any(a=>Vector2.Distance(XZ(a.root),XZ(q))<radius+1.4f))continue;
                    bool clear=true;var world=layer.transform.TransformPoint(q);
                    foreach(var c in forests){
                        if(!c.forestInstances||c.WorldBounds.SqrDistance(world)>225)continue;
                        if(!records.TryGetValue(c,out var data))records[c]=data=MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile),48L<<20,c.forestInstances.revision);
                        foreach(var tree in data.trees){
                            var b=c.forestInstances.Model(tree.palette,tree.variant).bounds;
                            float crown=new Vector2(Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z))).magnitude*tree.height/c.forestInstances.referenceHeight;
                            if(Vector2.Distance(XZ(c.transform.TransformPoint(tree.position)),XZ(world))<radius+crown+.15f){clear=false;break;}
                        }
                        if(!clear)break;
                    }
                    if(!clear)continue;
                    var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);
                    go.transform.localPosition=q;go.transform.localRotation=Quaternion.LookRotation(-approach);
                    return;
                }
                throw new InvalidOperationException(prefab.name+"：实际来车侧及对侧均无可用干地与铁路、树冠净空。");
            }
        }
    }
}
