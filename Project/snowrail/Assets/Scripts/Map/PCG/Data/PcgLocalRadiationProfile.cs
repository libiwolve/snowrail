using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    public enum PcgRadiationBand { Unknown, OutsideLocalZone, Caution, Restricted }

    /// <summary>Authored local fallout zone, not a dose, wind or water-transport simulation.</summary>
    [CreateAssetMenu(menuName="Snowrail/PCG/危险/局部核污染区")]
    public sealed class PcgLocalRadiationProfile : ScriptableObject
    {
        public bool enabled=true;
        public string sourceId="p1-impact-fallout";
        public string terrainRevision;
        [Tooltip("污染来源跟随既有弹坑外观位置，不绑定某一座城市。")]
        public PcgSiteAppearance source;
        [Tooltip("设计设定的限制区半径，地图单位；不是实测辐射剂量。")]
        [Min(1)] public float restrictedRadius=155;
        [Min(1)] public float cautionRadius=210;
        public Vector3 Center=>source.position;
        public string ContentFingerprint
        {
            get
            {
                Validate();var c=CultureInfo.InvariantCulture;var at=Center;
                string text=sourceId+"|"+terrainRevision+"|"+enabled+"|"+source.centerCell+"|"+
                    at.x.ToString("R",c)+"|"+at.z.ToString("R",c)+"|"+restrictedRadius.ToString("R",c)+"|"+cautionRadius.ToString("R",c);
                return PcgPlaceSource.Hash(Encoding.UTF8.GetBytes(text));
            }
        }
        public void Validate()
        {
            if(!source||!source.prefab||source.centerCell<0||string.IsNullOrWhiteSpace(sourceId)||string.IsNullOrWhiteSpace(terrainRevision)||
                !float.IsFinite(restrictedRadius)||!float.IsFinite(cautionRadius)||restrictedRadius<=0||cautionRadius<=restrictedRadius||
                !float.IsFinite(Center.x)||!float.IsFinite(Center.z))throw new InvalidOperationException("局部核污染区缺少来源或有效范围。");
        }
        public PcgRadiationBand AtMapLocal(Vector3 position)
        {
            Validate();if(!enabled)return PcgRadiationBand.Unknown;
            if(!float.IsFinite(position.x)||!float.IsFinite(position.z))throw new ArgumentException("污染查询坐标无效。");
            float d=new Vector2(position.x-Center.x,position.z-Center.z).magnitude;
            return d<=restrictedRadius?PcgRadiationBand.Restricted:d<=cautionRadius?PcgRadiationBand.Caution:PcgRadiationBand.OutsideLocalZone;
        }
    }
}
