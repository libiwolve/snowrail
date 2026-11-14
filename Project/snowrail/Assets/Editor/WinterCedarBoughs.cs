using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools {
    // Asymmetrical sprays with a raised spine and pendulous tips. Snow sits on the upper ridge.
    internal static class WinterCedarBoughs {
        public static Mesh Build(int variant,PcgTreeSnowStyle snow){
            var b=new JourneyArtGeometry.Builder();var bark=new Color(.25f,.22f,.19f);
            float Noise(int k)=>Mathf.Repeat(Mathf.Sin((k+variant*41)*12.9898f)*4375.85f,1f);
            Vector3 Stem(float h)=>new Vector3(.055f*Mathf.Sin(h*1.1f),h-.07f,.045f*Mathf.Sin(h*.8f));
            for(int i=0;i<9;i++)b.Beam(Stem(i*.43f),Stem((i+1)*.43f),Mathf.Lerp(.087f,.014f,i/9f),bark);
            int n=variant==2?25:37;
            for(int i=0;i<n;i++){
                float t=(i+.3f)/n,h=.65f+3.02f*t+.13f*(Noise(i+11)-.5f);
                float a=i*2.39996f+.45f*(Noise(i+222)-.5f);
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var side=Vector3.Cross(Vector3.up,dir);
                float len=Mathf.Lerp(1.05f,.19f,t)*Mathf.Lerp(.71f,1.08f,Noise(i+77));
                var start=Stem(h);var mid=start+dir*len*.51f+Vector3.up*(.09f+.09f*t);
                var end=mid+dir*len*.49f-Vector3.up*len*(.12f+.23f*Noise(i+18));
                b.Beam(start,mid,.029f*(1-.55f*t),bark);b.Beam(mid,end,.016f*(1-.4f*t),bark);
                if(variant==2){b.Beam(mid,end+side*len*.32f+Vector3.up*.04f,.010f,bark);continue;}
                var leaf=Color.Lerp(new Color(.085f,.18f,.155f),new Color(.155f,.265f,.22f),Noise(i+6));
                for(int k=0;k<3;k++){
                    float sign=k==0?-1:k==1?1:0;
                    var baseP=Vector3.Lerp(start,mid,k==2?.89f:.54f);
                    var tip=end+side*(len*sign*(.20f+.14f*Noise(i+13*k)))-Vector3.up*(k==2?.09f:.02f);
                    if(k<2)tip-=dir*(len*.12f);
                    var axis=tip-baseP;var wing=Vector3.Cross(Vector3.up,axis).normalized;
                    var spine=baseP+axis*.43f+Vector3.up*(.14f*len+.055f);
                    var l=baseP+axis*.46f+wing*len*.22f-Vector3.up*len*.06f;
                    var r=baseP+axis*.58f-wing*len*.19f-Vector3.up*len*.08f;
                    Surface(baseP,l);Surface(l,tip);Surface(tip,r);Surface(r,baseP);
                    var keel=Vector3.Lerp(baseP,tip,.52f)-Vector3.up*.085f;
                    b.Triangle(baseP,keel,l,leaf*.82f);b.Triangle(l,keel,tip,leaf*.82f);b.Triangle(tip,keel,r,leaf*.82f);b.Triangle(r,keel,baseP,leaf*.82f);
                    void Surface(Vector3 u,Vector3 v){
                        if(Vector3.Cross(u-spine,v-spine).y<0){var q=u;u=v;v=q;}
                        float cover=snow.Cap(variant,i*11+k)*(k==2?1f:.83f);
                        var su=Vector3.Lerp(spine,u,cover);var sv=Vector3.Lerp(spine,v,cover);
                        b.Triangle(spine,su,sv,snow.snow);b.Triangle(su,u,v,leaf);b.Triangle(su,v,sv,leaf);
                    }
                }
            }
            return b.Mesh("WindCedar"+variant);
        }
    }
}
