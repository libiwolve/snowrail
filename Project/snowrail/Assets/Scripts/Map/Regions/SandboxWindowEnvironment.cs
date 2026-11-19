using System;
using UnityEngine;
namespace Snowrail.Map.Regions {
 [Serializable] public struct SandboxSnowSpace {
  public Transform root;
  public Vector3 center;
  public Vector3 halfSize;
 }
 // Explicit opt-in on a teammate-owned camera. Pose, FOV, near clipping and
 // player input remain theirs; the sandbox supplies the same outdoor weather.
 [DisallowMultipleComponent,RequireComponent(typeof(Camera))]
 public sealed class SandboxWindowEnvironment:MonoBehaviour {
  public const int MaxSnowSpaces=16;
  [Tooltip("接入沙盘天空、远山、云与极光。沙盘控制天气远裁剪；解绑时恢复。")]
  public bool sharedSky=true;
  [Tooltip("每节车厢/封闭过道的室内范围，局部中心与半尺寸；最多16个。无需增加物理碰撞体。")]
  public SandboxSnowSpace[] snowSpaces=Array.Empty<SandboxSnowSpace>();
  public int WriteSnowSpaces(Matrix4x4[] output){
   if(snowSpaces==null)return 0;
   if(snowSpaces.Length>MaxSnowSpaces)throw new InvalidOperationException("沙盘避雪范围最多16个，请合并同一车厢内的范围。");
   int count=0;
   foreach(var space in snowSpaces){
    if(!space.root)continue;
    if(space.halfSize.x<=0||space.halfSize.y<=0||space.halfSize.z<=0)throw new InvalidOperationException("沙盘避雪范围半尺寸必须大于零。");
    output[count++]=ToUnitBox(space.root,space.center,space.halfSize);
   }
   return count;
  }
  internal static Matrix4x4 ToUnitBox(Transform root,Vector3 center,Vector3 half)=>
   Matrix4x4.Scale(new Vector3(1/half.x,1/half.y,1/half.z))*Matrix4x4.Translate(-center)*root.worldToLocalMatrix;
 }
}
