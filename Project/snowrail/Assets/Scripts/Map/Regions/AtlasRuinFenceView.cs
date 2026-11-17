using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasRuinFenceView
    {
        public static void Build(AtlasMesh iron,AtlasImpact site,RegionAtlasField field,AtlasRuinFenceProfile cfg)
        {
            if(!cfg.enabledLayer)return;cfg.Validate();
            const int count=24;var feet=new Vector3[count];var tops=new Vector3[count];var allowed=new bool[count];
            for(int k=0;k<count;k++){
                float angle=k*Mathf.PI*2/count;var outward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                var foot=site.position+outward*(site.radius+3);foot.y=field.HeightAt(foot);feet[k]=foot;allowed[k]=field.RailDistance(foot)>=3;
                var direction=k%7==2?outward*1.1f+Vector3.up*.35f:outward*(k%4==0?.22f:-.08f)+Vector3.up*cfg.postHeight;
                tops[k]=foot+direction;if(!allowed[k])continue;
                Beam(iron,foot,tops[k],.07f);
                if(k%7!=2){var bent=tops[k]+outward*.22f+Vector3.up*.17f;Beam(iron,tops[k],bent,.05f);}
            }
            for(int k=0;k<count;k++){
                int next=(k+1)%count;if(!allowed[k]||!allowed[next]||k%5==1||k%7==2)continue;
                var a=feet[k];var b=feet[next];
                // Wire terminates on the actual leaning post; the span before a fallen post hangs torn instead.
                bool torn=next%7==2;
                Vector3 Wire(float t,float band){
                    var left=Vector3.Lerp(a,tops[k],band);var right=Vector3.Lerp(b,tops[next],band);
                    var point=Vector3.Lerp(left,right,t)-Vector3.up*(Mathf.Sin(Mathf.PI*t)*cfg.wireSag);
                    point.y=Mathf.Max(point.y,field.HeightAt(point)+.10f);return point;
                }
                for(int band=0;band<3;band++){
                    float h=.24f+band*.31f;int segments=torn?3:8;
                    for(int step=0;step<segments;step++){
                        float t0=step/8f,t1=(step+1)/8f;var p0=Wire(t0,h);var p1=Wire(t1,h);
                        if(field.RailDistance((p0+p1)*.5f)<3)continue;Beam(iron,p0,p1,cfg.wireWidth);
                        if(band==2&&step%2==1){var center=(p0+p1)*.5f;var side=Vector3.Cross(Vector3.up,(p1-p0).normalized)*.09f;
                            Beam(iron,center-side-Vector3.up*.07f,center+side+Vector3.up*.07f,cfg.wireWidth*.7f);}
                    }
                }
                if(torn||k%cfg.meshEvery!=0)continue;
                // Sparse torn diamonds between the surviving strands; omit one corner of every panel.
                for(int row=0;row<2;row++)for(int col=0;col<5;col++){
                    if(row==0&&col>=3)continue;
                    float t=(col+.5f)/5f,h=.24f+row*.31f;
                    var left=Wire(t-.1f,h+.155f);var top=Wire(t,h+.31f);var right=Wire(t+.1f,h+.155f);var bottom=Wire(t,h);
                    if(field.RailDistance(left)<3||field.RailDistance(right)<3)continue;
                    Beam(iron,left,top,cfg.wireWidth*.75f);Beam(iron,top,right,cfg.wireWidth*.75f);
                    Beam(iron,right,bottom,cfg.wireWidth*.75f);Beam(iron,bottom,left,cfg.wireWidth*.75f);
                }
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width){if((a-b).sqrMagnitude<.000001f)return;
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));}
    }
}
