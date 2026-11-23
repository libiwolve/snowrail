using UnityEngine;

namespace Snowrail.Map.Regions {
 // Generated locally from the shared demo recipe; Resources includes its prefab dependencies in builds.
 public sealed class SandboxDefaultContent : ScriptableObject {
  public const string ResourcePath="SandboxGenerated/DefaultContent";
  public GameObject prefab;
  public static GameObject Load(){
   var content=Resources.Load<SandboxDefaultContent>(ResourcePath);
   return content?content.prefab:null;
  }
 }
}
