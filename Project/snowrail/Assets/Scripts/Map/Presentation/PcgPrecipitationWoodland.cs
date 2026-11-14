using System;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/长期降水林层")]
    public sealed class PcgPrecipitationWoodland : ScriptableObject
    {
        public TextAsset originalRain;
        [Range(0,1)] public float rainStart=.18f,rainCore=.40f;
        [Min(10)] public float standWidth=75;
        [Range(0,1)] public float groveStart=.32f,groveCore=.58f,forestWeight=.86f;
        [Serializable] public sealed class Sample {public int cell;public double value;}
        [Serializable] public sealed class Field {
            public int seed,columns,rows,nx,nz;public string source,sourceSha256;public double[] lattice;public Sample[] samples;
        }
        [NonSerialized]Field field;
        void OnEnable(){field=null;}
        void OnValidate(){field=null;}
        Field Data {
            get{
                if(field!=null)return field;
                if(!originalRain)throw new InvalidOperationException("缺少原PCG降水场");
                var loaded=JsonUtility.FromJson<Field>(originalRain.text);
                if(loaded==null||loaded.columns<2||loaded.rows<2||loaded.nx<1||loaded.nz<1||
                   loaded.lattice==null||loaded.lattice.Length!=(loaded.nx+1)*(loaded.nz+1)||
                   string.IsNullOrEmpty(loaded.sourceSha256))throw new InvalidOperationException("降水场尺寸或来源缺失");
                foreach(double n in loaded.lattice)if(double.IsNaN(n)||double.IsInfinity(n)||n<0||n>1)throw new InvalidOperationException("降水场值无效");
                field=loaded;return field;
            }
        }
        public void ValidateMap(MapData map){
            var d=Data;if(map.Cols!=d.columns||map.Rows!=d.rows||rainCore<=rainStart||groveCore<=groveStart||standWidth<10)throw new InvalidOperationException("降水场与地图或林层配置不匹配");
        }
        public double Rain(int id){
            var f=Data;if(id<0||id>=f.columns*f.rows)throw new ArgumentOutOfRangeException(nameof(id));
            int row=id/f.columns,col=id%f.columns;
            double u=(col+.5*(row&1))/(f.columns-.5+1e-9/Math.Sqrt(3)),v=1.5*row/(1.5*(f.rows-1)+1e-9);
            double x=Math.Min(.9999,Math.Max(0,u))*f.nx,z=Math.Min(.9999,Math.Max(0,v))*f.nz;
            int ix=(int)x,iz=(int)z;double tx=x-ix,tz=z-iz;tx=tx*tx*(3-2*tx);tz=tz*tz*(3-2*tz);int i=iz*(f.nx+1)+ix;
            return (f.lattice[i]*(1-tx)+f.lattice[i+1]*tx)*(1-tz)+(f.lattice[i+f.nx+1]*(1-tx)+f.lattice[i+f.nx+2]*tx)*tz;
        }
        public float Weight(MapCell cell){
            if(cell.HasWater)return 0;
            float water=Mathf.SmoothStep(0,1,Mathf.InverseLerp(rainStart,rainCore,(float)Rain(cell.Index)));
            float x=cell.X/standWidth,z=cell.Z/standWidth;
            float clump=.76f*Mathf.PerlinNoise(17.4f+x,41.9f+z)+.24f*Mathf.PerlinNoise(6.1f+x*2.7f,30.2f+z*2.7f);
            float trees=Mathf.SmoothStep(0,1,Mathf.InverseLerp(groveStart,groveCore,clump));
            return water*trees*forestWeight;
        }
        public void CheckSourceSamples(){
            foreach(var s in Data.samples??new Sample[0])if(Math.Abs(Rain(s.cell)-s.value)>1e-10)throw new InvalidOperationException("降水场插值与原脚本不同");
        }
    }
}
