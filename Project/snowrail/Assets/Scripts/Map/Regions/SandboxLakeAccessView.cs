using UnityEngine;
namespace Snowrail.Map.Regions {
 public static class SandboxLakeAccessView {
  public const string RootName="湖岸木阶与过轨踏板";
  public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent){
   var access=plan.opening?.lakeAccess;if(access==null)return;
   var art=profile.openingArt;var wood=new AtlasMesh();var snow=new AtlasMesh();
   bool Owner(Vector3 p)=>plan.Coordinates(p,out int ri,out _,out _)&&ri==region;
   foreach(var flight in access.flights){
    var p=flight.treads;
    Vector3 Right(int i){var a=p[Mathf.Max(0,i-1)];var b=p[Mathf.Min(p.Length-1,i+1)];a.y=b.y=0;return Vector3.Cross(Vector3.up,(b-a).normalized)*access.width*.5f;}
    for(int i=1;i<p.Length;i++){
     if(!Owner((p[i]+p[i-1])*.5f))continue;
     var a=p[i-1];var b=p[i];float top=Mathf.Max(a.y,b.y);a.y=b.y=top;
     var ra=Right(i-1);var rb=Right(i);var down=Vector3.down*.10f;
     wood.Quad(a-ra,b-rb,b+rb,a+ra);wood.Quad(a-ra+down,a-ra,a+ra,a+ra+down);
     wood.Quad(b+rb+down,b+rb,b-rb,b-rb+down);wood.Quad(a-ra,a-ra+down,b-rb+down,b-rb);wood.Quad(a+ra,b+rb,b+rb+down,a+ra+down);
     if(Vector3.Distance(a,access.crossing)>3&&Vector3.Distance(b,access.crossing)>3){
      foreach(int s in new[]{-1,1}){
       var u=a+ra*s+Vector3.up*.72f;var v=b+rb*s+Vector3.up*.72f;
       wood.Box((u+v)*.5f,new Vector3(.045f,.055f,Vector3.Distance(u,v)+.025f),Quaternion.LookRotation(v-u));
       if(i%4==0||i==1)wood.Box(b+rb*s+Vector3.up*.36f,new Vector3(.065f,.72f,.065f),Quaternion.identity);
      }
     }
     if(i%5==0){var c=(a+b)*.5f;var side=(ra+rb).normalized;var foot=Vector2.Min(flight.feet[i],flight.feet[i-1]);
      foreach(int s in new[]{-1,1}){float y=s<0?foot.x:foot.y;var f=c+side*(s*access.width*.36f);wood.Box(new Vector3(f.x,(top+y-.15f)*.5f,f.z),new Vector3(.12f,Mathf.Max(.1f,top-y+.15f),.12f),Quaternion.identity);}
     }
     if(i%7<3&&Vector3.Distance((a+b)*.5f,access.crossing)>3){var c=(a+b)*.5f;var forward=b-a;forward.y=0;snow.Box(c+ra*.80f+Vector3.up*.009f,new Vector3(access.width*.12f,.012f,Vector3.Distance(a,b)*1.02f),Quaternion.LookRotation(forward));}
    }
   }
   if(Owner(access.crossing)){
    foreach(var pier in access.piers)wood.Box((pier.top+pier.bottom)*.5f,new Vector3(.12f,Mathf.Max(.1f,pier.top.y-pier.bottom.y),.12f),Quaternion.identity);
    var forward=access.railForward;var right=Vector3.Cross(Vector3.up,forward).normalized;
    Vector3 Point(float x,float z)=>access.crossing+right*x+forward*(z/Mathf.Max(.001f,new Vector2(forward.x,forward.z).magnitude));
    // Two 0.20m flangeways centred on the existing +/-0.38m rails.
    foreach(var strip in new[]{new Vector2(-access.halfSpan,-.48f),new Vector2(-.28f,.28f),new Vector2(.48f,access.halfSpan)}){
     int n=Mathf.CeilToInt((strip.y-strip.x)/.27f);
     for(int i=0;i<n;i++){
      float x0=Mathf.Lerp(strip.x,strip.y,i/(float)n)+.006f,x1=Mathf.Lerp(strip.x,strip.y,(i+1)/(float)n)-.006f;
      var a=Point(x0,-access.width*.5f);var b=Point(x1,-access.width*.5f);var c=Point(x1,access.width*.5f);var d=Point(x0,access.width*.5f);
      var down=Vector3.down*.10f;wood.Quad(a,d,c,b);wood.Quad(a,b,b+down,a+down);wood.Quad(d,d+down,c+down,c);wood.Quad(a,a+down,d+down,d);wood.Quad(b,c,c+down,b+down);
     }
    }
   }
   wood.Build(RootName,parent,art.lakeWalkWood);snow.Build(RootName+" · 残雪",parent,art.lakeWalkSnow);
  }
 }
}
