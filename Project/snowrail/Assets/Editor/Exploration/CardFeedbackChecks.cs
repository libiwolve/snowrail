using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.EditorChecks
{
    [InitializeOnLoad]
    public static class CardFeedbackChecks
    {
        const string Key = "Snowrail.CardFeedbackChecks";
        const string Folder = "../../tmp/card-audio-audit-20261130/";
        static HandCardModelPresenter presenter;
        static HandCardView view;
        static HandCardHud hud;
        static PointerEventData right;
        static Transform model;
        static Quaternion front;
        static double next;
        static int phase, clicks;
        static CardFeedbackChecks() { EditorApplication.update += Tick; }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch editor.");
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "feedback-checks.txt", "Card feedback checks\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool ok, string label)
        {
            File.AppendAllText(Folder + "feedback-checks.txt", (ok ? "PASS " : "FAIL ") + label + "\n");
            if (!ok) throw new Exception(label);
        }

        static void Call(string method, params object[] args) => typeof(HandCardHud)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, args);

        static void Setup()
        {
            var mapping = new[] {
                "ITM-water:Water", "ITM-water-bottle:Water", "ITM-pocket-heater:Heater",
                "ITM-duty-bag:Bag", "ITM-enamel-cup:Cup", "ITM-firewood:Firewood",
                "ITM-opening-wrench:Wrench", "ITM-fuel:Fuel", "ITM-hunting-rifle:Rifle",
                "ITM-lantern:Lantern", "ITM-toolkit:Kit", "ITM-medkit:Kit",
                "ITM-antibiotics:Medicine", "ITM-rope:Rope" };
            foreach (var entry in mapping)
            {
                var parts = entry.Split(':');
                string path = AssetDatabase.FindAssets(parts[0] + " t:CardData")
                    .Select(AssetDatabase.GUIDToAssetPath).Single(p => Path.GetFileNameWithoutExtension(p) == parts[0]);
                var card = AssetDatabase.LoadAssetAtPath<CardData>(path);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/CardMaterials/Item" + parts[1] + ".wav");
                Check(clip && clip.length > .25f && clip.length <= .66f && card.OnClick == clip && card.OnCollect == clip,
                    parts[0] + " imports and uses short dedicated sound for click/collect");
            }
            Check(Resources.Load<AudioClip>("Audio/Cards/cardSlide5"), "flip paper sound exists");
            var canvas = new GameObject("Card test canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var host = new GameObject("Card test HUD", typeof(RectTransform));
            host.transform.SetParent(canvas.transform, false);
            host.SetActive(false);
            hud = host.AddComponent<HandCardHud>();
            // Match the scene's active drag layer; the test HUD itself stays inactive to avoid inventory rebinding.
            typeof(HandCardHud).GetField("_dragLayer", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(hud, (RectTransform)canvas.transform);
            presenter = (HandCardModelPresenter)typeof(HandCardHud).GetField("_modelPresenter",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            presenter.EnsureStage((RectTransform)canvas.transform);
            var go = new GameObject("Card test proxy", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            view = go.AddComponent<HandCardView>();
            var data = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/ITM-pocket-heater.asset");
            view.Configure(new CardInstance(data, CardZone.Hand, "feedback-check", false, 0, 1), Color.clear);
            view.Rect.sizeDelta = new Vector2(224, 300);
            Call("SubscribeToView", view);
            view.PointerClicked += (_, __) => clicks++;
            presenter.Spawn(view);
            model = presenter.Stage.StageRoot.Find("Model_" + view.Card.Id);
            Check(model != null, "real heater card prefab spawned");
            front = model.localRotation;
            var es = UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (!es) es = new GameObject("Card test event system").AddComponent<UnityEngine.EventSystems.EventSystem>();
            right = new PointerEventData(es) { button = PointerEventData.InputButton.Right };
            Time.timeScale = 0;
            Canvas.ForceUpdateCanvases();
            presenter.PlaceAll(_ => 0);
            Capture("card-front.png");
            view.OnPointerClick(right);
            view.OnBeginDrag(right);
            Check(!view.IsDragging && clicks == 0 && !view.Card.IsFaceDown && view.Card.Zone == CardZone.Hand,
                "right click/drag never uses, discards or logically turns down the heater");
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            try
            {
                if (phase == 0) { Setup(); phase = 1; next = EditorApplication.timeSinceStartup + .5; return; }
                presenter.PlaceAll(_ => 0);
                if (EditorApplication.timeSinceStartup < next) return;
                if (phase == 1)
                {
                    Check(Quaternion.Angle(front, model.localRotation) > 179f, "flip reaches back while world time is paused");
                    Capture("card-back.png");
                    view.OnPointerClick(right);
                    phase = 2; next = EditorApplication.timeSinceStartup + .5;
                }
                else if (phase == 2)
                {
                    Check(Quaternion.Angle(front, model.localRotation) < .1f, "second right click returns to front");
                    view.OnPointerClick(right);
                    phase = 3; next = EditorApplication.timeSinceStartup + .5;
                }
                else
                {
                    var left = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
                    view.OnBeginDrag(left);
                    Check(view.IsDragging && Quaternion.Angle(front, model.localRotation) < .1f,
                        "left drag still works and restores front immediately");
                    Check(!view.Card.IsFaceDown && view.Card.Zone == CardZone.Hand && clicks == 0,
                        "flipping preserves logical card state and avoids left-click action");
                    File.AppendAllText(Folder + "feedback-checks.txt", "ALL PASS\n");
                    SessionState.SetBool(Key, false);
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception e)
            {
                File.AppendAllText(Folder + "feedback-checks.txt", "FAIL " + e + "\n");
                SessionState.SetBool(Key, false);
                Debug.LogException(e);
                EditorApplication.Exit(2);
            }
        }

        static void Capture(string name)
        {
            presenter.Stage.Cam.Render();
            var target = presenter.Stage.Target;
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Folder + name, image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
        }
    }
}
