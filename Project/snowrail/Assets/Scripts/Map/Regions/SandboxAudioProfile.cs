using UnityEngine;

namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/旅程声音")]
 public sealed class SandboxAudioProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/JourneyAudio";
  public bool enabledAudio=true;
  [Range(0,1), Tooltip("晴天与夜间仍可听到的基础风量；不改变天气数据。")]
  public float calmWindStrength=.4f;
  [Header("可直接替换：音乐沿用 Intro，风雪与铁轨为短循环")]
  public AudioClip music,wind,rail,lake;
  [Tooltip("从 Intro 导出的原 MusicLoop：三首曲目、轮换、淡入淡出及间隔。")]
  public GameObject musicPlayer;
  [Tooltip("Intro 长轨原件：已有音源在播它时，沙盘不叠播剪辑版。")]
  public AudioClip originalRail;
  [Range(0,1)] public float musicVolume=.13f,windVolume=.38f,railVolume=.42f,lakeVolume=.30f;
  [Min(.1f)] public float fadeSeconds=2,referenceSpeed=8.5f,lakeReach=24;
  [Range(0,1)] public float cabinWind=.36f,eventBackground=.5f,dangerMusic=.35f;
  [Header("沙盘桌上的盖格计数器（地图声音，可独立关闭）")]
  public bool enabledGeiger=true;
  public AudioClip[] geigerClicks;
  public GameObject geigerPresentation;
  [Range(0,1)] public float geigerVolume=.7f,cabinGeiger=.35f;
  [Min(.05f)] public float travelClicks=.9f,idleClicks=.25f,cautionClicks=7,restrictedClicks=13;
  [Min(0)] public float geigerApproachDistance=14;
  [Tooltip("计数器相对桌面半宽/半深的摆放比例。")]
  public Vector2 geigerTablePosition=new Vector2(-.2f,-.74f);
  [Header("计数器红色警告灯：仅真实辐射范围内")]
  public bool geigerWarningLamp=true;
  [Min(.1f)] public float cautionFlashHz=1.2f,restrictedFlashHz=3;
  public Color geigerWarningColor=new Color(1,.035f,.012f);
  [Header("已知军址外围：低音推波试听，可单独关闭")]
  public bool enabledUndertone=true;
  public AudioClip undertone;
  [Range(0,.5f)] public float undertoneVolume=.16f;
  [Min(1)] public float undertoneReach=55,undertoneFadeSeconds=5;
  public float WindStrength(Snowrail.Core.WeatherType weather){
   switch(weather){
    case Snowrail.Core.WeatherType.Blizzard:return 1;
    case Snowrail.Core.WeatherType.Snowstorm:return .8f;
    case Snowrail.Core.WeatherType.Hail:return .7f;
    case Snowrail.Core.WeatherType.LightSnow:return .45f;
    case Snowrail.Core.WeatherType.IceFog:return .3f;
    default:return calmWindStrength;
   }
  }
 }
}
