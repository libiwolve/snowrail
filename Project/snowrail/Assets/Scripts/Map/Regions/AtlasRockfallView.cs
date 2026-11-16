using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasRockfallView
    {
        public static void Build(RegionAtlasPlan plan,AtlasRouteDamageProfile cfg,AtlasNetworkHazard hazard,RegionAtlasField field,AtlasMesh rock,AtlasMesh snow,AtlasMesh iron,AtlasMesh wood){
            var downhill=hazard.position-hazard.uphillSource;downhill.y=0;downhill.Normalize();
            var right=Vector3.Cross(Vector3.up,downhill);
            for(int i=0;i<cfg.rockfallPieces;i++){
                float R(int salt)=>RegionExpeditionGenerator.Random01(plan.seed,hazard.natureCell,i,1520+salt);
                // Smaller shards outline the source; the toe collects larger, offset blocks.
                float t=i<8?i/8f*.48f:.35f+.65f*R(0);
                float width=Mathf.Lerp(.55f,2.3f,t);
                var point=Vector3.Lerp(hazard.uphillSource,hazard.position+downhill*1.4f,t)+right*((R(1)*2-1)*width);
                if(!plan.Coordinates(point,out int region,out _,out _)||region!=hazard.regionIndex)continue;
                point.y=field.HeightAt(point)-.08f;
                float radius=Mathf.Lerp(.28f,.9f,t)*Mathf.Lerp(.7f,1.35f,R(2));
                if(i>=8&&i%6==0)radius*=1.35f;
                float height=radius*Mathf.Lerp(.65f,1.7f,R(3));
                var rotation=Quaternion.Euler(0,R(4)*360,0);
                var upper=new Vector3[6];var lower=new Vector3[6];
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3;
                    var direction=rotation*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    lower[k]=point+direction*radius*Mathf.Lerp(.82f,1.08f,R(10+k));
                    upper[k]=point+direction*radius*Mathf.Lerp(.4f,.79f,R(20+k))+downhill*radius*.12f+
                        Vector3.up*height*Mathf.Lerp(.65f,1,R(30+k));
                }
                var peak=point+Vector3.up*height+right*radius*.12f;
                for(int k=0;k<6;k++){
                    int next=(k+1)%6;rock.Quad(lower[k],lower[next],upper[next],upper[k]);
                    rock.Triangle(peak,upper[next],upper[k]);
                    // Uneven caps leave fractured dark faces exposed, instead of six identical snow disks.
                    if(R(40+k)>.28f){
                        var a=Vector3.Lerp(peak,upper[k],.83f)+Vector3.up*.018f;
                        var b=Vector3.Lerp(peak,upper[next],.83f)+Vector3.up*.018f;
                        snow.Triangle(peak+Vector3.up*.025f,b,a);
                    }
                }
            }
            var edge=System.Array.Find(plan.railNetwork.edges,e=>e.id==hazard.edgeId);
            foreach(bool far in new[]{false,true}){
                float arc=far?hazard.toArc:hazard.fromArc,sign=far?-1:1;
                var a=AtlasRailGeometry.At(edge.points,arc);var b=AtlasRailGeometry.At(edge.points,arc+sign*1.25f)-Vector3.up*.17f;
                var side=Vector3.Cross(Vector3.up,(b-a).normalized).normalized;
                foreach(float offset in new[]{-.38f,.38f}){
                    var p=a+side*offset+Vector3.up*.07f;var q=b+side*offset;
                    iron.Box((p+q)*.5f,new Vector3(.1f,.1f,Vector3.Distance(p,q)),Quaternion.LookRotation(q-p));
                }
                for(int k=0;k<2;k++)wood.Box(Vector3.Lerp(a,b,(k+.5f)/2)-Vector3.up*.08f,new Vector3(1.15f,.12f,.16f),Quaternion.LookRotation(b-a));
            }
        }
    }
}
