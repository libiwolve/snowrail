using UnityEngine;
using Snowrail.Core;
using Snowrail.Interaction;

namespace Snowrail.UI
{
    /// <summary>
    /// 场景门禁：只有挂了 InteractWindowUI.prefab 的场景才有 Current。
    /// 不自动创建 Canvas，不做全局兜底。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractWindowHost : MonoBehaviour
    {
        public static InteractWindowHost Current { get; private set; }

        [SerializeField] private FacilityWindowView window;
        [SerializeField] private WarehouseWindowView warehouseWindow;
        [SerializeField] private StoveWindowView stoveWindow;

        private bool _isOpen;
        private PlayerInteractor _interactor;
        private bool _previousInputEnabled;
        private bool _hasCursorState;
        private bool _previousCursorVisible;
        private CursorLockMode _previousCursorLock;

        public static bool IsOpen => Current != null && Current._isOpen;

        /// <summary>
        /// 任何設施窗口關閉時通知（關閉鈕、Esc、程式呼叫 CloseCurrent 都會走到這裡）。
        /// 互動物件靠這個事件把「開窗時鎖住的玩家」放開 —— 關窗的判斷留在 host，互動物件不用自己輪詢。
        /// </summary>
        public static event System.Action Closed;

        private void Awake()
        {
            if (Current != null && Current != this)
            {
                Debug.LogError("[Facilities][UI] 场景里有多个 InteractWindowUI，只保留第一个。", this);
                enabled = false;
                return;
            }

            Current = this;
            if (window == null) window = GetComponentInChildren<FacilityWindowView>(true);
            if (warehouseWindow == null) warehouseWindow = GetComponentInChildren<WarehouseWindowView>(true);
            if (stoveWindow == null) stoveWindow = GetComponentInChildren<StoveWindowView>(true);
            if (warehouseWindow != null) warehouseWindow.gameObject.SetActive(false);
            if (stoveWindow != null) stoveWindow.gameObject.SetActive(false);
            if (window is FacilityWindowShellView shell)
            {
                shell.EnsureBound();
                shell.CloseRequested += Close;
            }
            if (window != null) window.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (window is FacilityWindowShellView shell)
                shell.CloseRequested -= Close;
            if (Current == this) Current = null;
        }

        private void Update()
        {
            if (_isOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public static bool TryOpen(string facilityId, GameObject interactor = null)
        {
            if (Current == null)
            {
                Debug.LogWarning("[Facilities][UI] 当前场景没有 InteractWindowUI，无法打开设施窗口。");
                return false;
            }
            return Current.OpenInternal(facilityId, interactor);
        }

        public static void CloseCurrent()
        {
            if (Current != null) Current.Close();
        }

        private bool OpenInternal(string facilityId, GameObject interactor)
        {
            if (_isOpen) return true;
            if (window == null)
            {
                Debug.LogError("[Facilities][UI] InteractWindowUI 没有绑定窗口视图。", this);
                return false;
            }

            var facilities = Services.Facilities;
            if (facilities == null)
            {
                Debug.LogWarning("[Facilities][UI] FacilitySystem 尚未注册，无法打开窗口。");
                return false;
            }

            FacilityState state = facilities.Find(facilityId);
            if (state == null)
            {
                Debug.LogWarning($"[Facilities][UI] 找不到设施状态「{facilityId}」。");
                return false;
            }

            if (interactor != null) _interactor = interactor.GetComponent<PlayerInteractor>();
            if (_interactor == null) _interactor = FindObjectOfType<PlayerInteractor>();
            if (_interactor != null)
            {
                _previousInputEnabled = _interactor.inputEnabled;
                _interactor.inputEnabled = false;
            }

            if (!_hasCursorState)
            {
                _previousCursorVisible = Cursor.visible;
                _previousCursorLock = Cursor.lockState;
                _hasCursorState = true;
            }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            window.gameObject.SetActive(true);
            window.Bind(state, facilities);

            if (warehouseWindow != null)
            {
                bool isWarehouse = state is WarehouseState;
                warehouseWindow.gameObject.SetActive(isWarehouse);
                if (isWarehouse) warehouseWindow.Bind(state, facilities);
            }

            if (stoveWindow != null)
            {
                bool isStove = state is StoveState;
                stoveWindow.gameObject.SetActive(isStove);
                if (isStove) stoveWindow.Bind(state, facilities);
            }

            _isOpen = true;
            return true;
        }

        private void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (window != null) window.Close();

            if (_interactor != null)
            {
                _interactor.inputEnabled = _previousInputEnabled;
                _interactor = null;
            }

            if (_hasCursorState)
            {
                Cursor.visible = _previousCursorVisible;
                Cursor.lockState = _previousCursorLock;
                _hasCursorState = false;
            }

            if (Closed != null) Closed();
        }
    }
}
