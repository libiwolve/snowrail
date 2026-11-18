using UnityEditor;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Exploration;

namespace Snowrail.EditorTools
{
    /// <summary>上车规则自检：只有初始节点允许上车，强制离开不受限。</summary>
    public static class ExplorationBoardingCheck
    {
        [MenuItem("Snowrail/探险/自检：只有初始节点能上车")]
        public static void Run()
        {
            var go = new GameObject("BoardingCheck");
            try
            {
                var graph = go.AddComponent<ExplorationGraph>();
                var sys = go.AddComponent<ExplorationSystem>();
                sys.SetGraph(graph);

                bool entered = sys.EnterExpedition(HexCoord.Zero);
                string start = graph.StartNodeId;
                bool boardAtStart = sys.CanBoardNow;
                sys.ExitExpedition();
                bool exitedAtStart = !sys.IsExploring;

                graph.TryGetNode(start, out var startDef);
                string next = startDef.Neighbours != null && startDef.Neighbours.Length > 0
                    ? startDef.Neighbours[0] : null;

                bool boardMid = true, stillExploring = false;
                bool boardBack = false, exitedBack = false, forceExited = false;
                if (!string.IsNullOrEmpty(next))
                {
                    sys.EnterExpedition(HexCoord.Zero);
                    sys.MoveToNode(next);
                    sys.NotifyPawnArrived(next);
                    boardMid = sys.CanBoardNow;
                    sys.ExitExpedition();
                    stillExploring = sys.IsExploring;      // 应仍为 true（被拒）

                    sys.MoveToNode(start);
                    sys.NotifyPawnArrived(start);
                    boardBack = sys.CanBoardNow;
                    sys.ExitExpedition();
                    exitedBack = !sys.IsExploring;

                    sys.EnterExpedition(HexCoord.Zero);
                    sys.MoveToNode(next);
                    sys.NotifyPawnArrived(next);
                    sys.ForceExitExpedition();
                    forceExited = !sys.IsExploring;
                }

                bool pass = entered && boardAtStart && exitedAtStart && !boardMid && stillExploring &&
                            boardBack && exitedBack && forceExited;
                Debug.Log($"[上车上车自检] 进入={entered} 起点可上车={boardAtStart} 起点离开={exitedAtStart} " +
                          $"中途可上车={boardMid} 中途被拒={stillExploring} 回到起点可上车={boardBack} " +
                          $"回到起点离开={exitedBack} 强制离开={forceExited} => {(pass ? "PASS" : "FAIL")}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
