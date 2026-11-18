using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>Render source biome IDs. Texture detail never changes water, terrain identity or coverage.</summary>
    public static class ExpeditionSurfaceBaker
    {
        private sealed class Pixels
        {
            public Color32[] colors;public int width,height;
            public float tile,opacity;public Color tint;
            public bool vary,rotate;
            public Color At(float x,float z)
            {
                if(!vary)return Sample(x,z);
                float gx=x/tile,gz=z/tile;
                int ix=Mathf.FloorToInt(gx),iz=Mathf.FloorToInt(gz);
                float fx=Mathf.SmoothStep(0,1,gx-ix),fz=Mathf.SmoothStep(0,1,gz-iz);
                // Shared corner hashes make the blend continuous across patch boundaries.
                return Color.Lerp(
                    Color.Lerp(Variant(x,z,ix,iz),Variant(x,z,ix+1,iz),fx),
                    Color.Lerp(Variant(x,z,ix,iz+1),Variant(x,z,ix+1,iz+1),fx),fz);
            }
            private Color Variant(float x,float z,int ix,int iz)
            {
                uint hash=unchecked((uint)ix*1597334677u^(uint)iz*3812015801u^2246822519u);
                hash^=hash>>16;hash=unchecked(hash*3266489917u);hash^=hash>>13;
                if(rotate)
                {
                    if((hash&1)!=0){float t=x;x=z;z=t;}
                    if((hash&2)!=0)x=-x;
                    if((hash&4)!=0)z=-z;
                }
                float ox=(hash&65535)/65535f*tile,oz=(hash>>16)/65535f*tile;
                return Sample(x+ox,z+oz);
            }
            private Color Sample(float x,float z)
            {
                float u=x/tile-Mathf.Floor(x/tile),v=z/tile-Mathf.Floor(z/tile);
                float fx=u*width,fy=v*height;int ix=(int)fx,iy=(int)fy;
                Color a=colors[(iy%height)*width+ix%width];
                Color b=colors[(iy%height)*width+(ix+1)%width];
                Color c=colors[((iy+1)%height)*width+ix%width];
                Color d=colors[((iy+1)%height)*width+(ix+1)%width];
                return Color.Lerp(Color.Lerp(a,b,fx-ix),Color.Lerp(c,d,fx-ix),fy-iy)*tint;
            }
        }
        private static float[] SmoothHeight(ExpeditionMapPlan plan)
        {
            var source=(float[])plan.Height.Clone();var target=new float[source.Length];
            int radius=Mathf.Max(1,Mathf.RoundToInt(.18f*plan.GridW/plan.MapWidth));
            for(int pass=0;pass<4;pass++)
            {
                for(int y=0;y<plan.GridH;y++)for(int x=0;x<plan.GridW;x++)
                {
                    int i=y*plan.GridW+x;if(!plan.HeightKnown[i]){target[i]=source[i];continue;}
                    float sum=0;int count=0;
                    for(int k=-radius;k<=radius;k++)
                    {
                        int xx=pass%2==0?Mathf.Clamp(x+k,0,plan.GridW-1):x;
                        int yy=pass%2==1?Mathf.Clamp(y+k,0,plan.GridH-1):y;
                        int j=yy*plan.GridW+xx;if(!plan.HeightKnown[j])continue;
                        sum+=source[j];count++;
                    }
                    target[i]=count>0?sum/count:source[i];
                }
                var temp=source;source=target;target=temp;
            }
            return source;
        }

        public static Texture2D Bake(ExpeditionMapPlan plan,ExpeditionSurfaceArt art,int width,int height,Func<float,float,Color> paper)
        {
            if(plan.Theme==null||plan.Theme.Length!=plan.GridW*plan.GridH)throw new ArgumentException("缺少沙盘主题网格");
            var layers=art.RequireLayers();var textures=new Pixels[13];
            for(int i=0;i<13;i++)textures[i]=new Pixels {
                colors=layers[i].texture.GetPixels32(),width=layers[i].texture.width,height=layers[i].texture.height,
                tile=Mathf.Max(.2f,layers[i].tileSize),opacity=layers[i].opacity,tint=layers[i].tint,
                vary=art.varyTileDetails,rotate=i!=(int)ExpeditionBiome.Water };
            var pixels=new Color32[width*height];
            // Smooth the presentation height only; authoritative per-cell elevations remain untouched.
            var displayHeight=SmoothHeight(plan);
            int gw=plan.GridW,gh=plan.GridH;
            var ink=art.ink;float strength=art.reliefStrength,boundary=art.boundaryInk;
            System.Threading.Tasks.Parallel.For(0,height,y=> {
                float v=(y+.5f)/height,pz=(v-.5f)*plan.MapLength;
                for(int x=0;x<width;x++)
                {
                    float u=(x+.5f)/width,px=(u-.5f)*plan.MapWidth;
                    int gx=Mathf.Min(gw-1,(int)(u*gw)),gy=Mathf.Min(gh-1,(int)(v*gh));
                    int index=gy*gw+gx,id=plan.Theme[index];
                    Color paperColor=paper(u,v);
                    if(id==255){pixels[y*width+x]=paperColor;continue;}
                    Color col=textures[id].At(px,pz);
                    // Narrow transitions only between land biomes. Water/unknown boundaries remain exact.
                    float fx=u*gw-.5f,fy=v*gh-.5f;
                    int x0=Mathf.FloorToInt(fx),y0=Mathf.FloorToInt(fy);
                    Color mixed=Color.clear;float total=0;
                    for(int dy=0;dy<=1;dy++)for(int dx=0;dx<=1;dx++)
                    {
                        int cx=Mathf.Clamp(x0+dx,0,gw-1),cy=Mathf.Clamp(y0+dy,0,gh-1);
                        int other=plan.Theme[cy*gw+cx];
                        if(other==255 || (other==11)!=(id==11))continue;
                        float weight=(dx==0?1-(fx-x0):fx-x0)*(dy==0?1-(fy-y0):fy-y0);
                        mixed+=textures[other].At(px,pz)*weight;total+=weight;
                    }
                    if(total>.001f)col=mixed/total;
                    int l=gy*gw+Mathf.Max(0,gx-1),r=gy*gw+Mathf.Min(gw-1,gx+1);
                    int b=Mathf.Max(0,gy-1)*gw+gx,t=Mathf.Min(gh-1,gy+1)*gw+gx;
                    if(id!=11 && plan.HeightKnown[index])
                    {
                        float dx=plan.HeightKnown[l]&&plan.HeightKnown[r]?displayHeight[r]-displayHeight[l]:0;
                        float dz=plan.HeightKnown[b]&&plan.HeightKnown[t]?displayHeight[t]-displayHeight[b]:0;
                        float shade=Mathf.Clamp(1+(-dx*.6f+dz*.4f)*strength*2,.82f,1.12f);
                        col*=shade;
                    }
                    bool edge=plan.Theme[l]!=id || plan.Theme[r]!=id || plan.Theme[b]!=id || plan.Theme[t]!=id;
                    if(edge)col=Color.Lerp(col,ink,boundary*(id==11?1f:.45f));
                    float border=Mathf.Min(Mathf.Min(u,1-u)*plan.MapWidth,Mathf.Min(v,1-v)*plan.MapLength);
                    float alpha=textures[id].opacity*Mathf.SmoothStep(0,1,Mathf.Clamp01(border/.12f));
                    var output=Color.Lerp(paperColor,col,alpha);output.a=1;
                    pixels[y*width+x]=output;
                }
            });
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false) {
                name="PCG_ContextTerrain",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);texture.Apply(false,false);return texture;
        }
    }
}
