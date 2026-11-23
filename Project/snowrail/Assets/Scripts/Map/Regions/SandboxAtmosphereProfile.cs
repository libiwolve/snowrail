using System;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Intro;
namespace Snowrail.Map.Regions {
 [Serializable] public sealed class SandboxWindowShape { public GameObject prefab;public Vector3[] triangles,lights; }
 [CreateAssetMenu(menuName="Snowrail/沙盘/天气视距与昼夜")]
 public sealed class SandboxAtmosphereProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Atmosphere";
  public Shader visibilityShader,particleShader,lampShader;
  public SandboxTrainEffectsProfile trainEffects;
  public SandboxNightSkyProfile nightSky;
  public AtlasCottageWearProfile cottageWindows;
  public AtlasBuildingWearProfile buildingWindows;
  [HideInInspector] public SandboxWindowShape[] windowShapes=Array.Empty<SandboxWindowShape>();
  [Header("当前视距：列车为圆心，单位为细六边格中心距")]
  [Min(.5f)] public float visibilityCells=5;
  [Tooltip("从车头再向前延伸的可见距离，占当前天气视距的比例；停车时仍保留。")][Range(0,1)] public float forwardVisibility=.55f;
  [Range(.1f,.95f)] public float clearCore=.58f;
  public Color dayHaze=new Color(.38f,.51f,.63f),nightHaze=new Color(.035f,.065f,.13f);
  [Header("Intro 同源日照与夜间补光")]
  [Tooltip("乘 Intro 的太阳强度曲线；保留清晨、日落的原始暖色。")] [Min(0)] public float sunlightIntensity=1.1f;
  [Tooltip("太阳减弱后保留的冷色方向补光；不使用夜色比例覆盖仍在发光的暖阳。")] [Min(0)] public float nightFillIntensity=.08f;
  public Color nightFillColor=new Color(.4f,.55f,.85f);
  [Header("车窗天空：与方向光同向，不增加第二盏灯")]
  [Range(.1f,2)] public float sunDiscDegrees=.7f;
  [Range(0,.1f)] public float sunHalo=.018f;
  [Range(0,1)] public float horizonLight=.28f;
  [Tooltip("有日照时车窗中远景逐渐融入山脊的程度；保留近处和夜雪表现。")] [Range(0,1)] public float windowDistanceBlend=.6f;
  [Tooltip("车窗远景使用同源自然高度的低细节坡面，而非纯色轮廓。")]
  public bool windowTerrainRelief=true;
  [Tooltip("沿用 Intro 全天环境配色的微缩校色；默认保持现有正午，晨昏随原曲线变化。")]
  public Color ambientTint=new Color(.98f,1f,.9324324f);
  public Color AmbientLight(IntroLightingState light)=>new Color(light.AmbientColor.R,light.AmbientColor.G,light.AmbientColor.B)*ambientTint;
  public void DirectionalLight(IntroLightingState light,out Color color,out float intensity){
   float sunlight=light.SunIntensity*sunlightIntensity,fill=(1-light.SunIntensity)*nightFillIntensity;
   intensity=sunlight+fill;
   color=Color.Lerp(nightFillColor,new Color(light.SunColor.R,light.SunColor.G,light.SunColor.B),intensity>0?sunlight/intensity:0);
  }
  [Tooltip("顺序与 Core WeatherType 一致；天气只影响眼前视距，不删除已知信息。")]
  public float[] weatherVisibility={1.2f,1f,.7f,.5f,.75f,.6f,1.1f,1.1f};
  public float[] snowfall={0,160,350,650,160,15,10,10};
  static readonly string[] WeatherNames={"晴朗","小雪","暴雪","暴风雪","冰雹","冰雾","极光","月夜"};
  public static string WeatherLabel(WeatherType weather)=>WeatherNames[Mathf.Clamp((int)weather,0,WeatherNames.Length-1)];
  [Tooltip("参考intro窗外雪片；天气控制大小、落速和风，粒子始终在世界空间。")]
  public Vector2 lightSnowSize=new Vector2(.035f,.09f),heavySnowSize=new Vector2(.055f,.13f);
  [Tooltip("冰雹使用紧实冰粒轮廓，区别于 Intro 的柔软雪片。")]
  public Vector2 hailSize=new Vector2(.025f,.055f);
  [Tooltip("冰雾中稀疏冰晶的缓慢下沉速度；仍保留随列车向后漂移。")][Min(.03f)] public float iceFogFallSpeed=.12f;
  [Tooltip("雪花缓慢横向摆动的幅度；垂直扰动保持很小，避免向上飘。")][Range(0,1.5f)] public float snowFlutter=.65f;
  [Tooltip("俯视正交镜头的雪片尺寸补偿；车窗仍使用上面的世界尺寸。")][Range(1,2)] public float mapSnowFlakeScale=1;
  [Tooltip("透视车窗雪片尺寸，避免近镜雪片堆成大圆光斑；不改变沙盘雪量。")][Range(.2f,1)] public float windowSnowFlakeScale=.55f;
  [Tooltip("普通车窗雪片占屏幕的最大比例，限制贴近镜头的大光斑。")][Range(.002f,.035f)] public float windowSnowMaxScreenSize=.012f;
  [Tooltip("普通车窗雪片在镜头近处淡出，单位为世界距离。")][Min(0)] public float windowSnowNearFade=.6f;
  [Tooltip("暴雪车窗雪片沿实际粒子速度拉出的短迹；0保留圆形雪片。")][Range(0,.1f)] public float windowSnowStreak=.025f;
  [Header("暴雪运动与沙盘前景雪")]
  [Range(1,4)] public float snowstormSpeed=1.6f,blizzardSpeed=2.2f;
  [Range(0,.3f)] public float mapForegroundShare=.05f;
  [Range(1,4)] public float mapForegroundSlip=3f,mapForegroundSize=2.5f;
  [Tooltip("正交沙盘中地景雪的运动倍率；近镜雪额外按镜头尺度补偿。")] [Range(1,4)] public float mapSnowSpeed=2;
  [Tooltip("近镜雪的参考正交尺寸；拉远时保持相同的屏幕掠过速度与大小。")] [Min(1)] public float mapForegroundReferenceSize=5;
  public Texture2D snowTexture;
  [Tooltip("沿用 Intro 的天空受光色，降低白天向纯白靠拢的比例；不会改变降雪密度。")][Range(0,1)] public float snowDayWhiteness=.4f;
  [Tooltip("雪片受光亮度；沙盘和车窗共用，避免雪片像发光的白点。")][Range(0,1)] public float snowBrightness=.86f;
  [Tooltip("无日照时雪片的线性环境亮度倍率；局部灯光由实际灯具单独照亮。")][Range(0,1)] public float snowNightAmbient=.45f;
  [Tooltip("雪片对现有点光与聚光灯的散射响应；0关闭，不创建额外光源。")][Range(0,1)] public float snowLocalLightResponse=.18f;
  [Tooltip("在 intro 同源昼夜雪色上乘天气受光色；依次为晴、小雪、暴雪、暴风雪、冰雹、冰雾、极光、月夜。")]
  public Color[] snowWeatherTint={Color.white,Color.white,new Color(.88f,.92f,.98f),new Color(.80f,.86f,.94f),
   new Color(.94f,.97f,1),new Color(.86f,.90f,.94f),new Color(.90f,.98f,.96f),new Color(.92f,.95f,1)};
  [Tooltip("夜里已由 intro 降低雪亮度，天气色只保留部分，避免二次压暗。")][Range(0,1)] public float nightSnowWeatherStrength=.35f;
  public Color SnowColor(float hour,WeatherType weather){
   var light=IntroLightingProfile.Evaluate(hour);var snow=IntroLightingProfile.SnowColor(light,snowDayWhiteness,IntroLightingProfile.SnowNightWhiteness,snowBrightness);
   float strength=Mathf.Lerp(nightSnowWeatherStrength,1,Mathf.SmoothStep(0,1,light.SunIntensity*2));
   float ambient=Mathf.Lerp(snowNightAmbient,1,Mathf.SmoothStep(0,1,light.SunIntensity*2));
   var tint=new Color(snow.R,snow.G,snow.B)*Color.Lerp(Color.white,snowWeatherTint[Mathf.Clamp((int)weather,0,7)],strength);
   // Apply light attenuation in linear space; scaling sRGB first makes 45% light closer to 20%.
   // SnowColor remains an authored-space colour, matching the conversion at the material boundary.
   if(ambient<1)tint=(tint.linear*ambient).gamma;
   return new Color(tint.r,tint.g,tint.b,1);
  }
  [Header("车内到沙盘共用的风雪")]
  [Tooltip("行驶时向车尾卷动的附加比例；0仍保留相机前行产生的真实相对运动。")][Range(0,2)] public float trainSnowSlip=.65f;
  [Min(1)] public float windowSnowHeight=1.5f;
  [Header("风吹雪：沿用 Intro 的疏松、低透明度第二层")]
  public bool windSnow=true;
  [Tooltip("从现有总粒子预算中分配，不增加总量。")][Range(.01f,.10f)] public float windSnowBudgetShare=.035f;
  public Vector2 windSnowSize=new Vector2(.26f,.78f);
  [Tooltip("风吹雪横向轮廓宽度；1保留整片圆形轮廓，较小值收成沿气流运动的细带。")][Range(.1f,1)] public float windSnowWidth=.28f;
  [Tooltip("微缩世界中的侧向扰动；保持低于列车相对气流，避免风吹雪忽然倒行。")][Range(0,.5f)] public float windSnowFlutter=.20f;
  [Range(0,.2f)] public float windSnowOpacity=.12f;
  [Tooltip("按天气顺序：无雪天气不额外吹起雪雾；小雪仅轻微。")]
  public float[] windSnowByWeather={0,.12f,.65f,1,.15f,.05f,0,0};
  [Tooltip("共用风雪空气消光：按天气顺序；近景沿视线在雪层内的实际距离衰减，不设不透明雾墙。")]
  public float[] snowExtinction={0,.025f,.07f,.12f,.04f,.10f,.003f,.003f};
  [Tooltip("天气雪幕、云层和方向光达到新状态约95%所需秒数；只改变画面，0为即时切换。")][Min(0)] public float weatherTransitionSeconds=2;
  public Vector4 WeatherAppearance(WeatherType weather){
   int i=Mathf.Clamp((int)weather,0,7);
   return new Vector4(snowExtinction[i],cloudShadowByWeather[i],weather==WeatherType.Clear?.6f:1,weather==WeatherType.Blizzard?.55f:.85f);
  }
  [Tooltip("车窗前景保持清晰的距离，之后沿视线逐渐融入雪幕，不受列车所在高度限制。")][Min(0)] public float windowSnowClearDistance=2.5f;
  [Tooltip("桌面天气球，复用现有WeatherBallDriver读取同一份GameState。")]
  public GameObject weatherInstrument;
  [Tooltip("顺序沿用天气枚举。浓厚雪云压低方向性云影，天空云层独立保留。")]
  public float[] cloudShadowByWeather={1f,.65f,.15f,.05f,.2f,.05f,.25f,.3f};
  [Header("世界空间降雪：覆盖近景，预算固定")]
  [Tooltip("室外镜头雪层宽度；位于车厢内时，在当前车体边缘外各保留一半宽度。沙盘按实际镜头覆盖范围计算。")][Min(2)] public float snowSpan=2.8f;
  [Range(1600,6000)] public int snowParticleBudget=3600;
  [Tooltip("总预算中供沙盘镜头使用的比例，其余留给车窗。")][Range(.3f,.8f)] public float mapSnowBudgetShare=.65f;
  [Tooltip("镜头覆盖范围之外的雪带，用于隐藏粒子场边缘。")][Min(2)] public float mapSnowPadding=2;
  [Tooltip("局部世界空间雪层厚度，不是屏幕贴片。")][Min(4)] public float snowVolumeHeight=8;
  [Header("空气感：只调显示，不扩大揭示范围")]
  [Tooltip("控制天气雾；未探索区域遮挡由独立开关控制。")] public bool showAtmosphericFog=false;
  [Tooltip("仅控制俯视地图的遮挡显示，不改变探索记录或事件资格。关闭用于无遮挡外观对照。")] public bool showDiscoveryCover=true;
  [Tooltip("清楚近景延伸到当前视距的比例。")][Range(.1f,.9f)] public float airNear=.55f;
  [Tooltip("车窗远雾终点，保持原来的最大遮蔽距离。")][Range(1f,3f)] public float airFar=2.2f;
  [Tooltip("已探索地图离开列车后保留的薄雾浓度。")][Range(0,.5f)] public float rememberedHaze=.18f;
  [Tooltip("空气中蓝色的饱和度，0 为灰色，1 为原天气色。")][Range(0,1)] public float airSaturation=.62f;
  [Header("可选天气雾的扰动（真实云在 Clouds 配置）")]
  [InspectorName("雾纹强度")][Range(0,.2f)] public float cloudOpacity=.065f;
  [InspectorName("雾纹尺度")] public float cloudScale=5;
  [InspectorName("雾纹漂移速度")] public float cloudSpeed=.4f;
  [Header("车窗：近处实体，远处只留自然山脊")]
  [Tooltip("实体景深以当前天气视距为单位。不会扩展揭示格；远处轮廓只读取粗地形。")][Range(3,24)] public float windowDetailRadii=5.6f;
  [Header("夜灯：明确维护的路段 ID，未列入的线路不亮灯")]
  public string[] maintainedEdgeIds=Array.Empty<string>();
  [Min(3)] public float lampSpacing=12;
  [Tooltip("明确维护边中，距有人聚落站点的养护范围。荒野线路不自动设灯。")][Min(1)] public float maintainedApproachLength=24;
  [Range(0,16)] public int nearbyPointLights=8;
  public Color lampColor=new Color(1,.58f,.22f);
  [Tooltip("窗光与灯芯的可见亮度；照亮地面的点光强度独立保留。")][Range(0,2)] public float lampGlowIntensity=1;
  [Header("养护灯具：小灯芯、深色框罩与覆雪顶")]
  [Min(1)] public float lampHeight=2.2f;
  public Vector3 lampLensSize=new Vector3(.14f,.14f,.14f);
  [Range(.02f,.2f)] public float lampHoodOverhang=.07f;
  [Header("镜头")]
  [Min(1)] public float closeSize=3.2f;
  [Range(.05f,.5f)] public float zoomPerNotch=.18f;
  public float Radius(float hexRadius,WeatherType weather)=>Mathf.Sqrt(3)*hexRadius*visibilityCells*Factor(weather);
  public float ForwardReach(float radius)=>radius*(1+forwardVisibility);
  public bool InHeadlight(Vector3 point,Vector3 head,Vector3 forward,float radius){
   if(!trainEffects)return false;
   return RegionAtlasWorld.InRevealCone(point,trainEffects.LampOrigin(head,forward),ForwardReach(radius),trainEffects.BeamRotation(forward)*Vector3.forward,trainEffects.beamAngle);
  }
  public Vector3 FrontVisibility(Vector3 head,Vector3 direction,float radius){direction.y=0;return head+direction.normalized*radius*forwardVisibility;}
  public void RevealAroundTrain(RegionAtlasWorld world,Vector3 center,Vector3 head,Vector3 direction,float radius){
   world.Reveal(center,radius);world.Reveal(head,radius);
   if(trainEffects)world.Reveal(trainEffects.LampOrigin(head,direction),ForwardReach(radius),trainEffects.BeamRotation(direction)*Vector3.forward,trainEffects.beamAngle);
   else world.Reveal(FrontVisibility(head,direction,radius),radius);
  }
  public float Factor(WeatherType weather)=>weatherVisibility[Mathf.Clamp((int)weather,0,weatherVisibility.Length-1)];
  public void Validate(){if(mapSnowSpeed<1||mapForegroundReferenceSize<1||snowstormSpeed<1||blizzardSpeed<1||mapForegroundShare<0||mapForegroundShare>.3f||mapForegroundSlip<1||mapForegroundSize<1)throw new InvalidOperationException("风雪速度或近镜预算配置无效。");if(trainEffects)trainEffects.Validate();if(hailSize.x<=0||hailSize.y<hailSize.x||iceFogFallSpeed<.03f)throw new InvalidOperationException("冰雹尺寸或冰雾落速无效。");if(!visibilityShader||!particleShader||!lampShader||!cottageWindows||!buildingWindows||lampHeight<1||lampLensSize.x<=0||lampLensSize.y<=0||lampLensSize.z<=0||lampHeight<=lampLensSize.y||lampHoodOverhang<0||lampGlowIntensity<0||visibilityCells<=0||weatherVisibility==null||weatherVisibility.Length!=8||snowfall==null||snowfall.Length!=8||snowWeatherTint==null||snowWeatherTint.Length!=8||windSnowByWeather==null||windSnowByWeather.Length!=8||windSnowBudgetShare<0||windSnowBudgetShare>=1||windSnowSize.x<=0||windSnowSize.y<windSnowSize.x||snowExtinction==null||snowExtinction.Length!=8||cloudShadowByWeather==null||cloudShadowByWeather.Length!=8||snowSpan<=0||windowSnowHeight<=0||snowParticleBudget<2||mapSnowBudgetShare<=0||mapSnowBudgetShare>=1||mapSnowPadding<=0||snowVolumeHeight<=0)throw new InvalidOperationException("沙盘天气配置或着色器不完整。");}
 }
}
