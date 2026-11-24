using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Snowrail.Intro
{
    /// <summary>
    /// 让开场封面的一块板**单独**选择是否参与景深。
    /// <para>
    /// 原理：URP 的 DOF 是用深度图做的后处理，属于整台相机。想让某块板"不糊"，
    /// 唯一干净的办法是让它**绕过后处理**——把它挪到专用层 <see cref="SharpLayer"/>，
    /// 由一台关掉后处理的叠层相机（Overlay）单独绘制；主相机排除该层。
    /// 这样板子仍然待在 3D 世界里（有视差、有遮挡关系），但永远清晰。
    /// </para>
    /// <para>参与景深时，板子留在原层、走主相机的 AlphaClip 材质，被 DOF 正常虚化。</para>
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/封面景深开关 (IntroCoverDofControl)")]
    public sealed class IntroCoverDofControl : MonoBehaviour
    {
        /// <summary>不参与景深的板子待在这一层（Unity 用户层最后一个，默认没人用）。</summary>
        public const int SharpLayer = 31;

        private const string OverlayCameraName = "[CoverSharpCamera]";

        [Tooltip("勾上 = 跟着场景一起被景深虚化；取消 = 永远清晰（绕过后处理）。改动在 Play 时生效。")]
        [SerializeField] private bool _participateInDof = true;

        [Tooltip("不参与景深时，同时关掉这块板的碰撞体——否则鼠标悬停仍会把焦点拉到板面，景深就白关了。")]
        [SerializeField] private bool _disableColliderWhenSharp = true;

        [SerializeField] private int _homeLayer;
        [SerializeField] private bool _homeLayerCaptured;

        private Collider[] _colliders;
        private bool[] _colliderWasEnabled;

        private static readonly List<IntroCoverDofControl> Active = new List<IntroCoverDofControl>();
        private static Camera _overlayCamera;
        private static Camera _baseCamera;
        private static int _baseMaskBeforeExclude = -1;

        public bool ParticipateInDof => _participateInDof;

        public void SetParticipateInDof(bool participate)
        {
            _participateInDof = participate;
            Apply();
        }

        private void Awake()
        {
            if (!_homeLayerCaptured)
            {
                _homeLayer = gameObject.layer;
                _homeLayerCaptured = true;
            }
            Apply();
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            RefreshCameras();
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            RefreshCameras();
        }

        private void Apply()
        {
            if (!_homeLayerCaptured)
            {
                _homeLayer = gameObject.layer;
                _homeLayerCaptured = true;
            }

            int target = _participateInDof ? _homeLayer : SharpLayer;
            if (gameObject.layer != target) gameObject.layer = target;

            ApplyColliders();
            RefreshCameras();
        }

        /// <summary>
        /// 不参与景深时把碰撞体关掉：<see cref="CameraFocusDriver"/> 用射线取鼠标处的深度，
        /// 碰撞体还在的话鼠标停在板面上仍会把焦点拉到板子，等于绕过后处理也白搭。
        /// 关掉后射线自然穿到板子后面的墙上，深度是真实的场景深度。
        /// </summary>
        private void ApplyColliders()
        {
            if (!_disableColliderWhenSharp) return;

            if (_colliders == null)
            {
                _colliders = GetComponentsInChildren<Collider>(true);
                _colliderWasEnabled = new bool[_colliders.Length];
                for (int i = 0; i < _colliders.Length; i++)
                    _colliderWasEnabled[i] = _colliders[i] != null && _colliders[i].enabled;
            }

            for (int i = 0; i < _colliders.Length; i++)
            {
                var col = _colliders[i];
                if (col == null) continue;

                bool want = _participateInDof ? _colliderWasEnabled[i] : false;
                if (col.enabled != want) col.enabled = want;
            }
        }

        /// <summary>有任何一块板要"不参与景深"就启用叠层相机，否则全部还原。</summary>
        private static void RefreshCameras()
        {
            bool anySharp = false;
            for (int i = 0; i < Active.Count; i++)
            {
                if (Active[i] != null && !Active[i]._participateInDof) { anySharp = true; break; }
            }

            if (anySharp) EnableOverlay();
            else DisableOverlay();
        }

        private static void EnableOverlay()
        {
            if (_baseCamera == null) _baseCamera = Camera.main;
            if (_baseCamera == null) return;

            if (_overlayCamera == null)
            {
                var existing = _baseCamera.transform.Find(OverlayCameraName);
                if (existing != null) _overlayCamera = existing.GetComponent<Camera>();
            }

            if (_overlayCamera == null)
            {
                var go = new GameObject(OverlayCameraName, typeof(Camera));
                go.transform.SetParent(_baseCamera.transform, false);

                var cam = go.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Nothing;      // Overlay 不清屏
                cam.cullingMask = 1 << SharpLayer;
                cam.depth = _baseCamera.depth + 1;
                cam.fieldOfView = _baseCamera.fieldOfView;
                cam.nearClipPlane = _baseCamera.nearClipPlane;
                cam.farClipPlane = _baseCamera.farClipPlane;
                cam.useOcclusionCulling = false;
                cam.allowHDR = _baseCamera.allowHDR;
                cam.allowMSAA = _baseCamera.allowMSAA;

                var data = cam.GetUniversalAdditionalCameraData();
                data.renderType = CameraRenderType.Overlay;
                data.renderPostProcessing = false;              // ← 关键：不走 DOF
                data.renderShadows = false;
                data.requiresDepthOption = CameraOverrideOption.Off;
                data.requiresColorOption = CameraOverrideOption.Off;

                _overlayCamera = cam;
            }

            _overlayCamera.enabled = true;

            var baseData = _baseCamera.GetUniversalAdditionalCameraData();
            if (baseData.cameraStack == null) return;
            if (!baseData.cameraStack.Contains(_overlayCamera))
                baseData.cameraStack.Add(_overlayCamera);

            // 主相机排除该层，否则会画两遍
            if (_baseMaskBeforeExclude < 0) _baseMaskBeforeExclude = _baseCamera.cullingMask;
            _baseCamera.cullingMask = _baseMaskBeforeExclude & ~(1 << SharpLayer);
        }

        private static void DisableOverlay()
        {
            if (_overlayCamera != null) _overlayCamera.enabled = false;

            if (_baseCamera != null && _baseMaskBeforeExclude >= 0)
            {
                _baseCamera.cullingMask = _baseMaskBeforeExclude;
                _baseMaskBeforeExclude = -1;
            }
        }
    }
}
