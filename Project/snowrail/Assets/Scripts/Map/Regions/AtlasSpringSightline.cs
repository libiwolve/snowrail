using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Only a visible patch of water counts. A ray just grazing the far bank is not a view of a pool.
    internal sealed class AtlasSpringSightline
    {
        readonly RegionAtlasPlan plan;
        readonly RegionAtlasField field;
        readonly RegionAtlasProfile profile;
        readonly List<Bounds> buildings = new List<Bounds>();
        readonly Dictionary<int,float> cover = new Dictionary<int,float>();

        public AtlasSpringSightline(RegionAtlasPlan plan, RegionAtlasField field, RegionAtlasProfile profile)
        {
            this.plan = plan; this.field = field; this.profile = profile;
            foreach (var site in plan.sites)
                foreach (var m in profile.Template(site.scale,site.livelihood,site.natureCell).modules) {
                    var box = AtlasSettlementEdges.ModuleBounds(m);
                    box.center += site.position;
                    buildings.Add(box);
                }
        }

        public float Score(Vector3[] line, int step, Vector3[] water)
        {
            // Require the sighting to survive movement. Consecutive sampled poses use route distance,
            // not point spacing: the rounded bends have many more vertices than a straight.
            float score = float.MaxValue;
            foreach (float offset in new[]{-2f, 0f, 2f}) {
                int i = step; float walked = 0;
                int dir = offset < 0 ? -1 : 1;
                while (walked < Mathf.Abs(offset)) {
                    int next = i + dir;
                    if (next <= 0 || next >= line.Length - 1) return 0;
                    walked += Vector3.Distance(line[next],line[i]); i = next;
                }
                var tangent = line[i+1] - line[i-1];
                RegionAtlasView.WindowPose(line[i],Quaternion.LookRotation(tangent),out var eye,out var look);
                int visible = 0; float area = 0;
                foreach (var point in water) {
                    var delta = point-eye; float distance=delta.magnitude;
                    float facing=Vector3.Dot(look,delta.normalized);
                    if (distance<1 || facing<.88f || delta.y>=-.35f || !Visible(eye,point)) continue;
                    visible++;
                    // Projected surface size: nearby water seen at an angle beats a distant horizontal sliver.
                    area += facing * (-delta.y) / (distance*distance*distance);
                }
                if (visible*2 < water.Length) return 0;
                score = Mathf.Min(score, area/water.Length);
            }
            return score;
        }

        bool Visible(Vector3 eye, Vector3 target)
        {
            var delta=target-eye; float distance=delta.magnitude;
            var ray=new Ray(eye,delta.normalized);
            foreach(var box in buildings)
                if(box.IntersectRay(ray,out float hit) && hit<distance) return false;
            for(float s=plan.hexRadius*.6f;s<distance-plan.hexRadius*.5f;s+=plan.hexRadius*.75f){
                var p=ray.GetPoint(s);
                if(!plan.Coordinates(p,out int ri,out int c,out int r))return false;
                int id=(ri*plan.cellRows+r)*plan.cellColumns+c;
                if(!cover.TryGetValue(id,out float height)){
                    var cell=field.Sample(ri,c,r);height=cell.height;
                    if(cell.tree){
                        int x=plan.regions[ri].x*plan.cellColumns+c,z=plan.regions[ri].z*plan.cellRows+r;
                        float t=RegionExpeditionGenerator.Random01(plan.seed,x,z,9);
                        height+=profile.forest.enabledLayer ? profile.forest.Template(cell.biome).referenceHeight*
                            Mathf.Lerp(profile.forest.heightRange.x,profile.forest.heightRange.y,t) : 3.2f+t*2;
                    }
                    cover.Add(id,height);
                }
                if(height>p.y+.02f)return false;
            }
            return true;
        }
    }
}
