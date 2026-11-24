using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Presentation only: settled cells drive the surprise; the existing clock and stories own rules.
    public sealed class ExpeditionWayside : MonoBehaviour
    {
        sealed class Brush
        {
            public Transform root;
            public Quaternion rest;
            public Vector2 bend, velocity;
        }
        readonly List<Brush> brushes = new List<Brush>();
        ExpeditionWaysideSettings settings;
        ExpeditionBoardWalk walk;
        ExplorationSystem system;
        Transform pawn, hinge;
        Brush bearBrush;
        Func<float,float,float> ground;
        float centreZ;
        float revealTime;
        float foldTime, foldFromAngle;
        bool folding;
        public bool HasBear { get; private set; }
        public bool BearRevealed { get; private set; }
        public bool BearDismissed { get; private set; }
        public bool BearWarned { get; private set; }
        public bool BearBypassed { get; private set; }
        public Vector2Int BearCell { get; private set; }
        public int BrushCount => brushes.Count;

        public void Build(ExpeditionBoardWalk board, ExplorationSystem exploration, ExpeditionStationProfile profile,
            Func<float,float,float> groundHeight, float mapCentreZ)
        {
            walk = board; system = exploration; settings = profile.wayside;
            ground=groundHeight; centreZ=mapCentreZ;
            var start = walk.CurrentCell;
            var reachable = walk.Grid.Cells.Keys.Where(c => walk.Grid.Path(start, c, _ => true) != null)
                .OrderBy(c => c.y).ThenBy(c => c.x).ToList();
            var ordinary = reachable.Where(c => !walk.Grid.Nodes.ContainsKey(c)).ToList();
            // Interactive vegetation follows the same maintained paving as trees and walking.
            var brushCells=ordinary.Where(c=>!walk.Grid.Streets.Contains(c)).ToList();
            if (settings.winterBrush != null && brushCells.Count > 0)
                for (int i = 0; i < Mathf.Min(settings.brushCount, brushCells.Count); i++)
                {
                    var cell = brushCells[i * brushCells.Count / Mathf.Min(settings.brushCount, brushCells.Count)];
                    AddBrush(walk.Grid.Cells[cell] + new Vector3(.42f * profile.streetRadius, .01f, 0), i * 137.5f, .75f);
                }
            if (settings.bearStandee != null)
            {
                var candidates = ordinary.Where(c => !walk.Grid.Streets.Contains(c) &&
                    ExpeditionWalkGrid.Distance(c, start) >= 3).OrderBy(c => ExpeditionWalkGrid.Distance(c, settings.preferredBearCell))
                    .ThenBy(c => c.y).ThenBy(c => c.x).ToList();
                if (candidates.Count == 0) Debug.LogWarning("[探险] 没有可达的路外空格，跳过纸板熊演出。", this);
                else
                {
                    BearCell = candidates[0];
                    var position = walk.Grid.Cells[BearCell] + new Vector3(0, .02f, profile.streetRadius * .58f);
                    var bear = Instantiate(settings.bearStandee, position, Quaternion.Euler(0, settings.bearYaw, 0), transform);
                    bear.transform.localScale = Vector3.one * settings.bearScale;
                    hinge = bear.transform.Find("Hinge");
                    if (!hinge) Debug.LogWarning("[探险] 纸板熊缺少Hinge折叠轴。", bear);
                    else { HasBear = true; hinge.gameObject.SetActive(false); }
                    if (settings.winterBrush != null) bearBrush = AddBrush(position + Vector3.back * .19f, 0, 1.35f);
                }
            }
            system.CellStepSettled += OnStep;
        }
        Brush AddBrush(Vector3 position, float yaw, float scale)
        {
            position.y=ground(position.x,position.z-centreZ)+.035f;
            var go = Instantiate(settings.winterBrush, position, Quaternion.Euler(0, yaw, 0), transform);
            go.transform.localScale = Vector3.one * scale;
            var brush = new Brush { root = go.transform, rest = go.transform.localRotation };
            brushes.Add(brush); return brush;
        }
        void OnStep(Vector3 position, int minutes)
        {
            if (!isActiveAndEnabled || !HasBear) return;
            if (BearRevealed)
            {
                if (walk.CurrentCell != BearCell) DismissBear();
                return;
            }
            int distance = ExpeditionWalkGrid.Distance(walk.CurrentCell, BearCell);
            if (!BearWarned && distance == 1)
            {
                BearWarned = true;
                Say(settings.bearWarning, settings.warningVoice);
            }
            else if (BearWarned && !BearBypassed && distance >= 3)
            {
                BearBypassed = true;
                Say(settings.bearBypass, settings.bypassVoice);
            }
            if (walk.CurrentCell != BearCell) return;
            BearRevealed = true; revealTime = Time.unscaledTime;
            Say(settings.bearReveal, settings.revealVoice);
            hinge.localRotation = Quaternion.Euler(88, 0, 0); hinge.gameObject.SetActive(true);
            walk.StopAfterStep(); // A brief opportunity to inspect; the next click can move away immediately.
        }
        void Say(string text, AudioClip voice)
        {
            if (system && !string.IsNullOrWhiteSpace(text))
                system.GetComponent<ExpeditionGuidance>()?.ShowEnvironmentLine(text, voice);
        }
        // The owner of this specific encounter may call this after its result card.
        // Do not observe global InChain: unrelated stories must not dismiss this prop.
        public void DismissBear()
        {
            if (!BearRevealed || BearDismissed || folding || !hinge) return;
            folding = true;
            Say(settings.bearLeave, settings.leaveVoice);
            foldTime = Time.unscaledTime;
            foldFromAngle = Mathf.DeltaAngle(0, hinge.localEulerAngles.x);
        }
        void LateUpdate()
        {
            if (!system || !system.IsExploring) return;
            if (!pawn) pawn = FindObjectOfType<ExplorationPawnView>()?.transform;
            if (!pawn) return;
            foreach (var brush in brushes)
            {
                var delta = brush.root.position - pawn.position; delta.y = 0;
                float near = 1 - Mathf.Clamp01(delta.magnitude / settings.touchRadius);
                var target = new Vector2(delta.z, -delta.x).normalized * (near * settings.bendDegrees);
                // The bush gives a readable warning one cell away, before the standee unfolds.
                if (brush == bearBrush && !BearRevealed && ExpeditionWalkGrid.Distance(walk.CurrentCell, BearCell) <= 1)
                    target += new Vector2(Mathf.Sin(Time.time * 19), Mathf.Cos(Time.time * 14)) * 6;
                brush.bend = Vector2.SmoothDamp(brush.bend, target, ref brush.velocity, .11f);
                brush.root.localRotation = brush.rest * Quaternion.Euler(brush.bend.x, 0, brush.bend.y);
            }
            if (BearRevealed && !BearDismissed && hinge)
            {
                if (folding)
                {
                    float t = Mathf.Clamp01((Time.unscaledTime - foldTime) / Mathf.Max(.1f, settings.foldSeconds));
                    hinge.localRotation = Quaternion.Euler(Mathf.Lerp(foldFromAngle, 88, Mathf.SmoothStep(0, 1, t)), 0, 0);
                    if (t >= 1)
                    {
                        hinge.gameObject.SetActive(false);
                        BearDismissed = true; folding = false;
                    }
                }
                else
                {
                    float t = Mathf.Clamp01((Time.unscaledTime - revealTime) / Mathf.Max(.1f, settings.unfoldSeconds));
                    float angle = 88 * Mathf.Pow(1 - t, 3) - Mathf.Sin(t * Mathf.PI * 2) * 8 * (1 - t);
                    hinge.localRotation = Quaternion.Euler(angle, 0, 0);
                }
            }
        }
        void OnDestroy() { if (system) system.CellStepSettled -= OnStep; }
    }
}
