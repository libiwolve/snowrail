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
  [Tooltip("从纸图拉近至此切回模型。")][Min(5)] public float blendStart=10;
  [Tooltip("从模型拉远至此切换纸图；两道阈值之间保留当前模式。")][Min(6)] public float paperOnly=12;
  [Tooltip("模型退出后墨线显现的总时长，不随停车或游戏时钟暂停。")][Range(.05f,.6f)] public float switchSeconds=.24f;
  [Header("纸与墨")]
  public Color paper=new Color(.78f,.77f,.68f),ink=new Color(.19f,.24f,.23f);
  [Tooltip("模型视图中尚未探明区域的纯色背景；近景不绘制纸纹或地图符号。")][UnityEngine.Serialization.FormerlySerializedAs("nearPaper")]
  public Color unknownBackground=new Color(.80f,.84f,.85f);
  [Range(0,1)] public float fiber=.28f;
  [Tooltip("地图近景之外只显示已经记录的地形。保持后台探索规则不变。")]
  public bool enabledChart=true;
 }
}
