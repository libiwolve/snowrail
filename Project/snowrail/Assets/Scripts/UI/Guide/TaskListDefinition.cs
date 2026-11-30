using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Events;
using UnityEngine;

namespace Snowrail.UI
{
    public enum TaskState
    {
        Locked,
        Available,
        Completed,
    }

    [Serializable]
    public sealed class TaskStep
    {
        public string id;
        public string text;
        public string[] prerequisites = Array.Empty<string>();
        [Tooltip("可选：事件/登车等完成键；为空时只接受主动 Complete。")]
        public string completionKey;
    }

    [CreateAssetMenu(menuName = "Snowrail/任务清单", fileName = "TaskList")]
    public sealed class TaskListDefinition : ScriptableObject
    {
        public string title = "任务";
        public TaskStep[] tasks = Array.Empty<TaskStep>();
    }

    public sealed class TaskRuntime
    {
        public TaskStep Definition;
        public TaskState State;
    }

    /// <summary>
    /// 单次探险的任务状态。只计算状态，不引用 UI，也不直接完成玩法。
    /// </summary>
    public sealed class TaskListService : IDisposable
    {
        private readonly List<TaskRuntime> tasks = new List<TaskRuntime>();
        private readonly HashSet<string> completed = new HashSet<string>();
        private readonly Dictionary<string, TaskStep> byId = new Dictionary<string, TaskStep>();
        private EventSystem events;

        public event Action Changed;
        public IReadOnlyList<TaskRuntime> Tasks => tasks;
        public IReadOnlyCollection<string> Completed => completed;

        public TaskListService(TaskListDefinition definition)
        {
            if (definition != null)
            {
                foreach (var step in definition.tasks ?? Array.Empty<TaskStep>())
                {
                    if (step == null || string.IsNullOrEmpty(step.id)) continue;
                    if (byId.ContainsKey(step.id))
                    {
                        Debug.LogError("[TaskList] duplicate task id: " + step.id, definition);
                        continue;
                    }
                    byId.Add(step.id, step);
                    tasks.Add(new TaskRuntime { Definition = step });
                }
            }
            ValidatePrerequisites();
            Refresh();

            events = EventSystem.Instance;
            if (events != null) events.ChainStarted += OnChainStarted;
        }

        private void OnChainStarted(string instanceId)
        {
            if (events == null) return;
            var source = events.ActiveEvents?
                .FirstOrDefault(e => e.InstanceId == instanceId)?.SourceNodeId;
            if (!string.IsNullOrEmpty(source)) CompleteByKey(source);
        }

        public void Dispose()
        {
            if (events != null) events.ChainStarted -= OnChainStarted;
            events = null;
        }

        public bool Complete(string taskId)
        {
            var task = tasks.FirstOrDefault(t => t.Definition.id == taskId);
            if (task == null || task.State != TaskState.Available) return false;
            if (!completed.Add(taskId)) return false;
            Refresh();
            Changed?.Invoke();
            return true;
        }

        public bool CompleteByKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            var task = tasks.FirstOrDefault(t =>
                t.State == TaskState.Available && KeyMatches(t.Definition.completionKey, key));
            return task != null && Complete(task.Definition.id);
        }

        private static bool KeyMatches(string taskKey, string eventKey)
        {
            if (string.IsNullOrEmpty(taskKey) || string.IsNullOrEmpty(eventKey)) return false;
            if (string.Equals(taskKey, eventKey, StringComparison.Ordinal)) return true;
            // 固定站点发布的事件来源是 worldId/opening/A1；任务只写 A1。
            return eventKey.EndsWith("/" + taskKey, StringComparison.Ordinal);
        }

        public bool TryEvaluate(Func<TaskStep, bool> predicate)
        {
            if (predicate == null) return false;
            var task = tasks.FirstOrDefault(t =>
                t.State == TaskState.Available && predicate(t.Definition));
            return task != null && Complete(task.Definition.id);
        }

        public TaskState StateOf(string taskId)
        {
            var task = tasks.FirstOrDefault(t => t.Definition.id == taskId);
            return task != null ? task.State : TaskState.Locked;
        }

        public void Reset()
        {
            completed.Clear();
            Refresh();
            Changed?.Invoke();
        }

        private void Refresh()
        {
            foreach (var task in tasks)
            {
                if (completed.Contains(task.Definition.id))
                {
                    task.State = TaskState.Completed;
                    continue;
                }

                bool ready = (task.Definition.prerequisites ?? Array.Empty<string>())
                    .All(completed.Contains);
                task.State = ready ? TaskState.Available : TaskState.Locked;
            }
        }

        private void ValidatePrerequisites()
        {
            foreach (var task in tasks)
            {
                foreach (var prerequisite in task.Definition.prerequisites ?? Array.Empty<string>())
                {
                    if (string.IsNullOrEmpty(prerequisite) || !byId.ContainsKey(prerequisite))
                        Debug.LogError("[TaskList] missing prerequisite: " + task.Definition.id + " -> " + prerequisite);
                }
            }

            var visiting = new HashSet<string>();
            var visited = new HashSet<string>();
            foreach (var task in tasks)
                if (HasCycle(task.Definition.id, visiting, visited))
                    Debug.LogError("[TaskList] prerequisite cycle at: " + task.Definition.id);
        }

        private bool HasCycle(string id, HashSet<string> visiting, HashSet<string> visited)
        {
            if (visited.Contains(id)) return false;
            if (!visiting.Add(id)) return true;
            if (byId.TryGetValue(id, out var task))
            {
                foreach (var prerequisite in task.prerequisites ?? Array.Empty<string>())
                    if (HasCycle(prerequisite, visiting, visited)) return true;
            }
            visiting.Remove(id);
            visited.Add(id);
            return false;
        }
    }
}
