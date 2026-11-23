using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    internal static class FishingBankProbe
    {
        public static Vector3[] Find(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,AtlasSite site,float step=.75f)
            =>AtlasShoreAccess.Find(plan,p,data,field,site,step);
    }
}
