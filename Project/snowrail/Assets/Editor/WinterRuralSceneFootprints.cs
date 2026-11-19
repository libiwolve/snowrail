using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
public static class WinterRuralSceneFootprints {
[MenuItem("Snowrail/聚落/查看场景景物占地")]
public static void Read(){
foreach(var t in Object.FindObjectsOfType<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject)==t.gameObject)){
var rs=t.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!r.GetComponentInParent<MapStreamChunk>()&&!r.GetComponentInParent<PcgSandtableBase>()).ToArray();
foreach(var r in rs.Where(r=>r.bounds.size.x*r.bounds.size.z>10000))Debug.Log("[Rural footprint] "+t.name+" / "+r.name+" "+r.bounds+" source="+AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)));
}
}
}}
