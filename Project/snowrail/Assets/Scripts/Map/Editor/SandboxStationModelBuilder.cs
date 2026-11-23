using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions {
 // Editable low-poly visual modules. No gameplay, inventories or exploration scripts.
 public static partial class SandboxStationModelBuilder {
  public const string Folder="Assets/Art/SandboxJourneyKit";
  static Material[] materials;
  public static void BuildGeiger(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("计数器模型材质缺失。");
   Save("DeskGeiger",s=>{
    s.Box(2,new Vector3(0,.034f,0),new Vector3(.19f,.068f,.12f));
    s.Box(5,new Vector3(0,.068f,0),new Vector3(.18f,.008f,.11f));
    s.Box(0,new Vector3(-.043f,.075f,-.008f),new Vector3(.073f,.006f,.065f));
    s.Box(4,new Vector3(-.043f,.079f,-.008f),new Vector3(.064f,.003f,.053f));
    s.Beam(2,new Vector3(-.043f,.083f,-.027f),new Vector3(-.057f,.083f,.010f),.0025f);
    for(int i=0;i<6;i++)s.Box(0,new Vector3(.047f,.075f,-.031f+i*.011f),new Vector3(.052f,.003f,.003f));
    s.Cylinder(3,new Vector3(.012f,.084f,.027f),.012f,.016f,Vector3.up,10);
    s.Beam(0,new Vector3(-.065f,.045f,.065f),new Vector3(-.065f,.105f,.065f),.008f);
    s.Beam(0,new Vector3(.065f,.045f,.065f),new Vector3(.065f,.105f,.065f),.008f);
    s.Beam(0,new Vector3(-.065f,.105f,.065f),new Vector3(.065f,.105f,.065f),.008f);
   });
  }
  [MenuItem("Snowrail/沙盘/两站演示/更新首站候车台模型")]
  public static void BuildDeparturePlatform(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出Play。");
   materials=Array.ConvertAll(new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"},n=>AssetDatabase.LoadAssetAtPath<Material>(Folder+"/"+n+".mat"));
   if(Array.Exists(materials,m=>!m))throw new InvalidOperationException("两站模型材质缺失，请先生成可复用模型。");
   Save("VillagePlatform",Platform);
  }
  [MenuItem("Snowrail/沙盘/交接/生成两站可复用模型")]
  public static void Build(){
   Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
   var colours=new[]{new Color(.22f,.17f,.12f),new Color(.39f,.30f,.20f),new Color(.16f,.20f,.22f),new Color(.54f,.31f,.12f),new Color(.69f,.77f,.80f),new Color(.36f,.39f,.33f)};
   var names=new[]{"DarkWood","WornWood","Iron","Ochre","Snow","Canvas"};materials=new Material[names.Length];
   for(int i=0;i<names.Length;i++){
    string path=Folder+"/"+names[i]+".mat";materials[i]=AssetDatabase.LoadAssetAtPath<Material>(path);
    if(!materials[i]){materials[i]=new Material(Shader.Find("Universal Render Pipeline/Lit"));materials[i].SetColor("_BaseColor",colours[i]);materials[i].SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(materials[i],path);}
   }
   Save("DepartureStores",Departure);Save("WaterStand",Water);Save("SignalWinch",Winch);
   Save("RelayCabinet",Relay);Save("FishingWindbreak",Fishing);Save("SalvageSled",Sled);
  }
  sealed class Shape {
   public readonly AtlasMesh[] meshes=Array.ConvertAll(new int[6],_=>new AtlasMesh());
   public void Box(int m,Vector3 at,Vector3 size,float yaw=0)=>meshes[m].Box(at,size,Quaternion.Euler(0,yaw,0));
   public void Beam(int m,Vector3 a,Vector3 b,float width,float depth=0){meshes[m].Box((a+b)*.5f,new Vector3(width,depth>0?depth:width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));}
   public void Cylinder(int m,Vector3 at,float radius,float length,Vector3 axis,int sides=8){
    var rotation=Quaternion.FromToRotation(Vector3.up,axis);var up=rotation*Vector3.up*length*.5f;
    for(int i=0;i<sides;i++){
     float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;var p=at+rotation*new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var q=at+rotation*new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);
     meshes[m].Quad(p-up,p+up,q+up,q-up);meshes[m].Triangle(at+up,q+up,p+up);meshes[m].Triangle(at-up,p-up,q-up);
    }
   }
   public void Crate(Vector3 p,float yaw=0){
    Box(0,p+Vector3.up*.27f,new Vector3(.70f,.54f,.52f),yaw);
    for(int i=0;i<3;i++)Box(1,p+new Vector3(0,.10f+i*.17f,-.275f),new Vector3(.75f,.12f,.035f),yaw);
    for(int i=-1;i<=1;i+=2)Box(2,p+new Vector3(i*.23f,.28f,0),new Vector3(.035f,.57f,.57f),yaw);
    Box(4,p+new Vector3(-.05f,.56f,.04f),new Vector3(.52f,.035f,.40f),yaw);
   }
  }
  static void Departure(Shape s){
   // Empty waiting shelter, a low packing bench and a covered supply box: readable preparation space.
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){var p=new Vector3(x*1.35f,0,z*.75f);s.Beam(0,p,p+Vector3.up*2.25f,.12f);}
   s.Beam(1,new Vector3(-1.4f,2.13f,-.75f),new Vector3(1.4f,2.13f,-.75f),.15f);
   s.Beam(1,new Vector3(-1.4f,2.13f,.75f),new Vector3(1.4f,2.13f,.75f),.15f);
   for(int i=0;i<7;i++){
    float x=-1.38f+i*.46f;s.Beam(2,new Vector3(x,2.18f,-.98f),new Vector3(x,2.55f,0),.43f,.055f);s.Beam(2,new Vector3(x,2.55f,0),new Vector3(x,2.18f,.98f),.43f,.055f);
    if(i<4)s.Beam(4,new Vector3(x,2.61f,.04f),new Vector3(x,2.25f,.88f),.44f,.07f);
   }
   s.Box(1,new Vector3(-.57f,.55f,.45f),new Vector3(1.35f,.12f,.43f));
   for(int x=-1;x<=1;x+=2)s.Box(0,new Vector3(-.57f+x*.48f,.25f,.45f),new Vector3(.09f,.5f,.28f));
   s.Crate(new Vector3(.77f,0,.35f));s.Box(5,new Vector3(-.58f,.70f,.42f),new Vector3(.68f,.19f,.32f));
   s.Beam(0,new Vector3(-1.35f,.85f,.75f),new Vector3(-.5f,2.1f,.75f),.085f);
   s.Box(3,new Vector3(.68f,1.75f,.77f),new Vector3(.5f,.34f,.035f));
  }
  static void Platform(Shape s){
   // X follows the railway; +Z faces the village. Open front faces the stopped train.
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)s.Box(0,new Vector3(x*3.1f,-.35f,z*.85f),new Vector3(.22f,.9f,.22f));
   s.Box(0,new Vector3(0,.10f,0),new Vector3(7,.20f,2.3f));
   for(int i=0;i<18;i++)s.Box(1,new Vector3(-3.3f+i*.39f,.23f,0),new Vector3(.35f,.09f,2.25f));
   s.Box(4,new Vector3(0,.29f,.92f),new Vector3(6.8f,.04f,.36f));
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)s.Beam(0,new Vector3(x*1.95f,.22f,z*.82f),new Vector3(x*1.95f,2.7f,z*.82f),.14f);
   for(int i=0;i<9;i++){
    float x=-2.05f+i*.51f;
    s.Beam(2,new Vector3(x,2.65f,-1.13f),new Vector3(x,3.1f,0),.49f,.10f);
    s.Beam(2,new Vector3(x,3.1f,0),new Vector3(x,2.65f,1.13f),.49f,.10f);
    s.Beam(4,new Vector3(x,3.17f,.02f),new Vector3(x,2.72f,1.12f),.50f,.06f);
   }
   s.Box(0,new Vector3(0,1.45f,.88f),new Vector3(3.9f,2.4f,.12f));
   for(int i=0;i<10;i++)s.Box(1,new Vector3(-1.8f+i*.4f,1.45f,.8f),new Vector3(.34f,2.25f,.04f));
   s.Box(1,new Vector3(.25f,.70f,.45f),new Vector3(2.5f,.12f,.48f));
   for(int x=-1;x<=1;x+=2)s.Box(0,new Vector3(.25f+x*.95f,.44f,.45f),new Vector3(.12f,.5f,.4f));
   s.Box(3,new Vector3(0,2.45f,-.87f),new Vector3(2.5f,.32f,.10f));
   for(int i=-2;i<=2;i++)s.Box(0,new Vector3(i*.32f,2.45f,-.93f),new Vector3(.12f,.17f,.02f));
   s.Crate(new Vector3(2.7f,.3f,.3f));
   // Shallow village-side steps make the boarding location legible from the map.
   s.Box(1,new Vector3(-2.8f,.10f,1.38f),new Vector3(1.2f,.2f,.5f));
  }
  static void Water(Shape s){
   s.Box(0,new Vector3(0,.08f,0),new Vector3(1.3f,.16f,.9f));
   s.Cylinder(2,new Vector3(-.3f,.67f,0),.12f,1.2f,Vector3.up);
   s.Beam(2,new Vector3(-.3f,1.20f,0),new Vector3(-.3f,1.45f,0),.07f);
   s.Beam(2,new Vector3(-.3f,1.2f,0),new Vector3(.19f,1.2f,0),.10f);
   s.Beam(2,new Vector3(-.3f,1.45f,0),new Vector3(-.75f,1.63f,0),.045f);
   s.Cylinder(2,new Vector3(.27f,.39f,0),.26f,.48f,Vector3.up);
   s.Cylinder(4,new Vector3(.27f,.64f,0),.23f,.035f,Vector3.up);
   s.Beam(1,new Vector3(.02f,.55f,0),new Vector3(.02f,.85f,0),.03f);s.Beam(1,new Vector3(.52f,.55f,0),new Vector3(.52f,.85f,0),.03f);s.Beam(1,new Vector3(.02f,.85f,0),new Vector3(.52f,.85f,0),.035f);
   s.Box(3,new Vector3(-.3f,.80f,-.13f),new Vector3(.16f,.28f,.015f));
  }
  static void Winch(Shape s){
   s.Box(0,new Vector3(0,.10f,0),new Vector3(1.9f,.20f,1.15f));
   for(int x=-1;x<=1;x+=2)s.Beam(2,new Vector3(x*.60f,.15f,0),new Vector3(x*.60f,.85f,0),.10f);
   s.Cylinder(2,new Vector3(0,.68f,0),.27f,1.2f,Vector3.right);
   for(int x=-1;x<=1;x+=2)s.Cylinder(3,new Vector3(x*.46f,.68f,0),.40f,.075f,Vector3.right,10);
   for(int i=-3;i<=3;i++)s.Cylinder(0,new Vector3(i*.11f,.68f,0),.285f,.06f,Vector3.right,10);
   s.Beam(2,new Vector3(.70f,.68f,0),new Vector3(.70f,1.18f,0),.05f);s.Beam(1,new Vector3(.70f,1.18f,0),new Vector3(1.02f,1.18f,0),.09f);
   s.Beam(0,new Vector3(-.85f,0,.45f),new Vector3(-.85f,2.55f,.45f),.13f);
   s.Box(3,new Vector3(-.4f,2.32f,.45f),new Vector3(1.0f,.22f,.075f));s.Box(4,new Vector3(-.25f,2.45f,.45f),new Vector3(.55f,.04f,.10f));
  }
  static void Relay(Shape s){
   s.Box(0,new Vector3(0,.1f,0),new Vector3(1.1f,.2f,.75f));
   s.Box(2,new Vector3(0,.85f,.12f),new Vector3(.9f,1.5f,.48f));
   s.Box(3,new Vector3(-.30f,1.0f,-.14f),new Vector3(.22f,1.0f,.03f));
   for(int i=0;i<4;i++)s.Box(0,new Vector3(.14f,.65f+i*.18f,-.14f),new Vector3(.4f,.04f,.04f));
   s.Box(2,new Vector3(-.69f,.85f,-.40f),new Vector3(.44f,1.4f,.045f),-55);
   s.Box(4,new Vector3(.05f,1.63f,.11f),new Vector3(.76f,.075f,.44f));
   s.Beam(2,new Vector3(.34f,1.60f,.26f),new Vector3(.34f,2.55f,.26f),.04f);
   s.Beam(2,new Vector3(-.10f,2.45f,.26f),new Vector3(.75f,2.45f,.26f),.04f);
  }
  static void Fishing(Shape s){
   for(int x=-1;x<=1;x+=2)s.Beam(0,new Vector3(x*.85f,0,.40f),new Vector3(x*.85f,1.7f,.40f),.075f);
   s.Box(5,new Vector3(0,.96f,.40f),new Vector3(1.7f,1.25f,.04f));
   s.Beam(1,new Vector3(-.90f,1.55f,.40f),new Vector3(.90f,1.55f,.40f),.07f);
   s.Beam(0,new Vector3(.85f,1.4f,.40f),new Vector3(.85f,0,.95f),.055f);
   s.Crate(new Vector3(-.4f,0,-.30f));
   s.Box(1,new Vector3(.55f,.33f,-.28f),new Vector3(.45f,.1f,.55f));
   for(int x=-1;x<=1;x+=2)s.Beam(0,new Vector3(.55f+x*.16f,0,-.28f),new Vector3(.55f+x*.16f,.3f,-.28f),.055f);
   s.Beam(1,new Vector3(.35f,.40f,-.2f),new Vector3(.6f,1.15f,-.55f),.035f);
   s.Beam(2,new Vector3(.6f,1.15f,-.55f),new Vector3(.65f,.12f,-.77f),.012f);
   s.Box(4,new Vector3(-.14f,1.60f,.40f),new Vector3(1.22f,.045f,.10f));
  }
  static void Sled(Shape s){
   for(int x=-1;x<=1;x+=2){s.Beam(0,new Vector3(x*.42f,.06f,-1),new Vector3(x*.42f,.06f,.75f),.10f);s.Beam(0,new Vector3(x*.42f,.06f,.75f),new Vector3(x*.42f,.28f,1),.10f);}
   for(int z=-3;z<=3;z++)s.Box(1,new Vector3(0,.26f,z*.23f),new Vector3(1.05f,.07f,.18f));
   s.Crate(new Vector3(0,.30f,-.4f));s.Box(5,new Vector3(0,.48f,.32f),new Vector3(.62f,.28f,.65f));
   s.Box(2,new Vector3(0,.64f,.32f),new Vector3(.055f,.04f,.7f));
   s.Beam(1,new Vector3(-.42f,.28f,1),new Vector3(-.45f,.34f,1.6f),.045f);s.Beam(1,new Vector3(.42f,.28f,1),new Vector3(.45f,.34f,1.6f),.045f);
  }
  static void Save(string name,Action<Shape> build){
   var shape=new Shape();build(shape);var root=new GameObject(name);
   try{
    for(int i=0;i<materials.Length;i++){
     var child=shape.meshes[i].Build(materials[i].name,root.transform,materials[i]);if(!child)continue;
     var filter=child.GetComponent<MeshFilter>();string path=Folder+"/"+name+"-"+i+".asset";
     var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){
      // AtlasMesh emits one triangle submesh. Refresh its buffers as well as the serialized asset.
      var fresh=filter.sharedMesh;old.Clear();old.indexFormat=fresh.indexFormat;
      old.vertices=fresh.vertices;old.triangles=fresh.triangles;old.normals=fresh.normals;old.bounds=fresh.bounds;
      old.UploadMeshData(false);EditorUtility.SetDirty(old);AssetDatabase.SaveAssetIfDirty(old);
      UnityEngine.Object.DestroyImmediate(fresh);filter.sharedMesh=old;
     }
     else AssetDatabase.CreateAsset(filter.sharedMesh,path);
     UnityEngine.Object.DestroyImmediate(child.GetComponent<AtlasGeneratedMeshOwner>());
    }
    PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");
   }finally{UnityEngine.Object.DestroyImmediate(root);}
  }
 }
}
