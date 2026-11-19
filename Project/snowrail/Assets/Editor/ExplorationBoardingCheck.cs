using System.Collections.Generic;
using System.Reflection;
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
                var assignedEvents = AssignedEventNodes(sys);
                bool startHasNoEvent = assignedEvents.Count == 1 && assignedEvents.Contains(start);
                bool boardAtStart = sys.CanBoardNow;
                sys.ExitExpedition();
                bool exitedAtStart = !sys.IsExploring;

                graph.TryGetNode(start, out var startDef);
                string next = startDef.Neighbours != null && startDef.Neighbours.Length > 0
                    ? startDef.Neighbours[0] : null;

                bool boardMid = true, stillExploring = false;
                bool boardBack = false, exitedBack = false, forceExited = false;
                bool firstArrivalAssigned = false, revisitSkipped = false, newExpeditionReset = false;
                if (!string.IsNullOrEmpty(next))
                {
                    sys.EnterExpedition(HexCoord.Zero);
                    sys.MoveToNode(next);
                    bool pendingNotAssigned = !assignedEvents.Contains(next);
                    sys.NotifyPawnArrived(next);
                    firstArrivalAssigned = pendingNotAssigned && assignedEvents.Count == 2 && assignedEvents.Contains(next);
                    boardMid = sys.CanBoardNow;
                    sys.ExitExpedition();
                    stillExploring = sys.IsExploring;      // 应仍为 true（被拒）

                    sys.MoveToNode(start);
                    sys.NotifyPawnArrived(start);
                    revisitSkipped = assignedEvents.Count == 2 && assignedEvents.Contains(start) && assignedEvents.Contains(next);
                    boardBack = sys.CanBoardNow;
                    sys.ExitExpedition();
                    exitedBack = !sys.IsExploring;

                    sys.EnterExpedition(HexCoord.Zero);
                    newExpeditionReset = assignedEvents.Count == 1 && assignedEvents.Contains(start) && !assignedEvents.Contains(next);
                    sys.MoveToNode(next);
                    sys.NotifyPawnArrived(next);
                    newExpeditionReset &= assignedEvents.Count == 2 && assignedEvents.Contains(next);
                    sys.ForceExitExpedition();
                    forceExited = !sys.IsExploring;
                }

                bool pass = entered && boardAtStart && exitedAtStart && !boardMid && stillExploring &&
                            boardBack && exitedBack && forceExited && startHasNoEvent && firstArrivalAssigned &&
                            revisitSkipped && newExpeditionReset;
                Debug.Log($"[上车上车自检] 进入={entered} 起点可上车={boardAtStart} 起点离开={exitedAtStart} " +
                          $"中途可上车={boardMid} 中途被拒={stillExploring} 回到起点可上车={boardBack} " +
                          $"回到起点离开={exitedBack} 强制离开={forceExited} 起点不抽事件={startHasNoEvent} " +
                          $"首次到达抽取={firstArrivalAssigned} 回访跳过={revisitSkipped} 新探险重置={newExpeditionReset} " +
                          $"=> {(pass ? "PASS" : "FAIL")}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static HashSet<string> AssignedEventNodes(ExplorationSystem system)
        {
            var field = typeof(ExplorationSystem).GetField("_eventAssignedNodeIds",
                BindingFlags.Instance | BindingFlags.NonPublic);
            return (HashSet<string>)field.GetValue(system);
        }
    }
}
