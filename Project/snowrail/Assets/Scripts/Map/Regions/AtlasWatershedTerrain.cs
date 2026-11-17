using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Only elevations are authored here. This sampler never places rivers, lakes or settlements.
    public sealed class AtlasWatershedTerrain
    {
        readonly AtlasWatershedProfile settings;readonly int seed;
        readonly float width,depth,sine,cosine;
        public AtlasWatershedTerrain(AtlasWatershedProfile settings,int seed,float width,float depth){
            settings.Validate();this.settings=settings;this.seed=seed;this.width=width;this.depth=depth;
            sine=Mathf.Sin(settings.bearing*Mathf.Deg2Rad);cosine=Mathf.Cos(settings.bearing*Mathf.Deg2Rad);
        }
        float Random(int item,int channel)=>RegionExpeditionGenerator.Random01(seed,item,0,channel);
        float Noise(float x,float z,float frequency,int channel)=>Mathf.PerlinNoise(x*frequency+seed%997+channel,z*frequency+seed%1009+channel);
        float RidgeCenter(int i,float v){
            float phase=Random(i,132)*Mathf.PI*2;
            return (i+.5f)/settings.rangeCount+(Random(i,131)-.5f)*.055f+
                settings.meander*(Mathf.Sin(v*5+phase)+.28f*Mathf.Sin(v*11+phase));
        }
        public float Height(Vector3 point){
            float x=point.x/width-.5f,z=point.z/depth-.5f;
            float u=x*cosine-z*sine+.5f,v=x*sine+z*cosine+.5f;
            float h=2+settings.valleyGradient*Mathf.Clamp01(v)+settings.lowlandRelief*Noise(u,v,4,53);
            float mountain=0;
            for(int i=0;i<settings.rangeCount;i++){
                float distance=(u-RidgeCenter(i,v))/(settings.ridgeWidth*Mathf.Lerp(.8f,1.15f,Random(i,133)));
                float spine=Mathf.Exp(-distance*distance*.5f);
                float summit=Mathf.Lerp(.52f,1,Noise(v,i,3,61));
                mountain=Mathf.Max(mountain,settings.ridgeHeight*spine*summit);
            }
            h+=mountain;
            for(int i=0;i<settings.depressionCount;i++){
                int gap=i%(settings.rangeCount-1);float centerV=Mathf.Lerp(.2f,.8f,Random(i,140));
                float centerU=(RidgeCenter(gap,centerV)+RidgeCenter(gap+1,centerV))*.5f;
                float a=(u-centerU)/settings.depressionRadius,b=(v-centerV)/(settings.depressionRadius*.8f);
                h-=settings.depressionDepth*Mathf.Exp(-(a*a+b*b)*.5f);
            }
            // Small surface variation cannot dominate the macro drainage pattern.
            h+=settings.detailRelief*(Noise(point.x,point.z,.014f,123)-.5f)*(0.25f+mountain/settings.ridgeHeight);
            return Mathf.Max(.3f,h);
        }
    }
}
