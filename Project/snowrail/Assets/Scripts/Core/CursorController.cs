using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Core
{
    /// <summary>
    /// 全项目**唯一**改写 <c>Cursor.lockState</c> / <c>Cursor.visible</c> 的地方。
    ///
    /// 光标状态由三类意图合成，别的脚本只表达意图，不直接碰 Cursor：
    ///
    ///   1. 玩家想锁定 —— <see cref="SetGameplayLock"/>（进第一人称 true，按 Esc / 切沙盘 false）
    ///   2. UI 要自由光标 —— <see cref="RequestFree"/> / <see cref="ReleaseFree"/>（可重入，谁要谁登记）
    ///   3. 按住 Alt 的临时放开 —— <see cref="SetTemporaryFree"/>
    ///
    /// 合成规则只有一句：**锁定 = 玩家想锁 && 没有 UI 占用 && 没按临时键**。
    ///
    /// 为什么要有它：以前 PlayerFirstPerson / SandboxTrainBridge / InteractWindowHost 各自写
    /// Cursor.*，还出现过"每帧强行把光标压成放开"的补丁。集中之后这些都不用再互相防。
    /// </summary>
    public static class CursorController
    {
        /// <summary>玩家意图：想不想把光标锁进游戏。</summary>
        public static bool GameplayLock { get; private set; }

        /// <summary>当前是否有 UI 占着光标（登记表非空）。</summary>
        public static bool UiWantsFree => _freeHolders.Count > 0;

        /// <summary>是否正按着"临时放开"键（Alt）。</summary>
        public static bool TemporaryFree { get; private set; }

        /// <summary>光标此刻的真实状态（不是意图）。</summary>
        public static bool IsLocked => Cursor.lockState == CursorLockMode.Locked;

        private static readonly HashSet<object> _freeHolders = new HashSet<object>();

        /// <summary>玩家层：想锁定 / 不想锁定。重复设同一个值不会有副作用。</summary>
        public static void SetGameplayLock(bool on)
        {
            if (GameplayLock == on) return;
            GameplayLock = on;
            Apply();
        }

        /// <summary>UI 层：我需要自由光标（可重复调用，按 owner 去重）。</summary>
        public static void RequestFree(object owner)
        {
            if (owner == null) return;
            if (_freeHolders.Add(owner)) Apply();
        }

        /// <summary>UI 层：我用完了。owner 必须和 RequestFree 时是同一个对象。</summary>
        public static void ReleaseFree(object owner)
        {
            if (owner == null) return;
            if (_freeHolders.Remove(owner)) Apply();
        }

        /// <summary>临时放开（按住 Alt 之类）。</summary>
        public static void SetTemporaryFree(bool on)
        {
            if (TemporaryFree == on) return;
            TemporaryFree = on;
            Apply();
        }

        /// <summary>场景切换/重进 Play 时清状态（可选调用）。</summary>
        public static void Reset()
        {
            GameplayLock = false;
            TemporaryFree = false;
            _freeHolders.Clear();
            Apply();
        }

        /// <summary>唯一写 Cursor 的地方。</summary>
        private static void Apply()
        {
            PruneDestroyedHolders();

            bool shouldLock = GameplayLock && _freeHolders.Count == 0 && !TemporaryFree;
            Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !shouldLock;
        }

        /// <summary>
        /// 登记表里可能留着已经被销毁的 UI（窗口被 Destroy 却没走 ReleaseFree）。
        /// 这里顺手剔掉，免得光标一直锁不回去。
        /// </summary>
        private static void PruneDestroyedHolders()
        {
            if (_freeHolders.Count == 0) return;

            List<object> dead = null;
            foreach (object holder in _freeHolders)
            {
                if (holder is Object unityObject && unityObject == null)
                {
                    (dead ??= new List<object>()).Add(holder);
                }
            }

            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++) _freeHolders.Remove(dead[i]);
        }
    }
}
