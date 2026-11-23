using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasBrokenBridgeView
    {
        // Two short, folded remnants leave a clear hole between the original banks.
        // They inherit the real rail heading and river surface, never create a new crossing.
        public static void BuildEnd(AtlasBridgeProfile cfg,RegionAtlasField field,Vector3 center,Vector3 into,Vector3 right,float gap,bool far,
            AtlasMesh iron,AtlasMesh wood,AtlasMesh rock,AtlasMesh snow){
            float reach=Mathf.Min(cfg.bayLength,gap*(far?.27f:.34f));
            var hinge=center-into*.45f-Vector3.up*.18f;
            var tip=center+into*reach;
            tip.y=Mathf.Max(field.HeightAt(tip)+.12f,center.y-(far?1.2f:1.65f));
            // A sideways twist makes the two broken spans distinct, while keeping them inside the missing crossing.
            tip+=right*(far?-.13f:.16f);
            foreach(float sign in new[]{-1f,1f}){
                var a=hinge+right*sign*cfg.halfWidth;
                var b=Vector3.Lerp(hinge,tip,.52f)+right*sign*cfg.halfWidth;
                var c=tip+right*sign*(cfg.halfWidth*.85f);
                var topA=a+Vector3.up*cfg.sideHeight;
                var topB=b+Vector3.up*(cfg.sideHeight*(sign>0?.82f:1.05f));
                var torn=c+Vector3.up*(cfg.sideHeight*(sign>0?.38f:.66f))-into*.12f;
                Beam(iron,a,b,cfg.memberWidth*1.7f);Beam(iron,b,c,cfg.memberWidth*1.7f);
                Beam(iron,topA,topB,cfg.memberWidth*1.3f);Beam(iron,topB,torn,cfg.memberWidth*1.3f);
                Beam(iron,a,topA,cfg.memberWidth);Beam(iron,b,topB,cfg.memberWidth);
                Beam(iron,a,topB,cfg.memberWidth);Beam(iron,topB,c,cfg.memberWidth);
                Beam(iron,c,torn+into*.25f-right*sign*.2f,cfg.memberWidth*.8f);
            }
            for(int i=0;i<4;i++){
                var at=Vector3.Lerp(hinge,tip,(i+.25f)/4);
                float span=i==3?cfg.halfWidth*.65f:cfg.halfWidth*1.95f;
                var rotation=Quaternion.LookRotation(into)*Quaternion.Euler(7+(far?8:0),i==3?24:0,i==2?9:0);
                wood.Box(at+Vector3.up*.02f,new Vector3(span,.12f,.21f),rotation);
                if(i==0||i==2)snow.Box(at+Vector3.up*.095f,new Vector3(span*.68f,.045f,.17f),rotation);
            }
            var basePoint=center-into*.85f;float ground=field.HeightAt(basePoint),top=center.y-.28f;
            if(top>ground+.12f)AtlasLongBridgeView.Pier(rock,basePoint,into,ground-.3f,top,cfg.halfWidth);
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
