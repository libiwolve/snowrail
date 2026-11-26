using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowrail.Train
{
    /// <summary>用玩家视线控制本节车局部后处理的焦距。相机位姿仍由玩家系统控制。</summary>
    [DefaultExecutionOrder(110), DisallowMultipleComponent]
    [RequireComponent(typeof(Volume), typeof(BoxCollider))]
    public sealed class CoachInteriorLens : MonoBehaviour
    {
        [Tooltip("第一人称相机的最近/最远对焦距离，单位为沙盘世界米。")]
        [SerializeField] private Vector2 focusRange = new Vector2(.32f, 3.5f);
        [Tooltip("视线转向新物体后，焦点跟随的时间常数（秒）。")]
        [Min(.01f), SerializeField] private float responseSeconds = .16f;
        [Tooltip("灯罩、杯子、手记等无行走碰撞体的小物。视线碰到时也能对焦。")]
        [SerializeField] private Renderer[] focusSubjects = System.Array.Empty<Renderer>();

        private Camera view;
        private Volume volume;
        private BoxCollider region;
        private DepthOfField depth;
        private float restingFocus;
        private VolumeProfile ownedProfile;
        private bool focused;

        public static void BindCamera(Camera camera, Transform[] cars)
        {
            int mask = 0;
            foreach (Transform car in cars)
            {
                if (!car) continue;
                foreach (var lens in car.GetComponentsInChildren<CoachInteriorLens>())
                    if (lens.isActiveAndEnabled && lens.Bind(camera)) mask |= 1 << lens.gameObject.layer;
            }
            if (mask == 0) return;
            var data = camera.GetUniversalAdditionalCameraData();
            data.volumeLayerMask |= mask;
            data.renderPostProcessing = true;
        }

        private bool Bind(Camera camera)
        {
            volume = GetComponent<Volume>();
            region = GetComponent<BoxCollider>();
            if (!volume.sharedProfile || !volume.sharedProfile.TryGet<DepthOfField>(out var authoredDepth) ||
                volume.isGlobal || !region.isTrigger)
            {
                Debug.LogError("车内镜头需要带景深的局部 Volume 和触发范围。", this);
                return false;
            }
            if (!volume.HasInstantiatedProfile()) ownedProfile = volume.profile;
            volume.profile.TryGet(out depth);
            restingFocus = authoredDepth.focusDistance.value;
            view = camera;
            focused = false;
            return true;
        }

        private void LateUpdate()
        {
            if (!view || !depth || !depth.active || !view.isActiveAndEnabled || !volume.enabled || volume.weight <= 0f)
            {
                focused = false;
                return;
            }
            Vector3 eye = view.transform.position;
            float blend = volume.blendDistance;
            if ((region.ClosestPoint(eye) - eye).sqrMagnitude > blend * blend)
            {
                focused = false;
                return;
            }

            float near = Mathf.Max(.1f, focusRange.x), far = Mathf.Max(near, focusRange.y);
            // Looking through an open gangway has no surface to focus on. Return
            // to the authored cabin distance, as the intro returns to its table.
            Ray gaze = new Ray(eye, view.transform.forward);
            float distance = Physics.Raycast(gaze, out var hit, far, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? hit.distance : float.PositiveInfinity;
            foreach (var subject in focusSubjects)
            {
                if (!subject || !subject.enabled || !subject.gameObject.activeInHierarchy) continue;
                // Test the mesh's oriented bounds. These little objects should be
                // focusable without adding gameplay colliders to a cup or a flame.
                Matrix4x4 local = subject.worldToLocalMatrix;
                Vector3 direction = local.MultiplyVector(gaze.direction);
                Ray localRay = new Ray(local.MultiplyPoint3x4(eye), direction);
                if (!subject.localBounds.IntersectRay(localRay, out float entry)) continue;
                float worldDistance = entry / Mathf.Max(.00001f, direction.magnitude);
                if (worldDistance > view.nearClipPlane && worldDistance < distance && worldDistance <= far)
                    distance = worldDistance;
            }
            if (float.IsPositiveInfinity(distance)) distance = restingFocus;
            float target = Mathf.Clamp(distance, near, far);
            float t = focused ? 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(.01f, responseSeconds)) : 1f;
            depth.focusDistance.value = Mathf.Lerp(depth.focusDistance.value, target, t);
            focused = true;
        }

        private void OnDestroy()
        {
            if (!ownedProfile) return;
            if (volume && volume.HasInstantiatedProfile() && volume.profile == ownedProfile) volume.profile = null;
            foreach (var component in ownedProfile.components) CoreUtils.Destroy(component);
            CoreUtils.Destroy(ownedProfile);
        }
    }
}
