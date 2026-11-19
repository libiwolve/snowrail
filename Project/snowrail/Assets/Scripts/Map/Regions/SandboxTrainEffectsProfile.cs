using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/车头烟与探照灯")]
 public sealed class SandboxTrainEffectsProfile:ScriptableObject {
  public Shader smokeShader,bodyShader;
  [Tooltip("相对车头运动根节点；不随替换模型的缩放改变。")]
  public Vector3 chimneyTop=new Vector3(0,1.84f,.9f),lampPosition=new Vector3(0,1.05f,1.68f);
  [Min(.05f)] public float chimneyHeight=.3f,chimneyRadius=.09f;
  [Range(25,110)] public float beamAngle=76;
  [Range(0,20)] public float beamDownAngle=5;
  [Min(0)] public float lampIntensity=5;
  public Color lampColor=new Color(1,.81f,.56f);
  [Min(0)] public float smokeIdleRate=10,smokeMovingRate=24,smokeRise=.5f,smokeSlip=.85f;
  [Range(16,256)] public int smokeBudget=96;
  public Vector2 smokeLifetime=new Vector2(2.5f,4),smokeSize=new Vector2(.18f,.36f);
  public Color smokeColor=new Color(.3f,.34f,.38f,.46f);
  public Quaternion BeamRotation(Vector3 forward)=>Quaternion.LookRotation(forward.normalized,Vector3.up)*Quaternion.Euler(beamDownAngle,0,0);
  public Vector3 LampOrigin(Vector3 head,Vector3 forward)=>head+Quaternion.LookRotation(forward.normalized,Vector3.up)*lampPosition;
  public void Validate(){if(!smokeShader||!bodyShader||smokeBudget<16||smokeLifetime.x<=0||smokeLifetime.y<smokeLifetime.x||smokeSize.x<=0||smokeSize.y<smokeSize.x)throw new System.InvalidOperationException("车头烟与车灯配置不完整。");}
 }
}
