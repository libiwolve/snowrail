using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/行程纸图")]
 public sealed class SandboxChartProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Chart";
  public Shader shader;
  [Tooltip("八种当地天气的纸图图例，顺序沿用 WeatherType，4列2行。")]
  public Texture2D legend;
  [Tooltip("铁路墨迹纹理宽度。翻倍会使纹理内存及上传量约增至四倍；通常保持2048。")]
  [Range(512,4096)] public int railTextureWidth=2048;
  [Header("缩放：从微缩景观转到已知地图")]
  [Tooltip("从纸图拉近至此切回模型。")][Min(5)] public float blendStart=20;
  [Tooltip("从模型拉远至此切换纸图；两道阈值之间保留当前模式。")][Min(6)] public float paperOnly=26;
  [Tooltip("模型退出后墨线显现的总时长，不随停车或游戏时钟暂停。")][Range(.05f,.6f)] public float switchSeconds=.5f;
  [Header("纸与墨")]
  public Color paper=new Color(.78f,.77f,.68f),ink=new Color(.19f,.24f,.23f);
  [Tooltip("只用于行程纸图的空白纸张；不能包含预绘的道路或地物。")]
  public Texture2D paperStock;
  [Tooltip("手绘林缘和坡面的墨量。零值隐去对应笔触，不改变地图知识。")][Range(0,1.5f)] public float woodlandInk=1.08f,reliefInk=1.14f;
  [Tooltip("纸图树形笔触的间距；增大可减少碎纹，不修改真实森林密度。")][Range(.9f,2.4f)] public float woodlandSpacing=1.5f;
  [Range(0,1)] public float paperAge=.8f;
  [Tooltip("整张纸上地点图记的基准半径（渲染像素）；聚落按1.5倍绘制以分辨屋顶。")][Range(6,12)] public float signRadiusPixels=9;
  [Tooltip("近景未知区域的雪光底色；不绘制纸纹或地图符号。")][UnityEngine.Serialization.FormerlySerializedAs("nearPaper")]
  public Color unknownBackground=new Color(.80f,.84f,.85f);
  [Tooltip("已知区域内向未知边界渐隐的宽度（六边格半径）；不扩大探索。")][Range(.4f,1.6f)] public float nearBoundaryWidth=1.15f;
  [Tooltip("刚发现的候车亭下部融入未知雪幕的高度；已探索地面上的模型不受影响。零值关闭。")][Range(0,1)] public float shelterBaseFade=.45f;
  [Tooltip("暴雪在已知远景降低对比的最大比例；小雪使用四分之一，晴天为零。")][Range(0,.45f)] public float snowAirOpacity=.24f;
  [Tooltip("拉远时开始/达到最大雪幕的正交尺寸。仅改变天气表现，不改变探索记录。")]
  public Vector2 snowZoomRange=new Vector2(4,22);
  [Tooltip("拉远后的最大雪幕遮蔽比例：晴、小雪、暴雪、暴风雪、冰雹、冰雾、极光、月夜。")]
  public float[] snowZoomOpacity={0,.22f,.56f,.72f,.32f,.40f,0,0};
  public float ZoomSnow(float size,int weather){
   if(snowZoomOpacity==null||weather<0||weather>=snowZoomOpacity.Length)return 0;
   return Mathf.Clamp01(snowZoomOpacity[weather])*Mathf.SmoothStep(0,1,Mathf.InverseLerp(snowZoomRange.x,Mathf.Max(snowZoomRange.x+.1f,snowZoomRange.y),size));
  }
  [Range(0,1)] public float fiber=.28f;
  [Tooltip("地图近景之外只显示已经记录的地形。保持后台探索规则不变。")]
  public bool enabledChart=true;
 }
}
