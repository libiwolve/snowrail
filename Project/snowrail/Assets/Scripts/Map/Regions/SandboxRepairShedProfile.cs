using UnityEngine;

namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/首站修车棚")]
 public sealed class SandboxRepairShedProfile : ScriptableObject {
  public GameObject prefab;
  [Tooltip("目标编组，仅用于棚体容量核对；不裁减或替换组员的列车。")]
  [Min(2)] public int designCars=3;
  [Min(.1f)] public float designSpacing=3.761889f;
  [Min(.1f)] public float designCarLength=3.188f;
  [Tooltip("相对原首站停靠弧长，沿同一轨道向前的距离。")]
  [Min(0)] public float departureAdvance=9;
  [Tooltip("棚中心落在车头后方的轨道距离。")]
  [Min(0)] public float centreBehindHead=3.761889f;
  [Tooltip("棚体本地 XZ 宽深，清树、探险占地共用。")]
  public Vector2 footprint=new Vector2(5.8f,13.6f);
  [Min(0)] public float vegetationMargin=1;
  [Tooltip("侧面入口相对棚中心的偏移；高度从同源地面读取。")]
  public Vector3 entranceOffset=new Vector3(3.5f,0,0);
 }
 [System.Serializable] public sealed class SandboxRepairShedLayout {
  public Vector3 position,entrance;
  public float yaw,departureAdvance;
  public Vector2 footprint;
  public float vegetationMargin;
  public bool Contains(Vector3 point,float extra=0){
   var local=Quaternion.Euler(0,-yaw,0)*(point-position);
   return Mathf.Abs(local.x)<=footprint.x*.5f+extra&&Mathf.Abs(local.z)<=footprint.y*.5f+extra;
  }
 }
}
