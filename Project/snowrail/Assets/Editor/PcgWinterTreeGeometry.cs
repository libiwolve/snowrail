using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Three distinct branch structures; sparse foliage belongs to branch tips rather than solid tiers.
    public static class PcgWinterTreeGeometry
    {
        public static Mesh Build(int species,int variant,string name,PcgTreeSnowStyle style=null){
            var b=new JourneyArtGeometry.Builder();
            var bark=species==2?new Color(.60f,.64f,.62f):new Color(.25f,.22f,.18f);
            var snow=style?style.snow:new Color(.78f,.83f,.83f);bool bare=variant==2;
            void Foliage(Vector3 center,Vector3 radius,Color color,int seed)=>Clump(b,center,radius,color,seed,style?style.Cap(variant,seed):0,snow);
            Vector3 Trunk(float y)=>new Vector3(Mathf.Sin(y*1.5f+species)*.035f,y-.07f,Mathf.Sin(y*.7f)*.04f);
            for(int i=0;i<8;i++)b.Beam(Trunk(i*.49f),Trunk((i+1)*.49f),Mathf.Lerp(.085f,.025f,i/8f),bark);
            if(species==2){
                for(int i=1;i<7;i++){
                    var p=Trunk(i*.49f);b.Beam(p+Vector3.right*.061f,p+Vector3.right*.063f+Vector3.up*.055f,.021f,new Color(.22f,.26f,.25f));
                }
                for(int i=0;i<8;i++){
                    float y=.9f+i*.31f,a=i*2.399f+.7f;
                    var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var root=Trunk(y);var fork=root+dir*(.35f+(i%3)*.11f)+Vector3.up*.42f;
                    var tip=fork+dir*.23f+Vector3.up*(.55f-i*.035f);
                    b.Beam(root,fork,.032f,bark);b.Beam(fork,tip,.018f,bark);
                    var side=Vector3.Cross(dir,Vector3.up);
                    b.Beam(fork,tip+side*.3f-Vector3.up*.12f,.012f,bark);
                    b.Beam(tip,tip+dir*.16f+Vector3.up*.26f,.008f,bark);
                    if(!bare&&i%3!=0)Foliage(tip-Vector3.up*.12f,new Vector3(.20f,.16f,.24f),new Color(.39f,.38f,.28f),i);
                    if(variant==1&&i%2==0)b.Beam(root+Vector3.up*.04f,fork+Vector3.up*.04f,.035f,snow);
                }
            }else{
                int tiers=species==0?7:6;
                for(int tier=0;tier<tiers;tier++){
                    float y=.7f+tier*(species==0?.43f:.48f),length=(species==0?.81f:1.05f)*(1-tier/(float)(tiers+1));
                    int branches=species==0?5:4;
                    for(int j=0;j<branches;j++){
                        float a=j*Mathf.PI*2/branches+tier*1.37f+variant*.35f;
                        var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var side=Vector3.Cross(dir,Vector3.up);
                        var root=Trunk(y);var middle=root+dir*(length*.58f)-Vector3.up*.07f;
                        var tip=root+dir*length+Vector3.up*(species==0?.03f:.12f);
                        b.Beam(root,middle,.026f,bark);b.Beam(middle,tip,.015f,bark);
                        for(int twig=0;twig<2;twig++){
                            var split=Vector3.Lerp(middle,tip,.3f+twig*.35f);
                            var end=split+side*((twig==0?-1:1)*length*.28f)+dir*length*.17f+Vector3.up*.10f;
                            b.Beam(split,end,.009f,bark);
                            if(!bare&&(species==0||(j+tier+twig+variant)%3!=0)){
                                var color=species==0?new Color(.105f,.205f,.18f):Color.Lerp(new Color(.35f,.29f,.16f),new Color(.52f,.44f,.25f),(j+tier%2)/5f);
                                // Broad branch-tip masses remain legible against snow at sandbox scale.
                                float span=species==0?.31f:.24f;
                                Foliage(Vector3.Lerp(split,end,.6f),new Vector3(span,species==0?.15f:.13f,span*.8f),color,j+tier);
                            }
                        }
                        if(!bare){
                            if(species==0)Foliage(Vector3.Lerp(root,tip,.58f)+Vector3.up*.10f,new Vector3(length*.48f,.28f,length*.42f),new Color(.11f,.22f,.19f),tier+j);
                            else if((tier+j+variant)%3!=1)Foliage(Vector3.Lerp(middle,tip,.72f),new Vector3(.28f,.15f,.22f),new Color(.46f,.39f,.22f),tier+j);
                        }
                        if(variant==1&&(j+tier)%3==0)b.Beam(Vector3.Lerp(root,middle,.25f)+Vector3.up*.042f,middle+Vector3.up*.042f,style?style.branchSnowWidth:.045f,snow);
                    }
                }
                if(!bare&&species==0)Foliage(Trunk(3.65f),new Vector3(.17f,.27f,.17f),new Color(.12f,.23f,.20f),1);
            }
            return b.Mesh(name);
        }
        static void Clump(JourneyArtGeometry.Builder b,Vector3 c,Vector3 r,Color color,int seed,float cap,Color snow){
            var top=c+Vector3.up*r.y;var bottom=c-Vector3.up*r.y*.4f;
            for(int i=0;i<5;i++){
                float a=(i*72+seed*31)*Mathf.Deg2Rad,n=a+72*Mathf.Deg2Rad;
                var u=c+new Vector3(Mathf.Cos(a)*r.x,Mathf.Sin(i+seed)*r.y*.12f,Mathf.Sin(a)*r.z);
                var v=c+new Vector3(Mathf.Cos(n)*r.x,Mathf.Sin(i+1+seed)*r.y*.12f,Mathf.Sin(n)*r.z);
                if(cap<=0)b.Triangle(u,top,v,color);
                else{
                    // Split the original top face in place; canopy outline and clearance stay identical.
                    var su=Vector3.Lerp(top,u,cap);var sv=Vector3.Lerp(top,v,cap);
                    b.Triangle(su,top,sv,snow);
                    b.Triangle(u,su,sv,color);b.Triangle(u,sv,v,color);
                }
                b.Triangle(v,bottom,u,color*.88f);
            }
        }
    }
}
