using System;
using System.IO;
using System.Reflection;
using Snowrail.Core;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Snowrail.EditorChecks
{
    /// <summary>专用批处理检查；空临时场景，不加载/重生成用户沙盘。</summary>
    [InitializeOnLoad]
    public static class SurvivalChecks
    {
        const string Key = "Snowrail.SurvivalChecks";
        const string Report = "../../tmp/survival-20261130/result.txt";
        static double started;
        static SurvivalChecks() { EditorApplication.update += Tick; }
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("请以专用 batchmode 检查，避免替换当前编辑场景。");
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, "Action survival checks\n");
            Snowrail.Events.EditorTools.CardCatalogEditor.RebuildCatalog();
            // Refresh type-dependent imports after adding serialized fields to existing assets.
            foreach (var path in new[] { "Assets/Resources/SurvivalRules.asset", "Assets/Resources/Expedition/RepairOpening.asset",
                "Assets/Data/Cards/ITM-opened-canned-food.asset" })
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }
        static void Check(bool ok, string label)
        {
            File.AppendAllText(Report, (ok ? "PASS " : "FAIL ") + label + "\n");
            if (!ok) throw new Exception(label);
        }
        static bool Near(float a, float b) => Mathf.Abs(a - b) < .0002f;
        static object Call(ExplorationSystem system, string method, params object[] args) =>
            typeof(ExplorationSystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(system, args);
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            try
            {
                if (started == 0) started = EditorApplication.timeSinceStartup;
                if (EditorApplication.timeSinceStartup - started > 40) throw new Exception("Runtime boot timeout");
                if (GameManager.Instance == null || Services.Survival == null) return;
                SessionState.SetBool(Key, false);
                Verify();
                SurvivalInteractionChecks.Verify(Check);
                File.AppendAllText(Report, "ALL PASS\n");
                SurvivalInteractionChecks.Capture(() => EditorApplication.Exit(0));
            }
            catch (Exception e)
            {
                SessionState.SetBool(Key, false);
                File.AppendAllText(Report, "FAIL " + e + "\n");
                EditorApplication.Exit(2);
            }
        }
        static void Verify()
        {
            var gm = GameManager.Instance;
            var service = Services.Survival;
            var player = gm.State.ControlledCharacter;
            var profile = Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            Check(service.IsReady && profile && profile.Validate(out _), "real configuration loaded by normal boot");
            gm.SetAuto(false, "survival checks");
            gm.SetTimePause(true, "reading");
            var action = new SurvivalAction(player.Id, "walk test", SurvivalActivity.Walk, SurvivalExposure.Outdoor);
            var indoor = new SurvivalAction(player.Id, "sheltered test", SurvivalActivity.Walk, SurvivalExposure.Sheltered);
            int time = gm.State.World.TotalMinutes;
            float food = player.Satiety, water = player.Hydration, temperature = player.BodyTemperature;
            var preview = service.Preview(action, 1);
            Check(Near(preview.Satiety, .25f) && Near(preview.Hydration, .35f) && Near(preview.BodyTemperature, .03f), "default one-minute costs");
            Check(Near(player.Satiety, food) && gm.State.World.TotalMinutes == time, "preview is read-only");
            int receipts = 0, characterSignals = 0, reentrant = -1;
            SurvivalSettlement receipt = default;
            Action<SurvivalSettlement> onReceipt = result => { receipts++; receipt = result; reentrant = service.AdvanceAction(action, 1); };
            Action<CharacterState> onCharacter = c => characterSignals++;
            GameEvents.SurvivalSettled += onReceipt;
            GameEvents.CharacterChanged += onCharacter;
            Check(service.AdvanceAction(action, 1) == 1, "explicit completed action advances despite automatic clock pause");
            Check(gm.State.World.TotalMinutes == time + 1 && Near(player.Satiety, food - .25f) &&
                Near(player.Hydration, water - .35f) && Near(player.BodyTemperature, temperature - .03f), "time and three actual stats settle together");
            Check(receipts == 1 && characterSignals == 1 && reentrant == 0 && Near(receipt.Loss.Hydration, .35f), "one actual receipt, one HUD notification, no reentrant double charge");
            service.AdvanceAction(action, 0); service.AdvanceAction(action, -1);
            Check(receipts == 1, "zero and negative durations do nothing");
            food = player.Satiety;
            gm.AdvanceMinutes(3);
            Check(Near(player.Satiety, food), "plain clock updates do not secretly charge survival");
            Check(service.Preview(indoor, 1).BodyTemperature == 0, "sheltered action has no outdoor cooling");

            var positive = new SurvivalModifier { sourceId = "test-rest", displayName = "振作", satietyPercent = -.25f, remainingActions = 2 };
            service.SetModifier(player.Id, positive); service.SetModifier(player.Id, positive);
            positive.satietyPercent = -1;
            Check(player.SurvivalModifiers.Count == 1 && Near(service.Preview(action, 1).Satiety, .1875f), "same source refreshes, input is copied");
            service.SetModifier(player.Id, new SurvivalModifier { sourceId = "test-fatigue", satietyPercent = .25f, remainingActions = 2 });
            Check(Near(service.Preview(action, 1).Satiety, .25f), "different source percentages add and cancel");
            service.AdvanceAction(action, 1);
            Check(player.SurvivalModifiers.Count == 2 && player.SurvivalModifiers[0].remainingActions == 1, "one completed action decrements once");
            var scene = SceneManager.CreateScene("SurvivalCheckTemporary");
            SceneManager.SetActiveScene(scene);
            Check(ReferenceEquals(service, Services.Survival) && ReferenceEquals(player, gm.State.ControlledCharacter) &&
                player.SurvivalModifiers[0].remainingActions == 1, "runtime scene switch preserves service, character and modifier duration");
            service.AdvanceAction(action, 1);
            Check(player.SurvivalModifiers.Count == 0, "modifier expires after final affected action");

            var clone = Object.Instantiate(profile);
            clone.weatherRates[3].cooling = 2;
            var weather = gm.State.World.Weather;
            gm.State.World.Weather = WeatherType.Blizzard;
            Check(Near(SurvivalCalculator.Calculate(clone, player, gm.State.World, action, 1).BodyTemperature, .06f) &&
                SurvivalCalculator.Calculate(clone, player, gm.State.World, indoor, 1).BodyTemperature == 0, "configured weather only affects outdoor action");
            gm.State.World.Weather = weather;
            clone.consumptionEnabled = false;
            Check(SurvivalCalculator.Calculate(clone, player, gm.State.World, action, 1).Satiety == 0, "configuration can disable consumption");
            clone.weatherRates[0].satiety = float.NaN;
            Check(!clone.Validate(out _), "invalid weather configuration rejected");
            Object.Destroy(clone);
            player.Satiety = .1f; player.Hydration = .1f; player.BodyTemperature = 34;
            service.AdvanceAction(action, 1);
            Check(player.Satiety == 0 && player.Hydration == 0 && player.BodyTemperature == 34 &&
                Near(receipt.Loss.Satiety, .1f) && Near(receipt.Loss.BodyTemperature, 0), "clamp actual loss, never heal below temperature floor, no health penalty");
            Check(player.Health == GameState.MaxStatValue, "no added health damage");
            GameEvents.SurvivalSettled -= onReceipt;
            GameEvents.CharacterChanged -= onCharacter;

            player.Satiety = 100; player.Hydration = 100; player.BodyTemperature = 37;
            gm.SetTimePause(false);
            var root = new GameObject("SurvivalWalkCheck");
            var graph = root.AddComponent<ExplorationGraph>(); graph.BuildDefaultGraph();
            var system = root.AddComponent<ExplorationSystem>(); system.SetGraph(graph);
            Check(system.EnterExpedition(HexCoord.Zero), "normal exploration entry");
            var board = root.AddComponent<ExpeditionBoardWalk>(); system.BindBoardWalk(board);
            time = gm.State.World.TotalMinutes;
            Check((bool)Call(system, "BeginCellStep"), "real cell-step begin");
            Call(system, "CancelCellStep");
            Call(system, "SettleCellStep", null, Vector3.zero, 1);
            Check(gm.State.World.TotalMinutes == time && player.Satiety == 100, "cancelled step costs nothing");
            Call(system, "BeginCellStep");
            Call(system, "SettleCellStep", null, Vector3.zero, 1);
            Call(system, "SettleCellStep", null, Vector3.zero, 1);
            Check(gm.State.World.TotalMinutes == time + 1 && Near(player.Satiety, 99.75f) && system.TotalMoveTimeSpentMinutes == 1,
                "actual cell arrival charged once, duplicate ignored");
            system.BindBoardWalk(null);
            system.ForceExitExpedition(); system.EnterExpedition(HexCoord.Zero);
            time = gm.State.World.TotalMinutes; food = player.Satiety;
            system.MoveToNode("snowfield");
            system.NotifyPawnArrived("snowfield"); system.NotifyPawnArrived("snowfield");
            Check(gm.State.World.TotalMinutes == time + system.MoveTimeCostMinutes &&
                Near(player.Satiety, food - .25f * system.MoveTimeCostMinutes), "legacy node arrival also charged once");
            system.ForceExitExpedition();
            Object.Destroy(root);
        }
    }
}
