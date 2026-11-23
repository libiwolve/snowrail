using UnityEngine;

namespace Snowrail.Map.Regions
{
    // A thin visual layer on existing frozen river cells; no change to water or travel facts.
    public static class AtlasRiverFrost
    {
        public static bool Applies(RegionCell cell)=>cell.water&&cell.river&&cell.frozen&&string.IsNullOrEmpty(cell.springId);

        public static void Bank(AtlasMesh mesh,Vector3 center,Vector3 a,Vector3 b,float width,int seed){
            const int pieces=4;
            float offset=(seed&255)*.17f;
            float Snow(Vector3 p)=>Mathf.PerlinNoise(p.x*.19f+offset,p.z*.19f+41);
            for(int i=0;i<pieces;i++){
                var p=Vector3.Lerp(a,b,i/(float)pieces);var q=Vector3.Lerp(a,b,(i+1)/(float)pieces);
                if(Snow((p+q)*.5f)<.43f)continue;
                var innerP=p+(center-p).normalized*width*Mathf.InverseLerp(.35f,.75f,Snow(p));
                var innerQ=q+(center-q).normalized*width*Mathf.InverseLerp(.35f,.75f,Snow(q));
                var lift=Vector3.up*.021f;mesh.Quad(p+lift,innerP+lift,innerQ+lift,q+lift);
            }
        }

        public static bool Cracks(AtlasMesh mesh,RegionAtlasPlan plan,AtlasRegion region,RegionCell cell,Vector3 center,float chance){
            int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
            if(RegionExpeditionGenerator.Random01(plan.seed,x,z,614)>=chance)return false;
            float shape=RegionExpeditionGenerator.Random01(plan.seed,x,z,615),r=plan.hexRadius;
            var turn=Quaternion.Euler(0,Mathf.Floor(shape*6)*60,0);
            Vector3 P(float u,float v)=>center+Vector3.up*.024f+turn*new Vector3(u*r,0,v*r);
            // Short branching frost seams remain inside the cell's inscribed circle.
            var a=P(-.65f,-.20f);var b=P(-.10f,.08f);var c=P(.61f,.22f);
            Strip(a,b,.030f*r);Strip(b,c,.022f*r);Strip(b,P(.03f,.60f),.018f*r);
            return true;
            void Strip(Vector3 start,Vector3 end,float halfWidth){
                var side=Vector3.Cross(Vector3.up,(end-start).normalized)*halfWidth;
                mesh.Quad(start-side,end-side,end+side,start+side);
            }
        }
    }
}
