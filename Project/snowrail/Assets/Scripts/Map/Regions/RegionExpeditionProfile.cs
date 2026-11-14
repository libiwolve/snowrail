using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/双地区配方")]
    public sealed class RegionExpeditionProfile : ScriptableObject
    {
        public const int GeneratorVersion = 3;
        [Header("标准地区；本阶段连接两个地区")]
        public int seed = 20261114;
        [Range(96,256)] public int columns = 144;
        [Range(80,192)] public int rows = 112;
        [Min(.1f)] public float hexRadius = 1;
        [Header("自然环境")]
        [Range(0,1)] public float forestChance = .29f;
        [Min(0)] public float mountainHeight = 19;
        public Material snow, rock, railBed, railSteel, sleepers, water, timber;
        public GameObject[] treeTemplates;
        [Header("聚落组合；布局与净空共同读取半径")]
        public CompactSiteProfile departure, timberTown, miningTown, destination;
        [Header("行车；课堂速度独立于正常速度")]
        [Min(.1f)] public float normalSpeed = 1.15f;
        [Min(10)] public float classroomSeconds = 90;
        public float Width => columns*Mathf.Sqrt(3)*hexRadius;
        public float Depth => rows*1.5f*hexRadius;
        public void Validate()
        {
            if(columns<96||rows<80||hexRadius<=0||normalSpeed<=0||classroomSeconds<10)
                throw new InvalidOperationException("地区尺寸或行车配置无效。");
            if(!snow||!rock||!railBed||!railSteel||!sleepers||!water||!timber||treeTemplates==null||treeTemplates.Length==0)
                throw new InvalidOperationException("地区美术配置缺失，请补齐配方引用。");
            foreach(var t in treeTemplates)if(!t)throw new InvalidOperationException("地区树形模板缺失。");
            foreach(var s in new[]{departure,timberTown,miningTown,destination})
            {if(!s)throw new InvalidOperationException("地区聚落组合缺失。");s.Validate();}
        }
    }
}
