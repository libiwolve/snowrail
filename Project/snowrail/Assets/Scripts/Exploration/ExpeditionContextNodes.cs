using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>Fit the existing layered graph into captured land without moving or rescaling geography.</summary>
    public static class ExpeditionContextNodes
    {
        /// <summary>最近一次 Generate 的结果说明（"ok" 或失败原因），给自检/日志排查用。</summary>
        public static string LastReason { get; private set; } = "未运行";
        public static List<ExpeditionNodeSpec> Generate(PcgExplorationContext context, ExpeditionNodeConfig cfg,
                                                         ExpeditionTerrainRules rules,
                                                         out Dictionary<long, float[]> routes)
        {
            float minX=float.MaxValue,maxX=float.MinValue,minZ=float.MaxValue,maxZ=float.MinValue;
            float left=-rules.Node.MapWidth/2+rules.Node.EdgeMarginX+0.06f;
            float right=rules.Node.MapWidth/2-rules.Node.EdgeMarginX-0.06f;
            float bottom=-rules.Node.MapLength/2+rules.Node.EdgeMarginZ+0.06f;
            float top=rules.Node.MapLength/2-rules.Node.EdgeMarginZ-0.06f;
            for(float x=left;x<=right;x+=0.25f)
            for(float z=bottom;z<=top;z+=0.25f)
                if(ExpeditionContextSurface.CanStand(context,x,z,rules.Node.StandRadius))
                { minX=Mathf.Min(minX,x);maxX=Mathf.Max(maxX,x);minZ=Mathf.Min(minZ,z);maxZ=Mathf.Max(maxZ,z); }
            routes = new Dictionary<long, float[]>();
            if(minX==float.MaxValue || maxX-minX<rules.Node.AnyNodeSpacing*2.1f)
            {
                LastReason = $"可站范围为空/过窄（spanX={(minX==float.MaxValue?0:maxX-minX):F2}，" +
                             $"需要≥{rules.Node.AnyNodeSpacing*2.1f:F2}）";
                return new List<ExpeditionNodeSpec>();
            }
            cfg.Layers=Mathf.Min(cfg.Layers,Mathf.FloorToInt((maxX-minX)/(rules.Node.AnyNodeSpacing+0.1f))+1);
            cfg.Layers=Mathf.Max(3,cfg.Layers);
            cfg.MapWidth=maxX-minX+2*cfg.MarginX;
            cfg.MapLength=Mathf.Max(1f,maxZ-minZ)+2*cfg.MarginZ;
            float ox=(minX+maxX)/2, oz=(minZ+maxZ)/2;
            var proposed=ExpeditionNodeField.Generate(cfg);
            var nodes=new List<ExpeditionNodeSpec>();
            foreach(var original in proposed)
            {
                var n=original;n.X+=ox;n.Z+=oz;
                float chosen=0,best=float.MaxValue;
                for(float z=minZ;z<=maxZ+0.001f;z+=0.20f)
                {
                    if(!ExpeditionContextSurface.CanStand(context,n.X,z,rules.Node.StandRadius))continue;
                    bool free=true;
                    foreach(var other in nodes)
                    {
                        float need=other.Layer==n.Layer?rules.Node.SameLayerSpacing:rules.Node.AnyNodeSpacing;
                        if((other.X-n.X)*(other.X-n.X)+(other.Z-z)*(other.Z-z)<need*need){free=false;break;}
                    }
                    if(!free)continue;
                    float score=Mathf.Abs(z-n.Z);
                    if(score<best){chosen=z;best=score;}
                }
                if(best==float.MaxValue)continue;
                n.Z=chosen;nodes.Add(n);
            }
            // Empty intermediate layers mean this capture cannot support the requested route.
            for(int layer=0;layer<cfg.Layers;layer++)
                if(!nodes.Exists(n=>n.Layer==layer))
                {
                    LastReason = $"第 {layer} 层没有可站节点（layers={cfg.Layers}，已放 {nodes.Count} 颗，" +
                                 $"spanX={maxX-minX:F2} spanZ={maxZ-minZ:F2}）";
                    return new List<ExpeditionNodeSpec>();
                }
            ExpeditionNodeField.Reconnect(nodes,cfg);
            float corridorHalfWidth = Mathf.Max(rules.Prop.LinkCorridorHalfWidth, rules.Link.HalfWidth);
            var links=new List<int>[nodes.Count];
            var routeMap=new Dictionary<long, float[]>();
            for(int i=0;i<nodes.Count;i++)
            {
                links[i]=new List<int>();
                foreach(int j in nodes[i].Links)
                {
                    // 优先沿陆地/冰面绕行：直线穿过水面的边，校验器也会按绕行路径复核。
                    if(ExpeditionContextRoutes.TryRoute(context,nodes[i].X,nodes[i].Z,
                            nodes[j].X,nodes[j].Z,out var poly))
                    {
                        links[i].Add(j);
                        int lo=Mathf.Min(i,j),hi=Mathf.Max(i,j);
                        routeMap[((long)lo<<32)|(uint)hi]=Flatten(poly);
                        continue;
                    }
                    if(ExpeditionContextSurface.LandSegment(context,nodes[i].X,nodes[i].Z,
                            nodes[j].X,nodes[j].Z,corridorHalfWidth))links[i].Add(j);
                }
            }
            // Keep only nodes on a directed start-to-goal route after terrain clearance.
            var from=new bool[nodes.Count];var to=new bool[nodes.Count];
            for(int i=0;i<nodes.Count;i++)
            {
                if(nodes[i].IsStart)from[i]=true;
                if(from[i])foreach(int j in links[i])if(nodes[j].Layer>nodes[i].Layer)from[j]=true;
            }
            for(int i=nodes.Count-1;i>=0;i--)
            {
                if(nodes[i].IsGoal)to[i]=true;
                if(to[i])foreach(int j in links[i])if(nodes[j].Layer<nodes[i].Layer)to[j]=true;
            }
            var remap=new int[nodes.Count];var result=new List<ExpeditionNodeSpec>();
            for(int i=0;i<nodes.Count;i++){remap[i]=-1;if(from[i]&&to[i]){remap[i]=result.Count;result.Add(nodes[i]);}}
            for(int i=0;i<nodes.Count;i++)if(remap[i]>=0)
            {
                var n=result[remap[i]];var adjacent=new List<int>();
                foreach(int j in links[i])if(remap[j]>=0)adjacent.Add(remap[j]);
                n.Id="N"+(remap[i]+1).ToString("D2");n.Links=adjacent.ToArray();result[remap[i]]=n;
            }

            foreach(var kv in routeMap)
            {
                int a0=(int)(kv.Key>>32),b0=(int)(kv.Key&0xffffffff);
                if(a0<0||a0>=remap.Length||b0<0||b0>=remap.Length)continue;
                int a1=remap[a0],b1=remap[b0];
                if(a1<0||b1<0)continue;
                long key=a1<b1?((long)a1<<32)|(uint)b1:((long)b1<<32)|(uint)a1;
                routes[key]=kv.Value;
            }
            LastReason = result.Count == 0
                ? "起终点路线被切断（links/绕行过滤后没有可通行的节点）"
                : "ok";
            return result;
        }

        static float[] Flatten(List<Vector2> path)
        {
            var arr=new float[path.Count*2];
            for(int i=0;i<path.Count;i++){arr[i*2]=path[i].x;arr[i*2+1]=path[i].y;}
            return arr;
        }
    }
}
