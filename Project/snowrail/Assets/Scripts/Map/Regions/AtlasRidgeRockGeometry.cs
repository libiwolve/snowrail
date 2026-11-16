using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Same supporting cell and footprint as the old boulder; no new geological facts.
    public static class AtlasRidgeRockGeometry
    {
        public static void Add(AtlasMesh rock,AtlasMesh snow,Vector3 p,float radius,float draw,Quaternion rotation,AtlasRidgeRockProfile style){
            float height=radius*(.55f+.25f*draw);
            if(draw<style.splitChance){
                Face(rock,snow,p+rotation*new Vector3(-.27f*radius,0,0),rotation,.36f*radius,.40f*radius,height,style.snowCover,draw);
                Face(rock,snow,p+rotation*new Vector3(.34f*radius,0,-.07f*radius),rotation,.25f*radius,.30f*radius,height*.62f,style.snowCover*.82f,1-draw);
            }else{
                Face(rock,snow,p,rotation,.69f*radius,.41f*radius,height,style.snowCover,draw);
            }
        }
        static void Face(AtlasMesh rock,AtlasMesh snow,Vector3 p,Quaternion rotation,float rx,float rz,float h,float cover,float draw){
            var baseRing=new Vector3[6];var ledge=new Vector3[6];var top=new Vector3[6];
            var crest=p+rotation*new Vector3(-rx*.12f,h*.86f,rz*.08f);
            for(int k=0;k<6;k++){
                float angle=(30+k*60)*Mathf.Deg2Rad;
                var side=new Vector3(Mathf.Cos(angle)*rx,0,Mathf.Sin(angle)*rz);
                baseRing[k]=p+rotation*side;
                ledge[k]=p+rotation*(side*(k%2==0?.86f:.94f)+Vector3.up*h*.29f);
                float y=h*(.61f+.27f*(.5f+.5f*Mathf.Sin(k*1.7f+draw*4)));
                top[k]=p+rotation*(side*(k%3==0?.67f:.80f)+new Vector3(-rx*.12f,y,rz*.08f));
            }
            for(int k=0;k<6;k++){
                int n=(k+1)%6;
                rock.Quad(baseRing[k],ledge[k],ledge[n],baseRing[n]);
                rock.Quad(ledge[k],top[k],top[n],ledge[n]);
                rock.Triangle(crest,top[n],top[k]);
                // Let snow reach one shoulder instead of drawing the same central white cap.
                int shoulder=Mathf.FloorToInt(draw*6)%6;
                float Cover(int i)=>i==shoulder||i==(shoulder+1)%6?1:cover*(.4f+.5f*(.5f+.5f*Mathf.Sin(i*1.9f+draw*7)));
                float a=Cover(k),b=Cover(n);
                var sa=Vector3.Lerp(crest,top[k],a)+Vector3.up*.008f;
                var sb=Vector3.Lerp(crest,top[n],b)+Vector3.up*.008f;
                snow.Triangle(crest+Vector3.up*.008f,sb,sa);
            }
        }
    }
}
