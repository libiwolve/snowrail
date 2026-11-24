using System;
using UnityEngine;

namespace Snowrail.Map.Regions {
 [Serializable] public sealed class SandboxDeskProp {
  public string name;
  public Vector3 offset,rotation,scale=Vector3.one;
 }
 [CreateAssetMenu(menuName="Snowrail/沙盘/桌面与摆件比例")]
 public sealed class SandboxTabletopProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Tabletop";
  public bool enabledLayout=true;
  [Tooltip("Intro 桌面长、厚、深，按其本地轴记录。")]
  public Vector3 sourceSize=new Vector3(1.6f,.06f,.9f);
  [Tooltip("只改变桌面展示尺寸；地图、铁路和列车世界坐标保持不变。")][Min(1)] public float width=1600;
  [Tooltip("Intro 中央桌腿尺寸。复用原沙盘第一根桌腿，其余只在展示实例中关闭。")]
  public Vector3 pedestalSize=new Vector3(.2f,.72f,.2f);
  [Tooltip("整套 Intro 摆放绕桌心旋转；180 度避开右下车窗，不改变四件物品之间的关系。")] public float arrangementYaw=180;
  [Tooltip("摆件距离桌缘的最小余量，按 Intro 原尺寸计；仅修正伸出桌面的边角。")][Min(0)] public float edgeInset=.012f;
  [Tooltip("从 Intro 测得，offset 相对于桌面上表面中心；rotation 相对于桌面朝向。")]
  public SandboxDeskProp[] props=Array.Empty<SandboxDeskProp>();
  [Header("桌面专用表现，模型与绑定来自 Intro")]
  public GameObject clockPresentation,thermometerPresentation,lampPresentation;
  [Min(.05f)] public float instrumentSettleSeconds=.6f;
  [Header("煤油灯投向桌面与沙盘的暖光")]
  public bool enabledLampSpill=true;
  public Color lampSpillColor=new Color(1,.65f,.32f);
  [Range(0,1)] public float lampSpillStrength=.24f;
  [Range(.2f,1.5f)] public float lampSpillReach=.85f;
  [Header("天气球：沿用Intro灯色与原始弱光")]
  public bool enabledWeatherGlow=true;
  [Range(0,2)] public float weatherGlowStrength=1;
  [Range(0,.5f)] public float weatherPaperGlow=.12f;

  // Called only on Play instances or disposable editor copies, never on the saved source table.
  public bool Apply(Transform table){
   if(!enabledLayout||!table||width<=0||sourceSize.x<=0||sourceSize.y<=0||sourceSize.z<=0)return false;
   var top=table.Find("台面")?.GetComponent<MeshRenderer>();if(!top)return false;
   float factor=width/sourceSize.x;var surface=new Vector3(top.bounds.center.x,top.bounds.max.y,top.bounds.center.z);
   Resize(top,sourceSize*factor);top.transform.position=surface-Vector3.up*sourceSize.y*factor*.5f;
   for(int i=1;i<=4;i++){
    var leg=table.Find("桌腿"+i);if(!leg)continue;leg.gameObject.SetActive(i==1);
    if(i==1){var renderer=leg.GetComponent<MeshRenderer>();if(renderer){Resize(renderer,pedestalSize*factor);leg.position=surface-Vector3.up*(sourceSize.y+pedestalSize.y*.5f)*factor;}}
   }
   var arrangement=Quaternion.Euler(0,arrangementYaw,0);
   foreach(var prop in props){
    if(prop==null||string.IsNullOrEmpty(prop.name))continue;var target=table.Find(prop.name);if(!target)continue;
    target.rotation=arrangement*Quaternion.Euler(prop.rotation);
    var inherited=target.parent.lossyScale;target.localScale=new Vector3(prop.scale.x*factor/inherited.x,prop.scale.y*factor/inherited.y,prop.scale.z*factor/inherited.z);
    target.position=surface+arrangement*prop.offset*factor;
    // Mesh bounds exclude particle simulation and light ranges when seating props on the desk.
    var meshes=target.GetComponentsInChildren<MeshRenderer>();if(meshes.Length==0)continue;
    var bounds=meshes[0].bounds;foreach(var mesh in meshes)bounds.Encapsulate(mesh.bounds);
    var desk=top.bounds;float inset=edgeInset*factor;
    float dx=Mathf.Max(0,desk.min.x+inset-bounds.min.x)-Mathf.Max(0,bounds.max.x-desk.max.x+inset);
    float dz=Mathf.Max(0,desk.min.z+inset-bounds.min.z)-Mathf.Max(0,bounds.max.z-desk.max.z+inset);
    target.position+=new Vector3(dx,surface.y-bounds.min.y,dz);
   }
   return true;
  }
  static void Resize(MeshRenderer renderer,Vector3 size){
   var before=renderer.bounds.size;var scale=renderer.transform.localScale;
   renderer.transform.localScale=new Vector3(scale.x*size.x/before.x,scale.y*size.y/before.y,scale.z*size.z/before.z);
  }
 }
}
