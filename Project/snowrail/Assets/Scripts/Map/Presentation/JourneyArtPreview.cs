using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    public enum JourneyArtView { Ground, Map, Overview }

    /// <summary>Moves only the art-review camera/focus. No railway or train gameplay is implemented here.</summary>
    public sealed class JourneyArtPreview : MonoBehaviour
    {
        public JourneyArtProfile profile;
        public Camera observer;
        public Transform detailFocus;
        public MapStreamController streaming;
        public bool paused;
        public JourneyArtView view = JourneyArtView.Map;
        [Range(12, 160)] public float mapZoom = 42;
        [Range(1, 8)] public float previewMultiplier = 1;
        [SerializeField] Vector3[] points;
        [SerializeField] float[] distances;
        public float Distance { get; private set; }
        public float Length => distances == null || distances.Length == 0 ? 0 : distances[distances.Length - 1];
        public float NominalSeconds => profile ? Length / profile.surveySpeed : 0;
        public bool Finished => Distance >= Length;

        public void Configure(Vector3[] path)
        {
            if (path == null || path.Length < 2) throw new ArgumentException("Preview path needs two points");
            points = (Vector3[])path.Clone();
            distances = new float[points.Length];
            for (int i = 1; i < points.Length; i++) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            Seek(0);
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (!profile || !observer || !detailFocus || Length <= 0)
            {
                Debug.LogError("长途美术预览配置不完整，请重新打开已生成的预览场景。", this);
                enabled = false;
            }
        }

        void Update()
        {
            if (!paused) Distance = Mathf.Min(Length, Distance + profile.surveySpeed * previewMultiplier * Time.deltaTime);
            ApplyView();
        }

        public void Seek(float normalized)
        {
            Distance = Mathf.Clamp01(normalized) * Length;
            if (profile && observer && detailFocus) ApplyView();
        }

        public Vector3 Sample(float distance)
        {
            if (Length <= 0) return Vector3.zero;
            distance = Mathf.Clamp(distance, 0, Length);
            int index = Array.BinarySearch(distances, distance);
            if (index >= 0) return points[index];
            index = Mathf.Clamp(~index, 1, points.Length - 1);
            float t = (distance - distances[index - 1]) / Mathf.Max(.0001f, distances[index] - distances[index - 1]);
            return Vector3.Lerp(points[index - 1], points[index], t);
        }

        public void ApplyView()
        {
            var position = Sample(Distance);
            detailFocus.position = position;
            observer.farClipPlane = 6000;
            if (view == JourneyArtView.Overview)
            {
                observer.orthographic = true;
                observer.orthographicSize = profile.worldSize.x * .42f;
                var center = new Vector3(profile.worldSize.x * .5f, 0, 0);
                observer.transform.position = center + new Vector3(0, 2200, -1000);
                observer.transform.LookAt(center);
            }
            else if (view == JourneyArtView.Map)
            {
                observer.orthographic = true;
                observer.orthographicSize = mapZoom;
                observer.transform.position = position + new Vector3(0, 85, -65);
                observer.transform.LookAt(position);
            }
            else
            {
                observer.orthographic = false;
                observer.fieldOfView = 60;
                Vector3 forward = Sample(Mathf.Min(Length, Distance + 12)) - Sample(Mathf.Max(0, Distance - 12));
                if (forward.sqrMagnitude < .001f) forward = Vector3.right;
                observer.transform.position = position + Vector3.up * 3.2f;
                observer.transform.LookAt(observer.transform.position + forward.normalized * 30);
            }
        }
    }
}
