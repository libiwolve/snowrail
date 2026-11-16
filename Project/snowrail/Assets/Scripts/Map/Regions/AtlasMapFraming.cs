using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Camera framing only. Uses the actual outer ground instead of extending the generated world.
    public sealed class AtlasMapFraming
    {
        readonly float[] edgeX,southHeight,northHeight;
        readonly float minX,maxX,minZ,maxZ;
        const float TiltSine=0.8320503f; // FrameMap uses the direction (0, 1.5, -1).
        const float HeightToDepth=1/1.5f;
        public AtlasMapFraming(RegionAtlasPlan plan,RegionAtlasField field){
            int columns=plan.regionColumns*plan.cellColumns;
            edgeX=new float[columns];southHeight=new float[columns];northHeight=new float[columns];
            float step=Mathf.Sqrt(3)*plan.hexRadius;
            minX=step*.5f;maxX=columns*step-step*.5f;
            minZ=0;maxZ=plan.regionRows*plan.Depth-1.5f*plan.hexRadius;
            for(int c=0;c<columns;c++){
                int rx=c/plan.cellColumns,col=c%plan.cellColumns;
                edgeX[c]=c*step;
                southHeight[c]=field.Sample(rx,col,0).height;
                northHeight[c]=field.Sample((plan.regionRows-1)*plan.regionColumns+rx,col,plan.cellRows-1).height;
            }
        }
        public Vector3 Constrain(Vector3 wanted,float size,float aspect,bool keepAnchor,float anchorMargin){
            float halfWidth=size*aspect,halfDepth=size/TiltSine;
            var center=wanted;center.x=Fit(center.x,minX+halfWidth,maxX-halfWidth);
            float south=float.NegativeInfinity,north=float.PositiveInfinity;
            // A little overlap includes hex corners and the odd-row offset of the northern edge.
            float pad=edgeX.Length>1?edgeX[1]-edgeX[0]:1;
            for(int i=0;i<edgeX.Length;i++)if(edgeX[i]>=center.x-halfWidth-pad&&edgeX[i]<=center.x+halfWidth+pad){
                south=Mathf.Max(south,southHeight[i]);north=Mathf.Min(north,northHeight[i]);
            }
            float low=minZ+halfDepth+(south-wanted.y)*HeightToDepth;
            float high=maxZ-halfDepth+(north-wanted.y)*HeightToDepth;
            center.z=Fit(center.z,low,high);
            if(keepAnchor){
                // In exceptionally steep border terrain, keeping the train visible takes precedence.
                float span=1-2*Mathf.Clamp(anchorMargin,0,.2f);
                center.x=Mathf.Clamp(center.x,wanted.x-halfWidth*span,wanted.x+halfWidth*span);
                center.z=Mathf.Clamp(center.z,wanted.z-halfDepth*span,wanted.z+halfDepth*span);
            }
            return center;
        }
        static float Fit(float value,float low,float high)=>low<=high?Mathf.Clamp(value,low,high):(low+high)*.5f;
    }
}
