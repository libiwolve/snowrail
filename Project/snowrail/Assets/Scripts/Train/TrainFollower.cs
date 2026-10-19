// =============================================================================
//  TrainFollower.cs — Moves a chain of cars along a track spline.
//  Owner: Train.
//
//  Each car is placed between two points on the spline (its front and back end),
//  so long cars bend correctly around curves. Runs in edit mode too, so the
//  cars snap onto the track while you edit the spline.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.Splines;

namespace Snowrail.Train
{
    [ExecuteAlways]
    public class TrainFollower : MonoBehaviour
    {
        [Serializable]
        public struct Car
        {
            public Transform transform;
            [Tooltip("Car length in metres, coupler to coupler.")]
            public float length;
        }

        [SerializeField] private SplineContainer _track;
        [SerializeField] private Car[] _cars = Array.Empty<Car>();
        [SerializeField, Tooltip("m/s; only applied in Play mode.")] private float _speed = 4f;
        [SerializeField, Tooltip("Space between cars, m.")] private float _gap = 0.8f;
        [SerializeField, Tooltip("Distance of the locomotive's front along the track, m.")] private float _headDistance;

        private void Update()
        {
            if (_track == null) return;
            if (Application.isPlaying) _headDistance += _speed * Time.deltaTime;

            float trackLength = _track.CalculateLength();
            if (trackLength <= 0f) return;

            float d = _headDistance;
            foreach (var car in _cars)
            {
                if (car.transform == null) continue;
                Vector3 front = Evaluate(d, trackLength);
                Vector3 back = Evaluate(d - car.length, trackLength);
                car.transform.SetPositionAndRotation((front + back) * 0.5f,
                    Quaternion.LookRotation(front - back, Vector3.up));
                d -= car.length + _gap;
            }
        }

        private Vector3 Evaluate(float distance, float trackLength) =>
            _track.EvaluatePosition(Mathf.Repeat(distance, trackLength) / trackLength);
    }
}
