using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/同源山系与森林适生")]
    public sealed class PcgLandscapeProfile : ScriptableObject
    {
        public TextAsset deltaCsv;
        public TextAsset ecologyManifest;
        public TextAsset suitabilityBytes;
        public TextAsset coverageBytes;
        public string ContentFingerprint
        {
            get
            {
                if(!deltaCsv||!ecologyManifest||!suitabilityBytes||!coverageBytes)throw new InvalidOperationException("山系指纹输入不完整。");
                return Hash(System.Text.Encoding.UTF8.GetBytes(Hash(deltaCsv.bytes)+Hash(ecologyManifest.bytes)+Hash(suitabilityBytes.bytes)+Hash(coverageBytes.bytes)));
            }
        }
        [Serializable] sealed class Manifest
        {
            public int schema;public string deltaMode;public Grid grid;public Candidate candidate;
            public string suitabilitySha256,coverageSha256;
        }
        [Serializable] sealed class Grid {public int cols,rows;}
        [Serializable] sealed class Candidate {public string revision,curveHash,stationHash,deltaCsvSha256;}

        public PcgLandscapeData Read(MapData map,string revision,string curveHash,string stationHash)
        {
            if(!deltaCsv||!ecologyManifest||!suitabilityBytes||!coverageBytes)throw new InvalidOperationException(name+"：山系或森林适生输入缺失。");
            var manifest=JsonUtility.FromJson<Manifest>(ecologyManifest.text);
            bool signedOverlay=manifest!=null&&manifest.schema==2&&manifest.deltaMode=="signed-final-overlay";
            if(manifest==null||!(manifest.schema==1&&string.IsNullOrEmpty(manifest.deltaMode)||signedOverlay)||manifest.grid==null||manifest.candidate==null||manifest.grid.cols!=map.Cols||manifest.grid.rows!=map.Rows||
                manifest.candidate.revision!=revision||manifest.candidate.curveHash!=curveHash||manifest.candidate.stationHash!=stationHash)
                throw new InvalidDataException("山系/森林数据与地图、线路或站区版本不同源。");
            byte[] csv=deltaCsv.bytes,weights=suitabilityBytes.bytes,coverage=coverageBytes.bytes;
            if(Hash(csv)!=manifest.candidate.deltaCsvSha256||Hash(weights)!=manifest.suitabilitySha256||Hash(coverage)!=manifest.coverageSha256)
                throw new InvalidDataException("山系或森林适生数据内容哈希不符。");
            int count=checked(map.Cols*map.Rows);
            if(weights.Length!=count*4||coverage.Length!=count)throw new InvalidDataException("森林适生数据长度与地图不符。");
            var delta=new Dictionary<int,float>();var seen=new HashSet<int>();
            using(var reader=new StringReader(deltaCsv.text.TrimStart('\uFEFF')))
            {
                if(reader.ReadLine()!="cell,delta")throw new InvalidDataException("山系CSV表头无效。");
                string line;while((line=reader.ReadLine())!=null)
                {
                    if(string.IsNullOrWhiteSpace(line))continue;
                    var parts=line.Split(',');
                    if(parts.Length!=2||!int.TryParse(parts[0],out int id)||id<0||id>=count||!seen.Add(id)||
                        !float.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out float value)||float.IsNaN(value)||float.IsInfinity(value)||(!signedOverlay&&value<0))
                        throw new InvalidDataException("山系CSV格号或高度无效。");
                    // Schema 2 is a complete signed overlay, never an increment to add over schema 1.
                    if(value!=0)delta.Add(id,value);
                }
            }
            var multiplier=new float[count];
            using(var reader=new BinaryReader(new MemoryStream(weights)))for(int i=0;i<count;i++)
            {
                float value=reader.ReadSingle();
                if(float.IsNaN(value)||float.IsInfinity(value)||value<0||value>1||coverage[i]>1||(coverage[i]==1)!=delta.ContainsKey(i)||coverage[i]==0&&value!=1)
                    throw new InvalidDataException("森林适生范围/权重与山系高度不一致："+i);
                multiplier[i]=value;
            }
            return new PcgLandscapeData(map,delta,multiplier,coverage);
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
    }
    public sealed class PcgLandscapeData
    {
        public readonly MapData Map;
        public readonly IReadOnlyDictionary<int,float> Delta;
        readonly float[] suitability;readonly byte[] coverage;
        internal PcgLandscapeData(MapData map,IReadOnlyDictionary<int,float> delta,float[] suitability,byte[] coverage)
        {Map=map;Delta=delta;this.suitability=suitability;this.coverage=coverage;}
        public bool Covers(int id)=>coverage[id]==1;
        public float Multiplier(int id)=>suitability[id];
    }
}
