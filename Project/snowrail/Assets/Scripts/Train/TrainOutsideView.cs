// =============================================================================
//  TrainOutsideView.cs — Shows the 3D train inside a UI RawImage and makes its cars clickable
//  Owner: Train.
//
//  Put on a RawImage whose texture is the target RenderTexture of _camera.
//  The camera follows the train; clicking a car opens its interior carriage
//  through Services.Interior.EnterCarriage (IDs are set on TrainFollower's cars).
// =============================================================================
using Snowrail.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.TrainVisuals
{
    [ExecuteAlways]
    [RequireComponent(typeof(RawImage))]
    public class TrainOutsideView : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private TrainFollower _train;
        [SerializeField, Tooltip("Camera position relative to the train's centre, m.")]
        private Vector3 _cameraOffset = new Vector3(0, 26f, -18f);
        [SerializeField, Tooltip("Higher = the camera catches up faster.")]
        private float _followSharpness = 3f;

        private void LateUpdate()
        {
            if (_camera == null || _train == null) return;
            Vector3 target = _train.Center + _cameraOffset;
            _camera.transform.position = Application.isPlaying
                ? Vector3.Lerp(_camera.transform.position, target, 1f - Mathf.Exp(-_followSharpness * Time.deltaTime))
                : target;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_camera == null || _train == null) return;
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position,
                    eventData.pressEventCamera, out var local)) return;

            // The image shows exactly the camera's viewport, so image UV = viewport point.
            Vector2 viewport = Rect.PointToNormalized(rect.rect, local);
            Physics.SyncTransforms(); // cars move in Update; colliders otherwise lag until the next physics step
            if (Physics.Raycast(_camera.ViewportPointToRay(viewport), out var hit, 500f) &&
                _train.TryGetCarriageId(hit.transform, out var carriageId))
                Services.Interior?.EnterCarriage(carriageId);
        }
    }
}
