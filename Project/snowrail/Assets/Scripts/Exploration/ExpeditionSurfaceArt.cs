using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/多地形地表素材")]
    public sealed class ExpeditionSurfaceArt : ScriptableObject
    {
        [Serializable] public sealed class Layer
        {
            public ExpeditionBiome biome;
            public Texture2D texture;
            [Min(0.2f)] public float tileSize=3.2f;
            [Range(0,1)] public float opacity=0.88f;
            public Color tint=Color.white;
        }
        [Tooltip("13 种地表一一对应；缺少配置明确失败，不回退雪原。")]
        public Layer[] layers = new Layer[0];
        [Range(0,1)] public float reliefStrength=0.28f;
        [Range(0,1)] public float boundaryInk=0.12f;
        public Color ink=new Color(0.16f,0.20f,0.22f);
        [Tooltip("对材质细节做稳定的偏移/旋转混合，减少大面积重复；地理分区保持不变。")]
        public bool varyTileDetails;

        public Layer[] RequireLayers()
        {
            var result=new Layer[13];
            foreach(var layer in layers)
            {
                int id=(int)layer.biome;
                if(id<0||id>=13||result[id]!=null)throw new InvalidOperationException("重复或无效地表主题："+layer.biome);
                if(layer.texture==null||!layer.texture.isReadable)throw new InvalidOperationException("地表贴图缺失/不可读："+layer.biome);
                result[id]=layer;
            }
            for(int i=0;i<result.Length;i++)if(result[i]==null)throw new InvalidOperationException("缺少地表配置："+(ExpeditionBiome)i);
            return result;
        }
    }
}
