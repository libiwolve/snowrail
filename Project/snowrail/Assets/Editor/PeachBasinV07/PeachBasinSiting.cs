using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Read-only local horizon study. Uses the actual bed positions, P1 water flags and published geo field.
    public static class PeachBasinSiting
    {
        [MenuItem("Snowrail/查看桃花源采光与水源",false,5)]
        public static void Measure()
        {
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
            if(Application.isPlaying||!boot||boot.places!=p.places||boot.landscape!=p.landscape)throw new InvalidOperationException("请在当前长途沙盘编辑模式使用。");
            var farm=p.places.bindings.Single(b=>b.placeId=="p1-farm-433343").appearance;
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==farm.prefab);
            var houses=site.GetComponentsInChildren<Transform>().Where(t=>t.Find("六边种植床")&&t.Find("种植")).OrderBy(t=>t.name,StringComparer.Ordinal).ToArray();
            if(houses.Length!=12)throw new InvalidDataException("暖棚实例数量与交接不一致。");
            var lamp=Object.FindObjectsOfType<Light>().Single(l=>l.isActiveAndEnabled&&l.type==LightType.Directional);
            var toSun=-lamp.transform.forward;float elevation=Mathf.Asin(toSun.y)*Mathf.Rad2Deg;
            float bearing=Mathf.Repeat(Mathf.Atan2(toSun.x,toSun.z)*Mathf.Rad2Deg,360);
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var policy=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var normal=new MapProtectedSurface(map,p.sharedSurface,policy.Delta);
            string parent=Path.GetFullPath("../../美术/主项目集成-2026-11-12/peach-pass");string path=Path.Combine(parent,"combined-candidate.csv");
            const string hash="64732210D6D4A84DD9F011B4FDC24B3A411B076A3CBAA0260D11ED949FC5ADC8";
            if(!File.Exists(path)||!string.Equals(PcgGenerationFingerprint.HashFile(path),hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请先恢复交接版累计山形文件。");
            var deltas=File.ReadLines(path).Skip(1).Select(s=>s.Split(',')).ToDictionary(v=>int.Parse(v[0]),v=>float.Parse(v[1],CultureInfo.InvariantCulture));
            var candidate=new MapProtectedSurface(map,p.sharedSurface,deltas);
            var horizon=new List<string>{"house,bearing_deg,baseline_horizon_deg,candidate_horizon_deg,sampled_to_m"};
            var beds=new List<string>{"house,x,y,z,water_cell,water_level,water_ice,water_distance_m,nearest_cell_geo,geo_peak_within_50m,nearest_thermal_shore_proxy_m,sun_az_deg,sun_el_deg,baseline_sun_margin_deg,candidate_sun_margin_deg"};
            var shore=p.thermalShore;if(!shore)throw new InvalidDataException("缺少现役泉岸选址门槛。");
            var wet=map.Cells.Where(c=>c.HasWater).ToArray();
            var warm=map.Cells.Where(c=>c.Geo>=shore.minimumGeo&&c.WaterDist<=shore.maximumWaterDistance&&!c.HasWater).ToArray();
            foreach(var house in houses)
            {
                var point=house.TransformPoint(new Vector3(0,.16f,0))-p.world.mapSource.RootOffset;
                float Sq(MapCell c)=>Mathf.Pow(c.X-point.x,2)+Mathf.Pow(c.Z-point.z,2);
                var nearby=map.Cells.Where(c=>Sq(c)<=2500).ToArray();var nearest=nearby.Aggregate((a,b)=>Sq(a)<Sq(b)?a:b);
                var water=wet.Aggregate((a,b)=>Sq(a)<Sq(b)?a:b);float proxy=warm.Length>0?Mathf.Sqrt(warm.Min(Sq)):float.NaN;
                (float a,float b,float dist) Ray(float angle)
                {
                    float dx=Mathf.Sin(angle*Mathf.Deg2Rad),dz=Mathf.Cos(angle*Mathf.Deg2Rad),a=-90,b=-90,last=0;
                    for(float d=map.CellW*.5f;d<=600;d+=map.CellW*.5f){
                        float x=point.x+dx*d,z=point.z+dz*d;
                        if(!normal.TrySample(x,z,out float ha)||!candidate.TrySample(x,z,out float hb))break;
                        a=Mathf.Max(a,Mathf.Atan2(ha-point.y,d)*Mathf.Rad2Deg);b=Mathf.Max(b,Mathf.Atan2(hb-point.y,d)*Mathf.Rad2Deg);last=d;
                    }
                    if(last==0)throw new InvalidDataException("暖棚不在地表上："+house.name);return(a,b,last);
                }
                for(int i=0;i<16;i++){float angle=i*22.5f;var result=Ray(angle);horizon.Add(FormattableString.Invariant($"{house.name},{angle:F1},{result.a:F2},{result.b:F2},{result.dist:F1}"));}
                var sun=Ray(bearing);
                beds.Add(FormattableString.Invariant($"{house.name},{point.x:F2},{point.y:F2},{point.z:F2},{water.Index},{water.Level},{water.Ice},{Mathf.Sqrt(Sq(water)):F2},{nearest.Geo:F4},{nearby.Max(c=>c.Geo):F4},{proxy:F2},{bearing:F2},{elevation:F2},{elevation-sun.a:F2},{elevation-sun.b:F2}"));
            }
            string output=Path.Combine(parent,"siting");Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output,"terrain-horizon.csv"),horizon);File.WriteAllLines(Path.Combine(output,"beds.csv"),beds);
            File.WriteAllText(Path.Combine(output,"scope.txt"),FormattableString.Invariant($"{boot.gameObject.scene.path}; farm {farm.centerCell}; candidate {hash}; directional light {lamp.name}, azimuth {bearing:F2} from +Z toward +X, elevation {elevation:F2}. Bed +0.16m, local terrain only, <=600m every {map.CellW*.5f:F3}m, stops at boundary. Water distances to cell centres. Thermal proxy: dry cell Geo >= {shore.minimumGeo} and WaterDist <= {shore.maximumWaterDistance}; omits designated spring region, placement and other conditions; not a proven heat source. Not seasonal insolation or proof of water supply. No scene edits."));
            Debug.Log("桃花源现址调查："+output);
        }
    }
}
