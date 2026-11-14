using UnityEngine;
using UnityEditor;

namespace Snowrail.ArtTools
{
    // Sealed exterior model; no weapon functionality or underground playable space.
    internal static class WinterImpactRuinModels
    {
        static readonly Color Snow=new Color32(218,228,229,255), Ash=new Color32(72,78,78,255),
            Stone=new Color32(110,119,120,255), Concrete=new Color32(142,151,149,255), Iron=new Color32(63,76,73,255), Rust=new Color32(109,78,62,255);
        public static GameObject Create(string folder)
        {
            var root=new GameObject("覆雪弹坑与废弃导弹井");
            var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Ruins.mat");
            if(!material){material=new Material(Shader.Find("Snowrail/Journey Art")){name="旧战场冷灰与积雪"};AssetDatabase.CreateAsset(material,folder+"/Ruins.mat");}
            var crater=new JourneyArtGeometry.Builder();
            // Straight hexagonal macro edges with broken shorter facets and terraces.
            const int N=36;
            Vector3 Point(int i,float radius,float y,float variation){
                int side=(i%N)/6;float t=(i%6)/6f;
                Vector3 Corner(int s)=>new Vector3(Mathf.Sin(s*Mathf.PI/3),0,Mathf.Cos(s*Mathf.PI/3));
                var v=Vector3.Lerp(Corner(side),Corner(side+1),t)*radius;
                float noise=Mathf.Sin(i*2.13f)*variation;v*=1+noise*.025f;v.y=y+noise;return v;
            }
            float[] radius={0,8.8f,14.0f,18.0f,22.8f,24.2f,29.0f,34.0f};
            float[] height={.08f,.08f,.8f,2.5f,6.2f,6.8f,1.8f,-.2f};
            Color[] tint={Ash,Ash,Stone,Stone,Concrete,Snow,Snow};
            for(int ring=0;ring<radius.Length-1;ring++)for(int i=0;i<N;i++){
                float v0=ring<=1?0:ring>=4?.35f:.15f,v1=ring==0?0:ring>=3?.35f:.15f;
                var a=Point(i,radius[ring],height[ring],v0);var b=Point(i+1,radius[ring],height[ring],v0);
                var c=Point(i+1,radius[ring+1],height[ring+1],v1);var d=Point(i,radius[ring+1],height[ring+1],v1);
                var color=ring==0?Ash:Color.Lerp(tint[ring],ring<4?Ash:Concrete,(i%7)*.035f);
                if(ring>=2&&ring<=4&&i%9>=5)color=Color.Lerp(Snow,Stone,ring==2?.3f:.08f);
                crater.Triangle(a,c,b,color);crater.Triangle(a,d,c,color);
            }
            // Irregular windblown snow remains in the sheltered floor without filling the depression.
            crater.Triangle(new Vector3(-5,.10f,-1),new Vector3(-3,.10f,3),new Vector3(1,.10f,2),Snow);
            crater.Triangle(new Vector3(-5,.10f,-1),new Vector3(1,.10f,2),new Vector3(2,.10f,-1),Snow);
            // Vertical buried skirt prevents a floating outer edge on the chosen shallow slope.
            for(int i=0;i<N;i++){
                var a=Point(i,34,-.2f,.35f);var b=Point(i+1,34,-.2f,.35f);var c=b-Vector3.up*2.5f;var d=a-Vector3.up*2.5f;
                crater.Triangle(a,c,b,Stone);crater.Triangle(a,d,c,Stone);
            }
            Add(root,"六边破碎坑缘与积雪坑底",crater,material,folder+"/Crater.asset");
            var ruins=new JourneyArtGeometry.Builder();
            void Box(Vector3 at,Vector3 size,Color color,float yaw=0){
                var q=Quaternion.Euler(0,yaw,0);Vector3 P(float x,float y,float z)=>at+q*Vector3.Scale(new Vector3(x,y,z),size*.5f);
                void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d){ruins.Triangle(a,b,c,color);ruins.Triangle(a,c,d,color);}
                Face(P(-1,1,-1),P(-1,1,1),P(1,1,1),P(1,1,-1));
                Face(P(-1,-1,-1),P(1,-1,-1),P(1,-1,1),P(-1,-1,1));
                Face(P(-1,-1,1),P(1,-1,1),P(1,1,1),P(-1,1,1));
                Face(P(1,-1,-1),P(-1,-1,-1),P(-1,1,-1),P(1,1,-1));
                Face(P(-1,-1,-1),P(-1,-1,1),P(-1,1,1),P(-1,1,-1));
                Face(P(1,-1,1),P(1,-1,-1),P(1,1,-1),P(1,1,1));
            }
            var silo=new Vector3(28,0,4);
            Box(silo+Vector3.down*.8f,new Vector3(11,2,12),Concrete);
            // Black floor is closed, slightly above the shared ground; rim makes the shaft readable.
            Box(silo+Vector3.up*.24f,new Vector3(6.2f,.08f,6.2f),new Color32(27,34,36,255));
            for(int i=0;i<12;i++){
                float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                Vector3 P(float radius,float angle,float y)=>silo+new Vector3(Mathf.Sin(angle)*radius,y,Mathf.Cos(angle)*radius);
                var u=P(4.6f,a,1.1f);var v=P(4.6f,b,1.1f);var w=P(3.1f,b,1.1f);var x=P(3.1f,a,1.1f);
                ruins.Triangle(u,v,w,i%4==0?Concrete:Snow);ruins.Triangle(u,w,x,i%4==0?Concrete:Snow);
                ruins.Triangle(x,w,P(3.1f,b,.26f),Iron);ruins.Triangle(x,P(3.1f,b,.26f),P(3.1f,a,.26f),Iron);
                ruins.Triangle(u,P(4.6f,a,.2f),P(4.6f,b,.2f),Concrete);ruins.Triangle(u,P(4.6f,b,.2f),v,Concrete);
            }
            // Displaced paired hatch slabs, weathered ribs, and a few exposed reinforcement bars.
            Box(new Vector3(28,.6f,11.5f),new Vector3(6.6f,.7f,3),Iron,12);
            Box(new Vector3(27,.99f,11.5f),new Vector3(4.5f,.12f,2.5f),Snow,12);
            for(int i=0;i<4;i++)Box(new Vector3(25.6f+i*1.45f,1.05f,11.5f),new Vector3(.16f,.2f,2.7f),Rust,12);
            // Low collapsed command shelter: incomplete walls and a displaced roof, no furnished interior.
            var bunker=new Vector3(28,0,-13);
            Box(bunker+Vector3.down*.6f,new Vector3(12,1.5f,8),Concrete);
            Box(bunker+new Vector3(-5,1.1f,0),new Vector3(.65f,2.2f,7),Concrete);
            Box(bunker+new Vector3(0,1.3f,3),new Vector3(10.5f,2.6f,.6f),Stone);
            Box(bunker+new Vector3(4.9f,.6f,1.5f),new Vector3(.6f,1.2f,3),Concrete);
            Box(bunker+new Vector3(-2,2.6f,1.4f),new Vector3(6.5f,.45f,3.7f),Concrete,-8);
            Box(bunker+new Vector3(-2,2.86f,1.4f),new Vector3(6.2f,.10f,3.4f),Snow,-8);
            Box(bunker+new Vector3(2,.5f,-2.5f),new Vector3(4,.55f,2.7f),Concrete,25);
            for(int i=0;i<8;i++){
                var at=bunker+new Vector3(-3.8f+i*1.05f,1.8f+Mathf.Sin(i)*.25f,3.1f);
                ruins.Beam(at,at+new Vector3(.3f,.8f,-.2f),.055f,Rust);
            }
            // Broken perimeter; gaps and outward-fallen sections keep the ruin legible.
            for(int i=0;i<9;i++){
                float z=-21+i*4.7f;var baseAt=new Vector3(36,-.5f,z);
                var top=baseAt+new Vector3(i==3?1.8f:0,i==3?1.1f:3.0f,0);
                ruins.Beam(baseAt,top,.095f,Iron);
                if(i<8&&i!=2&&i!=5)for(int j=0;j<3;j++)ruins.Beam(new Vector3(36,.55f+j*.65f,z),new Vector3(36,.55f+j*.65f,z+4.7f),.035f,Rust);
            }
            // One toppled warning panel, no UI prompt or invented operating mechanism.
            Box(new Vector3(22,1.0f,-21),new Vector3(2.0f,1.2f,.13f),Iron,-20);
            Box(new Vector3(22,.2f,-21),new Vector3(.12f,2.0f,.12f),Rust,-20);
            for(int i=0;i<16;i++){
                float a=i*2.39f;var p=new Vector3(Mathf.Sin(a)*(20+i%3),.12f,Mathf.Cos(a)*(20+i%3));
                Box(p,new Vector3(.8f+(i%3)*.35f,.45f,.7f),i%3==0?Snow:Stone,i*37);
            }
            Add(root,"废弃井口断墙围栏与碎块",ruins,material,folder+"/MilitaryRemains.asset");
            root.transform.Find("废弃井口断墙围栏与碎块").localPosition=Vector3.right*12;
            return root;
        }
        static void Add(GameObject root,string name,JourneyArtGeometry.Builder geometry,Material mat,string path)
        {
            var built=geometry.Mesh(name);var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh){EditorUtility.CopySerialized(built,mesh);Object.DestroyImmediate(built);EditorUtility.SetDirty(mesh);}
            else{mesh=built;AssetDatabase.CreateAsset(mesh,path);}
            var go=new GameObject(name);go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
    }
}
