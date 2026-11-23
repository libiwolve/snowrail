using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/立体方块云")]
 public sealed class SandboxCloudProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Clouds";
  [InspectorName("立体云预制体")][Tooltip("使用带 MeshFilter 的网格云及 Sandbox Block Cloud 材质；修改后重新进入 Play。")] public GameObject[] prefabs;
  [InspectorName("云团间距")][Min(8)] public float spacing=32;
  [InspectorName("云层离轨面高度")][Tooltip("相对列车所在轨面的高度；近处云应位于窗框上方。")] [Min(8)] public float height=30;
  [InspectorName("云池半径")][Tooltip("决定云团数量；当前运行或预览保持创建时的数量，重新进入 Play 或重建预览后生效。")][Range(1,4)] public int gridRadius=4;
  [InspectorName("风漂移（世界 X / Z）")] public Vector2 wind=new Vector2(.18f,.06f);
  [Tooltip("轨面起伏时云层高度缓慢跟随的时间，避免整片天空随车上下跳。")] [Min(.1f)] public float altitudeFollowSeconds=4;
  [InspectorName("近景俯视云透明度")][Range(0,.8f)] public float mapOpacity=.58f;
  [InspectorName("拉高时显出立体云")][Tooltip("正交镜头尺寸：低于起点不让云挡住近景，到终点呈现完整俯视透明度；纸图随后接管为云影，车窗不受影响。")]
  public Vector2 mapCloudRevealSizes=new Vector2(18,26);
  public float MapCloudVisibility(float size)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(mapCloudRevealSizes.x,mapCloudRevealSizes.y,size));
  [InspectorName("纸面云影强度")][Tooltip("拉远纸图上的柔和云影强度，保留纸纹和图例；这是越过云层后的地图表现，雪天仍保留可读轮廓。")] [Range(0,.4f)] public float paperOpacity=.34f;
  [InspectorName("纸面云影颜色")] public Color paperTint=new Color(.52f,.49f,.45f,1);
  [InspectorName("实体景物云影强度")][Tooltip("同一云团在实体景物上的柔影强度；随日照与天气衰减，0关闭。")] [Range(0,.4f)] public float groundShadowOpacity=.16f;
  [InspectorName("远云淡化起点")][Tooltip("车窗云从此距离开始失去对比度，到云绘制距离的85%时融入天空。")] [Min(1)] public float distanceFadeStart=35;
  [Tooltip("与天气枚举同序：晴、小雪、暴雪、暴风雪、冰雹、冰雾、极光、月夜。")]
  public float[] coverage={.38f,.62f,.85f,.96f,.8f,.7f,.22f,.3f};
  public void Validate(){
   if(prefabs==null||prefabs.Length==0||coverage==null||coverage.Length!=8||spacing<8||height<8||gridRadius<1||gridRadius>4||mapCloudRevealSizes.x<0||mapCloudRevealSizes.y<=mapCloudRevealSizes.x)
    throw new System.InvalidOperationException("立体云配置不完整。");
   foreach(var prefab in prefabs){
    if(!prefab)throw new System.InvalidOperationException("立体云配置中有空预制体，请补齐或删除空项。");
    var renderers=prefab.GetComponentsInChildren<Renderer>();
    if(renderers.Length==0)throw new System.InvalidOperationException("云预制体「"+prefab.name+"」没有可用的网格绘制组件。");
    foreach(var renderer in renderers){
     string label="云预制体「"+prefab.name+"」的「"+renderer.name+"」：";
     var filter=renderer.GetComponent<MeshFilter>();
     if(!(renderer is MeshRenderer)||!filter||!filter.sharedMesh)
      throw new System.InvalidOperationException(label+"需要同一物体上的 MeshRenderer 和带网格的 MeshFilter。");
     var mesh=filter.sharedMesh;
     if(!mesh.isReadable)throw new System.InvalidOperationException(label+"网格需开启 Read/Write，才能生成同源纸面云影。");
     if(mesh.subMeshCount!=1||mesh.GetTopology(0)!=UnityEngine.MeshTopology.Triangles)
      throw new System.InvalidOperationException(label+"需要单个三角形子网格；可将多材质模型拆成多个子物体。");
     if(mesh.vertexCount==0||mesh.normals.Length!=mesh.vertexCount)
      throw new System.InvalidOperationException(label+"网格缺少顶点或完整法线，请在模型导入设置中生成法线。");
     var material=renderer.sharedMaterial;
     if(!material||!material.shader||material.shader.name!="Snowrail/Sandbox Block Cloud")
      throw new System.InvalidOperationException(label+"请使用 Snowrail/Sandbox Block Cloud 材质，以支持立体云和两种云影。");
    }
   }
  }
 }
}
