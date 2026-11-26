using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>棋盘行走用的棋子：视觉统一走 <see cref="ExplorerPawnArt"/>，不再用程序化拼件。</summary>
    public sealed class ExpeditionTravelerPawn : MonoBehaviour
    {
        public static GameObject Create() => ExplorerPawnArt.Create();
    }
}
