using System;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions {
 public static partial class SandboxStationModelBuilder {
  public const string OpeningPath=Folder+"/Opening.asset";
  [MenuItem("Snowrail/沙盘/两站演示/更新工业区与湖畔模型")]
  public static void BuildOpening(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("RepairShed",Repair);Save("DutyRoom",s=>House(s,2.6f,2.3f,1.9f,true));
   Save("StoresRoom",Stores);
   Save("LakeHome",LakeHome);
   Save("RecordsRoom",Records);
   Save("ColdHeating",Heating);Save("RadiationFence",s=>Fence(s,false));Save("RadiationWarning",s=>Fence(s,true));
   var profile=AssetDatabase.LoadAssetAtPath<SandboxOpeningProfile>(OpeningPath);
   if(!profile){profile=ScriptableObject.CreateInstance<SandboxOpeningProfile>();AssetDatabase.CreateAsset(profile,OpeningPath);}
   var names=new[]{"RepairShed","DutyRoom","StoresRoom","ColdHeating","LakeHome","RecordsRoom","RadiationFence","RadiationWarning"};
   var roles=new[]{"repair","duty","stores","heating","home","records","fence","warning"};
   profile.models=new SandboxOpeningModel[roles.Length];
   for(int i=0;i<roles.Length;i++)profile.models[i]=new SandboxOpeningModel{role=roles[i],prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+names[i]+".prefab")};
   EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新湖畔记录室模型")]
  public static void BuildRecords(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("RecordsRoom",Records);
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新工业区储物间外观")]
  public static void BuildStores(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("StoresRoom",Stores);
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新修车棚外观")]
  public static void BuildRepair(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("RepairShed",Repair);
  }
  static void Stores(Shape s){
   House(s,2.7f,2.2f,1.7f,false,true);
   // Closed cargo doors, not loot or an assertion about remaining supplies.
   for(int side=-1;side<=1;side+=2){
    float cx=side*.40f;
    for(int plank=0;plank<4;plank++)
     s.Box(1,new Vector3(cx-.28f+plank*.185f,.78f,-1.18f),new Vector3(.17f,1.32f,.055f));
    foreach(float y in new[]{.30f,1.22f})
     s.Box(2,new Vector3(cx,y,-1.22f),new Vector3(.74f,.07f,.035f));
    s.Beam(2,new Vector3(cx-.31f,.33f,-1.24f),new Vector3(cx+.31f,1.19f,-1.24f),.055f,.025f);
    s.Beam(2,new Vector3(side*.13f,.68f,-1.28f),new Vector3(side*.13f,.91f,-1.28f),.035f);
   }
   // Supported loading hood remains inside the original step/crate footprint.
   s.Beam(2,new Vector3(-.94f,1.66f,-1.19f),new Vector3(.94f,1.66f,-1.19f),.10f);
   for(int i=0;i<5;i++){
    float x=-.76f+i*.38f;
    s.Beam(2,new Vector3(x,1.81f,-1.12f),new Vector3(x,1.66f,-1.62f),.37f,.055f);
    s.Beam(4,new Vector3(x,1.85f,-1.12f),new Vector3(x,1.70f,-1.62f),.38f,.035f);
   }
   for(int side=-1;side<=1;side+=2)
    s.Beam(1,new Vector3(side*.85f,1.25f,-1.14f),new Vector3(side*.85f,1.64f,-1.58f),.06f);
   s.Box(3,new Vector3(-1.12f,1.02f,-1.18f),new Vector3(.30f,.45f,.055f));
   for(int i=0;i<3;i++)s.Box(0,new Vector3(-1.12f,.91f+i*.10f,-1.215f),new Vector3(.19f,.025f,.015f));
   s.Crate(new Vector3(1.05f,0,-1.5f));
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新湖畔住宅外观")]
  public static void BuildLakeHomes(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("LakeHome",LakeHome);
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新辐射警示牌模型")]
  public static void BuildRadiationWarning(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站公共材质缺失。");
   Save("RadiationWarning",s=>Fence(s,true));
  }
  static void LakeHome(Shape s){
   House(s,2.6f,2.5f,2.0f,true);
   // Keep the doorway and existing yard clear: fishing gear hangs on the facade.
   // These are exterior props, not available inventory or an occupied-home signal.
   float z=-1.39f;
   s.Beam(1,new Vector3(-1.16f,.18f,z),new Vector3(-1.16f,.79f,z),.045f);
   s.Beam(1,new Vector3(-.43f,.18f,z),new Vector3(-.43f,.79f,z),.045f);
   s.Beam(1,new Vector3(-1.18f,.79f,z),new Vector3(-.41f,.79f,z),.05f);
   // A loose net belly between the frame rails, with a few wooden floats.
   for(int i=0;i<7;i++){
    float x=-1.13f+i*.112f;
    float bottom=.24f-.07f*Mathf.Sin(i*Mathf.PI/6);
    s.Beam(5,new Vector3(x,.76f,z-.035f),new Vector3(x,bottom,z-.065f),.018f);
    if(i%2==0)s.Box(3,new Vector3(x,.76f,z-.05f),new Vector3(.06f,.035f,.04f));
   }
   for(int i=0;i<5;i++){
    float y=.27f+i*.10f;
    s.Beam(5,new Vector3(-1.13f,y,z-.065f),new Vector3(-.79f,y-.07f,z-.075f),.018f);
    s.Beam(5,new Vector3(-.79f,y-.07f,z-.075f),new Vector3(-.46f,y,z-.065f),.018f);
   }
   foreach(float x in new[]{.78f,1.10f}){
    s.Beam(1,new Vector3(x-.06f,.22f,-1.43f),new Vector3(x+.05f,1.87f,-1.39f),.035f);
    s.Beam(1,new Vector3(x-.06f,.25f,-1.43f),new Vector3(x-.03f,.65f,-1.42f),.13f,.035f);
    s.Box(2,new Vector3(x,1.02f,-1.42f),new Vector3(.13f,.035f,.07f));
   }
   // Shallow snow-capped door hood stays inside the old front-step footprint.
   for(int i=0;i<4;i++){
    float x=-.36f+i*.24f;
    s.Beam(1,new Vector3(x,1.88f,-1.27f),new Vector3(x,1.80f,-1.66f),.23f,.055f);
    s.Beam(4,new Vector3(x,1.92f,-1.27f),new Vector3(x,1.84f,-1.66f),.24f,.035f);
   }
   for(int side=-1;side<=1;side+=2)
    s.Beam(1,new Vector3(side*.36f,1.52f,-1.28f),new Vector3(side*.36f,1.77f,-1.61f),.05f);
  }
  static void Records(Shape s){
   House(s,3.1f,2.4f,2.0f,true);
   s.Beam(2,new Vector3(1.1f,0,1),new Vector3(1.1f,4.0f,1),.06f);
   s.Beam(2,new Vector3(.5f,3.7f,1),new Vector3(1.7f,3.7f,1),.045f);
   // A supported shallow porch distinguishes the public room without extending the ground footprint.
   for(int side=-1;side<=1;side+=2){
    s.Beam(1,new Vector3(side*.59f,1.16f,-1.25f),new Vector3(side*.59f,1.79f,-1.73f),.075f);
    s.Beam(2,new Vector3(side*.59f,1.83f,-1.22f),new Vector3(side*.59f,1.73f,-1.79f),.08f);
   }
   for(int i=0;i<5;i++){
    float x=-.60f+i*.30f;
    s.Beam(2,new Vector3(x,1.90f,-1.23f),new Vector3(x,1.78f,-1.79f),.29f,.06f);
    s.Beam(4,new Vector3(x,1.95f,-1.23f),new Vector3(x,1.83f,-1.79f),.30f,.04f);
   }
   s.Box(3,new Vector3(0,1.69f,-1.79f),new Vector3(1.5f,.20f,.07f));
   s.Box(1,new Vector3(0,.67f,-1.32f),new Vector3(.55f,1.25f,.025f));
   s.Beam(2,new Vector3(.18f,.63f,-1.35f),new Vector3(.18f,.81f,-1.35f),.025f);
   // Recessed noticeboard replaces the left window visually; papers are non-interactive map detail.
   s.Box(3,new Vector3(-1.05f,1.2f,-1.36f),new Vector3(.78f,.84f,.08f));
   s.Box(0,new Vector3(-1.05f,1.2f,-1.407f),new Vector3(.65f,.70f,.02f));
   s.Box(5,new Vector3(-1.17f,1.27f,-1.425f),new Vector3(.25f,.38f,.012f),-5);
   s.Box(5,new Vector3(-.88f,1.12f,-1.425f),new Vector3(.22f,.29f,.012f),4);
   s.Box(4,new Vector3(-1.05f,1.65f,-1.36f),new Vector3(.84f,.055f,.16f));
  }
  static void House(Shape s,float width,float depth,float height,bool windows,bool cargoDoor=false){
   s.Box(2,new Vector3(0,-.18f,0),new Vector3(width+.15f,.5f,depth+.15f));
   s.Box(0,new Vector3(0,height*.5f,0),new Vector3(width,height,depth));
   for(float x=-width*.5f+.1f;x<width*.5f;x+=.3f)s.Box(1,new Vector3(x,height*.5f,-depth*.5f-.02f),new Vector3(.24f,height-.08f,.05f));
   Roof(s,width+.4f,depth+.5f,height,.75f);
   s.Box(2,new Vector3(0,.67f,-depth*.5f-.06f),new Vector3(cargoDoor?1.65f:.62f,1.34f,.09f));
   s.Box(1,new Vector3(0,.12f,-depth*.5f-.32f),new Vector3(cargoDoor?1.75f:.9f,.22f,.6f));
   if(windows)foreach(float side in new[]{-1f,1f}){
    s.Box(2,new Vector3(side*width*.34f,1.20f,-depth*.5f-.06f),new Vector3(.54f,.66f,.07f));
    s.Box(5,new Vector3(side*width*.34f,1.20f,-depth*.5f-.105f),new Vector3(.39f,.49f,.02f));
    s.Box(1,new Vector3(side*width*.34f,1.20f,-depth*.5f-.13f),new Vector3(.035f,.5f,.03f));
    s.Box(4,new Vector3(side*width*.34f,.87f,-depth*.5f-.13f),new Vector3(.61f,.07f,.19f));
   }
   s.Box(3,new Vector3(-width*.3f,height+.65f,depth*.25f),new Vector3(.34f,1.25f,.36f));
   s.Box(2,new Vector3(-width*.3f,height+1.3f,depth*.25f),new Vector3(.45f,.12f,.46f));
  }
  static void Roof(Shape s,float width,float depth,float y,float rise){
   // Broad roof planes read at miniature scale; leave exposed eaves on both slopes.
   // Preserve the outer span of the previous 0.3-spaced roof boards.
   float left=-width*.5f+.005f,right=left;
   for(float x=-width*.5f+.15f;x<width*.5f;x+=.3f)right=x+.145f;
   float center=(left+right)*.5f;
   s.Beam(2,new Vector3(center,y,-depth*.5f),new Vector3(center,y+rise,0),right-left,.08f);
   s.Beam(2,new Vector3(center,y+rise,0),new Vector3(center,y,depth*.5f),right-left,.08f);
   RoofSnow(s,left,right,depth,y,rise,-1,new[]{.80f,.74f,.86f,.77f,.84f});
   RoofSnow(s,left,right,depth,y,rise,1,new[]{.94f,.98f,.91f,.97f,.92f});
  }
  static void RoofSnow(Shape s,float minX,float maxX,float depth,float y,float rise,float side,float[] edge){
   // A shallow closed snow cap follows the roof, with a coarse irregular lower edge.
   // Local asymmetry is model dressing, not an assertion about the current weather wind.
   var mesh=s.meshes[4];minX+=.015f;maxX-=.015f;
   for(int i=1;i<edge.Length;i++){
    float left=Mathf.Lerp(minX,maxX,(i-1f)/(edge.Length-1));
    float right=Mathf.Lerp(minX,maxX,i/(edge.Length-1f));
    var a=new Vector3(left,y+rise+.125f,0);
    var b=new Vector3(left,y+rise*(1-edge[i-1])+.125f,side*depth*.5f*edge[i-1]);
    var c=new Vector3(right,y+rise*(1-edge[i])+.125f,side*depth*.5f*edge[i]);
    var d=new Vector3(right,y+rise+.125f,0);
    var top=side>0?new[]{a,b,c,d}:new[]{d,c,b,a};var down=Vector3.down*.06f;
    mesh.Quad(top[0],top[1],top[2],top[3]);
    mesh.Quad(top[3]+down,top[2]+down,top[1]+down,top[0]+down);
    for(int k=0;k<4;k++){int next=(k+1)%4;mesh.Quad(top[k],top[k]+down,top[next]+down,top[next]);}
   }
  }
  static void Repair(Shape s){
   s.Box(2,new Vector3(0,-.15f,0),new Vector3(5.3f,.5f,4.3f));
   s.Box(1,new Vector3(-2.4f,1.5f,0),new Vector3(.23f,3,4));s.Box(1,new Vector3(2.4f,1.5f,0),new Vector3(.23f,3,4));
   s.Box(0,new Vector3(0,1.5f,1.95f),new Vector3(5,3,.2f));Roof(s,5.5f,4.6f,3,1);
   // Open double doors, inspection rails and overhead beam identify a repair shed at map distance.
   for(float x=-2.4f;x<=2.4f;x+=4.8f){s.Box(3,new Vector3(x,1.4f,-2.15f),new Vector3(.7f,2.8f,.18f),x<0?-65:65);}
   // Bring the existing lifting gear towards the open frontage so the roof does
   // not conceal its entire silhouette from the board camera. Visual props only.
   s.Beam(3,new Vector3(-2.3f,2.65f,-1.65f),new Vector3(2.3f,2.65f,-1.65f),.18f);
   s.Cylinder(3,new Vector3(.3f,2.48f,-1.65f),.19f,.20f,Vector3.forward,10);
   s.Beam(2,new Vector3(.24f,2.42f,-1.65f),new Vector3(.24f,1.10f,-1.65f),.035f);
   s.Beam(2,new Vector3(.36f,2.42f,-1.65f),new Vector3(.36f,1.10f,-1.65f),.035f);
   s.Box(3,new Vector3(.30f,1.08f,-1.65f),new Vector3(.24f,.22f,.16f));
   s.Beam(2,new Vector3(.3f,.99f,-1.65f),new Vector3(.3f,.85f,-1.65f),.055f);
   s.Beam(2,new Vector3(.3f,.85f,-1.65f),new Vector3(.45f,.85f,-1.65f),.055f);
   s.Beam(2,new Vector3(.45f,.85f,-1.65f),new Vector3(.45f,.94f,-1.65f),.055f);
   // Sleepers and muted rail heads separate the track from the dark concrete bed.
   for(int i=0;i<8;i++)s.Box(1,new Vector3(0,.12f,-1.96f+i*.52f),new Vector3(1.55f,.035f,.16f));
   for(float x=-.55f;x<=.55f;x+=1.1f){
    s.Box(2,new Vector3(x,.17f,0),new Vector3(.10f,.12f,4.4f));
    s.Box(5,new Vector3(x,.235f,0),new Vector3(.12f,.025f,4.4f));
   }
   // A parked spare wheelset identifies railway repair without occupying the
   // central inspection track or extending the original shed footprint.
   s.Cylinder(2,new Vector3(1.65f,.39f,-1.55f),.065f,1.05f,Vector3.right,10);
   foreach(float x in new[]{1.25f,2.05f}){
    s.Cylinder(2,new Vector3(x,.39f,-1.55f),.28f,.13f,Vector3.right,12);
    s.Cylinder(5,new Vector3(x,.39f,-1.55f),.10f,.16f,Vector3.right,10);
   }
   s.Crate(new Vector3(-1.65f,.1f,.9f));s.Box(2,new Vector3(1.6f,.6f,1.1f),new Vector3(.75f,1.1f,.7f));
  }
  static void Heating(Shape s){
   House(s,3.1f,2.6f,2.2f,false);
   s.Box(3,new Vector3(-1.05f,2.65f,.65f),new Vector3(.65f,5.5f,.65f));
   s.Box(2,new Vector3(-1.05f,5.45f,.65f),new Vector3(.8f,.18f,.8f));
   s.Box(0,new Vector3(-1.05f,5.55f,.65f),new Vector3(.49f,.03f,.49f));
   // A visibly separated pipe, no smoke/emission: this district's heating is offline.
   s.Cylinder(2,new Vector3(1.65f,.7f,.25f),.19f,1.4f,Vector3.forward);
   s.Cylinder(2,new Vector3(1.65f,.55f,-.95f),.19f,.65f,new Vector3(0,-.2f,1));
   s.Box(4,new Vector3(1.65f,.08f,-.65f),new Vector3(.7f,.14f,1));
  }
  static void Fence(Shape s,bool warning){
   foreach(float x in new[]{-1.5f,1.5f}){s.Beam(2,new Vector3(x,-.35f,0),new Vector3(x,2.0f,0),.08f);s.Beam(2,new Vector3(x,2,0),new Vector3(x,2.3f,.23f),.055f);}
   for(int k=0;k<5;k++)s.Beam(2,new Vector3(-1.5f,.35f+k*.36f,0),new Vector3(1.5f,.35f+k*.36f,0),.018f);
   for(float x=-1.5f;x<=1.5f;x+=.3f)s.Beam(2,new Vector3(x,.3f,0),new Vector3(x,1.85f,0),.012f);
   for(int k=0;k<2;k++)s.Beam(2,new Vector3(-1.5f,2.05f+k*.2f,.08f+k*.12f),new Vector3(1.5f,2.05f+k*.2f,.08f+k*.12f),.018f);
   if(!warning)return;
   // A broad, slightly upturned physical sign remains legible from the miniature's oblique view.
   const float signScale=1.45f;var signCenter=new Vector3(0,1.28f,-.07f);var tilt=Quaternion.Euler(-20,0,0);
   s.meshes[3].Box(signCenter,new Vector3(1.05f*signScale,.94f*signScale,.045f),tilt);
   // Radiation trefoil is actual geometry, readable on either side, not text or a temporary decal.
   for(int side=-1;side<=1;side+=2){Vector3 c=signCenter+tilt*new Vector3(0,.02f*signScale,side*.028f);
    for(int l=0;l<3;l++)for(int k=0;k<6;k++){
     float a=(l*120+30+k*10)*Mathf.Deg2Rad,b=a+10*Mathf.Deg2Rad;
     Vector3 A(float t,float r)=>c+tilt*new Vector3(Mathf.Cos(t)*r*signScale,Mathf.Sin(t)*r*signScale,0);
     var p=A(a,.13f);var q=A(a,.37f);var r=A(b,.37f);var t=A(b,.13f);
     if(side>0)s.meshes[0].Quad(p,q,r,t);else s.meshes[0].Quad(t,r,q,p);
    }
    s.Cylinder(0,c,.085f*signScale,.01f,tilt*Vector3.forward,12);
   }
  }
 }
}
