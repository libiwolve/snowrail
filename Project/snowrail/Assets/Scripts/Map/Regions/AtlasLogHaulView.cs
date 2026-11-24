using System.Collections;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasLogHaulView
    {
        public static string Name(AtlasSite s)=>"木场至站旁雪橇印 ["+s.id+"]";
        public static GameObject Build(RegionAtlasProfile p,AtlasSite site,Vector3[] path,Transform root)
            =>Build(p.logHaul,site,path,root);
        public static GameObject Build(AtlasLogHaulProfile cfg,AtlasSite site,Vector3[] path,Transform root){
            if(path==null)return null;
            var bed=new AtlasMesh();var runners=new AtlasMesh();int last=path.Length-1;
            for(int i=0;i<=last;i++){
                var center=path[i];
                var a=i==0?center:(path[i-1]+center)*.5f;var b=i==last?center:(center+path[i+1])*.5f;
                // Stay on the top face of each real hex. Tangents meet the shared edge at right angles.
                a.y=b.y=center.y;Vector3 previous=default,previousSide=default;float lastHalf=0;
                for(int j=0;j<=6;j++){
                    float t=j/6f,u=1-t;var q=u*u*a+2*u*t*center+t*t*b;
                    var tangent=u*(center-a)+t*(b-center);if(tangent.sqrMagnitude<.00001f)tangent=b-a;
                    var side=Vector3.Cross(Vector3.up,tangent).normalized;
                    float along=i+t,fade=Mathf.Clamp01(Mathf.Min(along,last+1-along)*1.5f);
                    float half=cfg.halfWidth*(.60f+.40f*fade)*(.95f+.05f*Mathf.Cos(2.7f*along+site.natureCell));
                    if(j>0){
                        Strip(bed,0,1,.018f);
                        // One runner occasionally disappears under a short tongue of snow.
                        if(!(i%5==1&&j<=2))Strip(runners,-.52f,.095f,.024f);
                        if(!(i%4==2&&j>=5))Strip(runners,.52f,.095f,.024f);
                    }
                    void Strip(AtlasMesh mesh,float offset,float width,float lift){
                        var h=Vector3.up*lift;
                        mesh.Quad(previous+previousSide*((offset-width)*lastHalf)+h,q+side*((offset-width)*half)+h,
                            q+side*((offset+width)*half)+h,previous+previousSide*((offset+width)*lastHalf)+h);
                    }
                    previous=q;previousSide=side;lastHalf=half;
                }
            }
            var holder=new GameObject(cfg.label+" ["+site.id+"]");holder.transform.SetParent(root,false);
            bed.Build("作业场拖橇压雪",holder.transform,cfg.compressedSnow);
            runners.Build("断续双橇痕",holder.transform,cfg.runnerSnow);return holder;
        }
        public static void BuildRegion(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,Transform root){
            var build=BuildRegionIncremental(plan,p,data,root);while(build.MoveNext()){}
        }
        public static IEnumerator BuildRegionIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,Transform root,RegionAtlasField field=null){
            foreach(var cfg in new[]{p.logHaul,p.fishHaul,p.cityLogHaul}){
                if(!cfg||!cfg.enabledLayer)continue;
                foreach(var s in plan.sites)if(s.regionIndex==data.index&&s.scale==cfg.settlementScale&&s.livelihood==cfg.livelihood){
                    Vector3[] path=null;
                    var search=AtlasLogHaulPath.FindIncremental(plan,p,data,s,cfg,result=>path=result,field);
                    while(search.MoveNext())yield return search.Current;
                    yield return null;
                    var holder=Build(cfg,s,path,root);yield return null;
                    if(holder&&cfg.stationSteps)AtlasHaulSteps.Build(plan,p,cfg,data,s,path[path.Length-1],holder.transform);
                    yield return null;
                }
            }
        }
    }
}
