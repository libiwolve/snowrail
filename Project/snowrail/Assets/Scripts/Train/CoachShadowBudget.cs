using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>Keep nearby lamp shadows without rendering every carriage's point-light cubemap.</summary>
    public sealed class CoachShadowBudget : MonoBehaviour
    {
        readonly List<Light> lamps = new List<Light>();
        readonly List<LightShadows> authored = new List<LightShadows>();
        readonly List<int> selected = new List<int>();
        Camera view;
        int limit;
        float nextUpdate;

        public void Configure(Camera camera, Transform[] cars, int shadowLimit)
        {
            Restore();
            lamps.Clear(); authored.Clear(); selected.Clear();
            view = camera;
            limit = Mathf.Max(0, shadowLimit);
            foreach (var car in cars)
                foreach (var lamp in car.GetComponentsInChildren<Light>(true))
                    if (lamp.type == LightType.Point && lamp.shadows != LightShadows.None)
                    { lamps.Add(lamp); authored.Add(lamp.shadows); }
            nextUpdate = 0;
        }

        void LateUpdate()
        {
            if (!view || Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + .2f;
            selected.Clear();
            for (int slot = 0; slot < limit; slot++)
            {
                int best = -1; float nearest = float.PositiveInfinity;
                for (int i = 0; i < lamps.Count; i++)
                {
                    var lamp = lamps[i];
                    if (!lamp || !lamp.isActiveAndEnabled || selected.Contains(i)) continue;
                    float distance = (lamp.transform.position - view.transform.position).sqrMagnitude;
                    // Retain the current lamp around the handover boundary to avoid flicker.
                    if (lamp.shadows != LightShadows.None) distance *= .8f;
                    if (distance < nearest) { best = i; nearest = distance; }
                }
                if (best < 0) break;
                selected.Add(best);
            }
            for (int i = 0; i < lamps.Count; i++)
                if (lamps[i]) lamps[i].shadows = selected.Contains(i) ? authored[i] : LightShadows.None;
        }

        void Restore()
        {
            for (int i = 0; i < lamps.Count; i++)
                if (lamps[i]) lamps[i].shadows = authored[i];
        }
        void OnDisable() => Restore();
        void OnEnable() => nextUpdate = 0;
    }
}
