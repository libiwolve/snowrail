using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Exploration
{
    // Small ink symbols for the weather card; no weather simulation or per-frame mesh updates.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ExpeditionWeatherSymbol : MaskableGraphic
    {
        WeatherType weather;
        public WeatherType Weather => weather;
        public void SetWeather(WeatherType value)
        {
            if(weather==value)return;
            weather=value;SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch(weather)
            {
                case WeatherType.Clear:
                    Circle(mesh,Vector2.zero,.21f);
                    for(int i=0;i<8;i++){var d=Direction(i*Mathf.PI/4);Line(mesh,d*.29f,d*.41f);}
                    break;
                case WeatherType.MoonlitNight:
                    // The inner arc gives a crescent without painting a background-coloured disc.
                    Arc(mesh,new Vector2(.04f,0),.36f,65,295);
                    Arc(mesh,new Vector2(.26f,0),.33f,109,251);
                    Star(mesh,new Vector2(.36f,.29f),.07f);
                    break;
                case WeatherType.Aurora:
                    for(int row=0;row<3;row++)
                        for(int i=0;i<24;i++)
                        {
                            float a=-.7f+i*1.4f/24,b=-.7f+(i+1)*1.4f/24;
                            Line(mesh,new Vector2(a,.22f*Mathf.Sin(a*5)+.15f-row*.15f),new Vector2(b,.22f*Mathf.Sin(b*5)+.15f-row*.15f));
                        }
                    Star(mesh,new Vector2(-.54f,.35f),.04f);Star(mesh,new Vector2(.57f,.32f),.045f);
                    break;
                case WeatherType.IceFog:
                    for(int i=0;i<4;i++){float x=i%2==0?-.55f:-.4f;Line(mesh,new Vector2(x,.27f-i*.18f),new Vector2(-x,.27f-i*.18f));}
                    break;
                default:
                    Cloud(mesh);
                    if(weather==WeatherType.Hail)
                        for(int i=0;i<3;i++){var p=new Vector2((i-1)*.35f,-.25f);Polyline(mesh,p+Vector2.up*.065f,p+Vector2.right*.065f,p+Vector2.down*.065f,p+Vector2.left*.065f,p+Vector2.up*.065f);}
                    else if(weather==WeatherType.Blizzard || weather==WeatherType.Snowstorm)
                    {
                        for(int i=0;i<3;i++)Line(mesh,new Vector2(-.58f+i*.1f,-.12f-i*.12f),new Vector2(.55f+i*.05f,-.21f-i*.12f));
                        Snow(mesh,new Vector2(weather==WeatherType.Blizzard?.55f:.15f,-.3f),.085f);
                        if(weather==WeatherType.Blizzard)Snow(mesh,new Vector2(-.42f,-.34f),.085f);
                    }
                    else {Snow(mesh,new Vector2(-.23f,-.25f),.10f);Snow(mesh,new Vector2(.24f,-.23f),.07f);}
                    break;
            }
        }

        void Cloud(VertexHelper m)=>Polyline(m,new Vector2(-.57f,.04f),new Vector2(-.68f,.13f),new Vector2(-.63f,.27f),new Vector2(-.43f,.30f),new Vector2(-.30f,.43f),new Vector2(-.08f,.43f),new Vector2(.08f,.29f),new Vector2(.31f,.32f),new Vector2(.43f,.19f),new Vector2(.62f,.17f),new Vector2(.68f,.06f),new Vector2(.55f,-.02f),new Vector2(-.57f,.04f));
        void Snow(VertexHelper m,Vector2 p,float size){for(int i=0;i<3;i++){var d=Direction(i*Mathf.PI/3)*size;Line(m,p-d,p+d);}}
        void Star(VertexHelper m,Vector2 p,float size){Line(m,p-Vector2.up*size,p+Vector2.up*size);Line(m,p-Vector2.right*size,p+Vector2.right*size);}
        void Circle(VertexHelper m,Vector2 p,float radius)=>Arc(m,p,radius,0,360);
        void Arc(VertexHelper m,Vector2 p,float radius,float from,float to){for(int i=0;i<32;i++)Line(m,p+Direction(Mathf.Lerp(from,to,i/32f)*Mathf.Deg2Rad)*radius,p+Direction(Mathf.Lerp(from,to,(i+1)/32f)*Mathf.Deg2Rad)*radius);}
        static Vector2 Direction(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        void Polyline(VertexHelper m,params Vector2[] points){for(int i=1;i<points.Length;i++)Line(m,points[i-1],points[i]);}
        void Line(VertexHelper m,Vector2 a,Vector2 b)
        {
            var r=rectTransform.rect;float scale=Mathf.Min(r.width/1.6f,r.height);
            a=r.center+a*scale;b=r.center+b*scale;
            var d=b-a;var n=new Vector2(-d.y,d.x).normalized*Mathf.Max(.7f,scale*.013f);
            int start=m.currentVertCount;
            m.AddVert(a-n,color,Vector2.zero);m.AddVert(a+n,color,Vector2.zero);
            m.AddVert(b+n,color,Vector2.zero);m.AddVert(b-n,color,Vector2.zero);
            m.AddTriangle(start,start+1,start+2);m.AddTriangle(start,start+2,start+3);
        }
    }
}
