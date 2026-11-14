using UnityEngine;

namespace Snowrail.Train.Runtime
{
    /// <summary>
    /// 粮运支线的运行参数与两条冻结曲线。曲线以 TextAsset 形式随资产注入，运行时不再读盘。
    /// 单独成文件：Unity 要求 ScriptableObject 的类名与文件名一致，否则保存出来的资产 m_Script 为空。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/粮运支线路线", fileName = "GrainBranchRoute")]
    public sealed class GrainBranchRoute : ScriptableObject
    {
        [Header("曲线（冻结件，SHA 校验失败会拒绝运行）")]
        public TextAsset trunk;
        public TextAsset branch;
        [Tooltip("干线 JSON 的 SHA-256（大写十六进制）；留空则不校验")] public string trunkSha256 = "";
        [Tooltip("支线 JSON 的 SHA-256（大写十六进制）；留空则不校验")] public string branchSha256 = "";

        [Header("几何")]
        [Tooltip("岔心在干线上的弧长（m）")] public float junctionS = 733.9f;
        [Tooltip("头车停车弧长（支线盆地端为 0）；装粮台中心 10.082 m，三车中心对齐台心时头车 5.882 m")] public float headStopBranchArc = 5.882096f;
        [Tooltip("直行场景在岔心之后继续走多远（m）")] public float straightRunM = 300f;
        [Tooltip("起步时车头在岔心前方多少米")] public float startAheadM = 70f;

        [Header("运动")]
        [Tooltip("子步长（m），与离线探针一致")] public float step = 0.05f;
        [Range(0.5f, 8f)] public float cruiseSpeedMps = 3.5f;
        [Tooltip("子步上限（秒）；只用于拆分子步，不裁剪总时长")] public float maxFrameDt = 0.05f;
    }
}
