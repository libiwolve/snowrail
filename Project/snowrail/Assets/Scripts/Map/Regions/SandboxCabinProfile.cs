using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/Evan车厢视角")]
 public sealed class SandboxCabinProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Cabin";
  public bool enabledCabin=true;
  public GameObject cabinPrefab;
  [Min(.01f)] public float modelScale=.44f;
  [Min(0)] public int focusCar=0;
  public string eyeAnchor="CameraTarget";
  public Vector3 dryCenter=new Vector3(0,.95f,0),dryHalfSize=new Vector3(.54f,.5f,1.65f);
  [Range(30,100)] public float fieldOfView=65;
 }
}
