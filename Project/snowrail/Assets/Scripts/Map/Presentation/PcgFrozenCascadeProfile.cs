using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [Serializable] public sealed class PcgFrozenCascadeSite
    {
        public string id;
        public int upstreamCell,downstreamCell;
        public float expectedTop,expectedBottom;
        public bool enabled=true;
    }

    [CreateAssetMenu(menuName="Snowrail/沙盘表现/已确认的冻瀑")]
    public sealed class PcgFrozenCascadeProfile : ScriptableObject
    {
        public bool enabled=true;
        public Material material;
        [Min(.01f)] public float minimumDrop=.5f;
        [Min(.001f)] public float surfaceTolerance=.02f;
        [Range(.5f,1)] public float edgeCoverage=.98f;
        [Min(.01f)] public float iceThickness=.08f;
        [Range(.1f,.7f)] public float apronReach=.45f;
        [Range(3,16)] public int ribbons=7;
        public Color ice=new Color(.46f,.70f,.77f),snow=new Color(.87f,.93f,.94f);
        [Tooltip("只列有真实上游/下游依据的地点；不自动把所有水面高差变成瀑布。")]
        public PcgFrozenCascadeSite[] sites=Array.Empty<PcgFrozenCascadeSite>();

        public void Validate()
        {
            if(!material||sites==null||minimumDrop<=0||surfaceTolerance<=0||edgeCoverage<.5f||edgeCoverage>1||
                iceThickness<=0||apronReach<.1f||apronReach>.7f||ribbons<3||ribbons>16)
                throw new InvalidOperationException("冻瀑配置缺失或无效。");
            var ids=new System.Collections.Generic.HashSet<string>();
            foreach(var site in sites)
                if(site==null||string.IsNullOrWhiteSpace(site.id)||!ids.Add(site.id)||site.upstreamCell<0||site.downstreamCell<0||
                    site.upstreamCell==site.downstreamCell||float.IsNaN(site.expectedTop)||float.IsInfinity(site.expectedTop)||
                    float.IsNaN(site.expectedBottom)||float.IsInfinity(site.expectedBottom)||site.expectedTop-site.expectedBottom<minimumDrop)
                    throw new InvalidOperationException("冻瀑地点必须有唯一ID、真实上下游和有效落差。");
        }
    }
}
