using UnityEngine;
namespace Snowrail.Map.Regions {
 // One Play session, survives formal scene round-trips, resets even when domain reload is disabled.
 internal static class SandboxSessionMemory {
  static string json,worldId;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset(){json=null;worldId=null;}
  public static AtlasJourneyMemory Read(string id)=>id==worldId&&!string.IsNullOrEmpty(json)?JsonUtility.FromJson<AtlasJourneyMemory>(json):null;
  public static void Save(RegionAtlasWorld world){if(!Application.isPlaying||world==null||world.Memory==null||world.persist)return;worldId=world.Plan.worldId;json=JsonUtility.ToJson(world.Memory);}
 }
}
