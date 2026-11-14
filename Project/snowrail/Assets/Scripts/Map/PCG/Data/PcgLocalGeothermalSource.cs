using System;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>A deliberately authored natural heat resource for a place, separate from the frozen regional GEO field.
    /// This declares a usable underground source, not an air-temperature, crop-yield or hydrology simulation.</summary>
    [CreateAssetMenu(menuName="Snowrail/PCG/地点/局部天然地热")]
    public sealed class PcgLocalGeothermalSource : ScriptableObject
    {
        public string sourceId;
        public string placeId;
        public int centerCell;
        [Tooltip("取热井在地点预制体中的位置；与可见井口使用同一坐标。")]
        public Vector3 localWell;
        [Tooltip("局部热源可用强度，非气温或产量；不改写区域地热归档。")]
        [Range(.01f,1)] public float strength=.8f;

        public string ContentFingerprint => PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes(
            sourceId+"|"+placeId+"|"+centerCell+"|"+JsonUtility.ToJson(this)));

        public void Validate(string expectedPlace,PcgSiteAppearance appearance)
        {
            if(string.IsNullOrWhiteSpace(sourceId)||placeId!=expectedPlace||!appearance||
                centerCell!=appearance.centerCell||!float.IsFinite(strength)||strength<=0||strength>1||
                !float.IsFinite(localWell.x)||!float.IsFinite(localWell.y)||!float.IsFinite(localWell.z))
                throw new InvalidDataException("局部地热缺少明确身份、地点绑定或有效位置："+name);
        }
    }

    public sealed class PcgLocalGeothermalInfo
    {
        public string SourceId {get;}
        public string SourceHash {get;}
        public Vector3 MapPosition {get;}
        public float Strength {get;}
        internal PcgLocalGeothermalInfo(PcgLocalGeothermalSource source,PcgSiteAppearance appearance)
        {
            SourceId=source.sourceId;SourceHash=source.ContentFingerprint;Strength=source.strength;
            MapPosition=appearance.position+Quaternion.Euler(appearance.rotation)*source.localWell;
        }
    }
}
