// =============================================================================
// HandCardSystemChecks.cs - 手牌模型边界自验证
//
// 运行方式：
//   Unity -batchmode -quit -projectPath <project> \
//     -executeMethod Snowrail.Editor.HandCardSystemChecks.Run
//
// 该检查不加载场景、不修改 Core；它在编辑器里创建临时 GameManager、角色和
// CardData，逐项验证模型契约后立即销毁对象。失败会 Debug.LogError，成功打印
// 明确的通过计数，方便 CI/命令行验收。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Snowrail.Cards;
using Snowrail.Core;

namespace Snowrail.Editor
{
    public static class HandCardSystemChecks
    {
        private static int _passed;
        private static int _failed;

        [MenuItem("Tools/Snowrail/卡牌/Run Hand Card System Checks")]
        public static void Run()
        {
            _passed = 0;
            _failed = 0;
            GameObject managerObject = null;
            GameObject systemObject = null;
            MockDirector director = null;
            var createdAssets = new List<CardData>();

            try
            {
                managerObject = new GameObject("[HandCardSystemChecks_Manager]");
                var manager = managerObject.AddComponent<GameManager>();
                // GameManager.Awake calls DontDestroyOnLoad, which is Play Mode only.
                // Seed its private singleton/state backing fields directly for Edit Mode.
                SetBackingField(manager, "<Instance>k__BackingField", manager);
                SetBackingField(manager, "<State>k__BackingField", new GameState());

                systemObject = new GameObject("[HandCardSystemChecks_Cards]");
                var system = systemObject.AddComponent<HandCardSystem>();
                InvokePrivate(system, "Awake");
                Check(ReferenceEquals(Services.Hand, system), "system registers itself through Services.Hand");

                var equipment = CreateCard("check_equipment", CardKind.Equipment, createdAssets);
                var duplicate = CreateCard("check_duplicate", CardKind.Item, createdAssets);
                var action = CreateCard("check_action", CardKind.Action, createdAssets);
                var eventCard = CreateCard("check_event", CardKind.Event, createdAssets);

                int cardsChanged = 0;
                int handChanged = 0;
                GameEvents.CardsChanged += _ => cardsChanged++;
                system.OnHandChanged += () => handChanged++;

                var first = system.Add(duplicate);
                var second = system.Add(duplicate);
                Check(first != null && second != null, "Add creates two instances from one immutable drawing");
                Check(system.Hand.Count == 2 && ReferenceEquals(system.FindInHand(duplicate.Id), first),
                    "Hand combines ordinary cards and FindInHand returns first duplicate");
                Check(system.Add(eventCard) == null && system.LastFailure.Length > 0,
                    "Event drawings are kept out of the hand zone");

                Check(system.TryPlayInstance(first), "first duplicate can be played");
                Check(first.IsTapped, "successful play taps the instance");
                Check(system.TryPlay(duplicate.Id), "TryPlay skips tapped duplicate and plays first available");
                Check(second.IsTapped, "second duplicate is tapped after first is unavailable");

                first.IsTapped = false;
                first.IsFaceDown = true;
                Check(!system.TryPlayInstance(first) && !first.IsTapped,
                    "face-down instance cannot be played and remains unchanged");
                first.IsFaceDown = false;
                first.StackCount = 0;
                Check(!system.TryPlayInstance(first) && !first.IsTapped,
                    "zero-stack instance cannot be played and remains unchanged");
                first.StackCount = 1;

                director = new MockDirector();
                Services.Register<ICameraDirector>(director);
                director.IsTransitioning = true;
                first.IsTapped = false;
                Check(!system.TryPlayInstance(first) && !first.IsTapped,
                    "transition blocks card interaction without tapping");
                director.IsTransitioning = false;

                var rejectingResolver = new RejectingResolver();
                system.PlayResolver = rejectingResolver;
                first.IsTapped = false;
                Check(!system.TryPlayInstance(first) && !first.IsTapped,
                    "resolver rejection leaves card untapped");
                system.PlayResolver = null;

                system.AddTemporary(new List<CardData> { action, equipment });
                Check(system.Hand.Count == 3 && system.FindInHand(action.Id) != null,
                    "temporary Action enters merged Hand view");
                Check(system.FindInHand(equipment.Id) == null,
                    "non-Action card is rejected by AddTemporary");
                system.RecycleTemporary();
                Check(manager.State.Cards.Temporary.Count == 0 && manager.State.Cards.DiscardPile.Count == 1,
                    "RecycleTemporary moves only temporary cards to discard");

                var character = new CharacterState("check_character", "Check Character", Profession.Guard,
                    10f, 10f, 10f, 10f, 0f, 0f, true, 0);
                manager.State.Characters.Add(character);
                manager.State.ControlledCharacterId = character.Id;
                var equipInstance = system.Add(equipment);
                int handBeforeEquip = manager.State.Cards.Hand.Count;
                Check(!system.MoveToBackpack(equipInstance, character.Id),
                    "backpack capacity zero rejects equip");
                Check(manager.State.Cards.Hand.Count == handBeforeEquip &&
                      manager.State.Cards.Backpack.Count == 0 && character.Equipped.Count == 0,
                    "failed equip does not migrate or add a tag");

                character.BackpackCapacity = 1;
                Check(system.MoveToBackpack(equipInstance, character.Id),
                    "equipment moves to backpack when capacity is available");
                Check(manager.State.Cards.Backpack.Contains(equipInstance) &&
                      character.Equipped.Contains(equipInstance) &&
                      equipInstance.OwnerCharacterId == character.Id,
                    "successful equip adds the same instance to backpack and character tags");
                Check(!system.DiscardInstance(equipInstance) &&
                      manager.State.Cards.Backpack.Contains(equipInstance),
                    "backpack equipment cannot be discarded through DiscardInstance");

                var beforeDrawing = equipment.Value;
                equipInstance.RuntimeValue = 7;
                Check(equipment.Value == beforeDrawing && equipment.Id == "check_equipment",
                    "runtime changes never mutate CardData drawing");
                Check(cardsChanged >= 8 && handChanged >= 8,
                    "card-zone and hand change events fire across mutations");

                Debug.Log($"[HandCardSystemChecks] PASSED: {_passed}, FAILED: {_failed}");
                if (_failed > 0) throw new InvalidOperationException("Hand card model checks failed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[HandCardSystemChecks] ABORTED: {exception}");
                _failed++;
            }
            finally
            {
                if (director != null) Services.Unregister<ICameraDirector>();
                if (systemObject != null) UnityEngine.Object.DestroyImmediate(systemObject);
                if (managerObject != null) UnityEngine.Object.DestroyImmediate(managerObject);
                for (int i = 0; i < createdAssets.Count; i++)
                    if (createdAssets[i] != null) UnityEngine.Object.DestroyImmediate(createdAssets[i]);
                Services.Clear();
                GameEvents.ClearAll();
            }
        }

        private static CardData CreateCard(string id, CardKind kind, List<CardData> createdAssets)
        {
            var data = ScriptableObject.CreateInstance<CardData>();
            data.Id = id;
            data.DisplayName = id;
            data.Kind = kind;
            data.Value = 10;
            createdAssets.Add(data);
            return data;
        }

        private static void Check(bool condition, string name)
        {
            if (condition)
            {
                _passed++;
                Debug.Log($"[HandCardSystemChecks] PASS: {name}");
            }
            else
            {
                _failed++;
                Debug.LogError($"[HandCardSystemChecks] FAIL: {name}");
            }
        }

        private static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException(target.GetType().Name, methodName);
            method.Invoke(target, null);
        }

        private static void SetBackingField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Static |
                                                       BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(target.GetType().Name, name);
            field.SetValue(target, value);
        }

        private sealed class RejectingResolver : ICardPlayResolver
        {
            public bool TryResolvePlay(CardInstance instance, GameState state, out string failureReason)
            {
                failureReason = "mock resolver rejection";
                return false;
            }
        }

        private sealed class MockDirector : ICameraDirector
        {
            public bool IsTransitioning { get; set; }
            public string SystemName => "MockDirector";

            /// <summary>测试用：记下最近一次被请求切到哪（断言用）。</summary>
            public GameSceneId LastRequestedScene { get; private set; } = GameSceneId.Boot;

            public void OnRegister(GameManager manager) { }
            public void OnSceneChanged(GameSceneId from, GameSceneId to) { }
            public void PlayIntro() { }
            public void PlayTransition(GameSceneId from, GameSceneId to, UnityEngine.Color maskColor, Action onDone) { }

            /// <summary>测试用：记下最近一次被请求切到哪、用什么颜色的遮罩（断言用）。</summary>
            public UnityEngine.Color LastRequestedMask { get; private set; } = UnityEngine.Color.black;

            public void RequestSwitch(GameSceneId target, UnityEngine.Color maskColor)
            {
                LastRequestedScene = target;
                LastRequestedMask = maskColor;
            }
        }
    }
}
