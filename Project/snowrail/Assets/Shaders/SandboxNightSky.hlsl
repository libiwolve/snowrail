// Direction-anchored celestial sky. No screen-space texture, geometry pool or
// extra render pass: mountains, foliage and clouds keep their existing occlusion.
float4 _NightSky,_Moon,_MoonColor;float _MoonHalo;
float skyHash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float skyNoise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(skyHash(a),skyHash(a+float2(1,0)),f.x),lerp(skyHash(a+float2(0,1)),skyHash(a+1),f.x),f.y);}
float stars(float3 ray){
 // Stereographic coordinates avoid a seam at the compass wrap and a polar pinch.
 float2 p=ray.xz/(1+max(0,ray.y))*180;
 float2 cell=floor(p),local=frac(p);float seed=skyHash(cell);
 float2 offset=.15+.7*float2(skyHash(cell+37),skyHash(cell+91));
 float radius=lerp(.025,.10,pow(skyHash(cell+17),5));
 float footprint=max(.02,length(fwidth(p))*.6);
 float dotSize=1-smoothstep(radius,radius+footprint,length(local-offset));
 return dotSize*min(1,radius/max(radius,footprint))*step(1-_NightSky.z,seed)*lerp(.35,1,skyHash(cell+63));
}
float3 celestialSky(float3 ray){
 float horizon=smoothstep(.015,.16,ray.y);
 float3 result=stars(ray)*_NightSky.x*_NightSky.y*float3(.72,.82,1)*horizon;
 if(_NightSky.x>0&&_Moon.y>0){
  float3 side=normalize(cross(float3(0,1,0),_Moon.xyz));float3 up=cross(_Moon.xyz,side);
  float2 p=float2(dot(ray,side),dot(ray,up))/max(.001,sin(_Moon.w));
  float r=length(p),aa=max(.02,fwidth(r));
  float disc=(1-smoothstep(1-aa,1+aa,r))*step(0,dot(ray,_Moon.xyz));
  float surface=.65+.35*sqrt(saturate(1-r*r));
  float maria=skyNoise(p*3.6)*.6+skyNoise(p*8.3+21)*.4;
  float markings=lerp(.65,1,smoothstep(.28,.68,maria));
  float halo=exp(-r*r*.08)*_MoonHalo*step(0,dot(ray,_Moon.xyz));
  result+=_MoonColor.rgb*(disc*surface*markings*_NightSky.w+halo)*_NightSky.x*horizon;
 }
 return result;
}
