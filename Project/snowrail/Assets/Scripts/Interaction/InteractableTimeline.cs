// =============================================================================
//  InteractableTimeline.cs —— 【對著桌子按 E → 播一條 Timeline】
//  歸屬：Scripts/Interaction/     掛在哪：車廂裡那個可互動的物件（桌子、抽屜、儀表）
//
//  它只做四件事（演出內容完全由 Timeline 決定，本腳本不看內容）：
//    ① 把「按 E」接到一條 PlayableDirector（＝一條 .playable）上。
//    ② 演出期間**鎖住玩家輸入** —— 不然你會一邊看抽屜打開、一邊用 WASD 走開。
//    ③ 演出結束解鎖，並把輸入狀態**還原成進場前的樣子**（不是硬設成 true）。
//    ④ 可選：播完把被動到的物件還原到演出前（抽屜要留著打開就別勾）。
//
//  ---------------------------------------------------------------------------
//  ★ 為什麼這支在「會動的列車」上不會壞
//
//    Timeline 只動**車廂的子物體**（桌、杯、抽屜）—— 那是局部座標，車開到哪都對。
//    玩家**不是**車廂子物體（他留在世界座標，由 `PlayerPlatformRider` 每幀補平台位移），
//    所以本腳本**絕不動玩家的 transform**，只關它的 input。
//
//    這是一條紀律：一動玩家的世界座標，列車開走時玩家就會被釘在原地
//    （Timeline 每幀把他寫回同一個世界座標，而車已經跑掉了）。
//    要動身體，只能動玩家底下的手臂／身體節點，不能動根。
//
//  ★ 還原用**局部座標**快照，不是世界座標
//
//    世界座標快照在列車移動後會把物件拉回「舊的世界位置」—— 物件會直接飛出車廂。
//    車廂子物體只認 localPosition / localRotation / localScale，這三個才是它「相對於車」的樣子。
//
//  ★ 起播一律走 Restart()（Stop → time=0 → Evaluate → Play）
//
//    `PlayableDirector.Play()` 是**續播**：只要這條 Timeline 播過一次，時間就停在片尾，
//    再按 E 等於「從結尾播」—— Console 有 log、時間也在走，就是**沒有任何動作**。
//    同一個坑見 `Scripts/Intro/MapIntroDirector.cs:222-249`（2026-10-13 實測）。
//
//  ★ 一條 Timeline 一個 director
//
//    綁定（哪條軌道對哪個物件）是存在**場景的 PlayableDirector** 上的，不在 .playable 裡。
//    所以不要想「一個 director 換 playableAsset 演很多段」—— 換完綁定就空了。
//    要做三段互動，就在車廂裡放三個物件、各掛一個 director。
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Snowrail.CameraSystem;
using Snowrail.Player;

namespace Snowrail.Interaction
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/互動/互動觸發 Timeline (InteractableTimeline)")]
    public class InteractableTimeline : InteractableBase
    {
        // ---------------------------------------------------------------------
        //  演出
        // ---------------------------------------------------------------------
        [Header("演出")]
        [Tooltip("要播的 PlayableDirector（＝一條 .playable）。\n"
                 + "留空 = 自動找本物件上的 PlayableDirector。\n"
                 + "★ 一條 Timeline 配一個 director，不要共用。")]
        [SerializeField] private PlayableDirector _director;

        [Tooltip("演出中再按 E 不理它（避免連按把時間軸一直重播）。")]
        [SerializeField] private bool _blockWhilePlaying = true;

        [Tooltip("勾 = 只能演一次，之後提示變「已看過」。不勾 = 每次按都重播（除錯時好用）。")]
        [SerializeField] private bool _playOnce = false;

        [Tooltip("演出結束後，隔多久才能再互動（秒）。防手殘連按同一個鍵。")]
        [Range(0f, 2f)]
        [SerializeField] private float _cooldownSeconds = 0.25f;

        // ---------------------------------------------------------------------
        //  玩家
        // ---------------------------------------------------------------------
        [Header("演出期間")]
        [Tooltip("勾 = 演出期間關掉 WASD 與視角（玩家站著看）。\n"
                 + "不勾 = 玩家可以邊走邊看（適合「只是動一下杯子」這種小演出）。")]
        [SerializeField] private bool _lockPlayerInput = true;

        [Tooltip("勾 = 演出期間也關掉互動射線（提示字會消失，防止演出中被另一個物件搶走按鍵）。")]
        [SerializeField] private bool _lockInteractor = true;

        // ---------------------------------------------------------------------
        //  運鏡
        // ---------------------------------------------------------------------
        [Header("運鏡（可留空 = 不接管相機）")]
        [Tooltip("演出期間讓相機貼在這顆節點上（通常是 prefab 裡的 CabinShake/ShotCamera）。\n"
                 + "留空 = 不接管相機，只播動畫、玩家留在第一人稱。\n"
                 + "★ 一定要填「空節點」，不要填真的 Camera —— Camera 由 CameraModeSwitcher 搬，填了會被它蓋。")]
        [SerializeField] private Transform _cameraAnchor;

        [Tooltip("演出結束後，相機回到玩家第一人稱（正常都該勾）。")]
        [SerializeField] private bool _restoreCameraOnFinish = true;

        [Header("運鏡起始位置（解決「相機跑到車外」）")]
        [Tooltip("clip 驅動的那顆節點（通常是 CabinShake）。留空 = 用 Camera Anchor 的父節點。\n"
                 + "★ 動畫曲線寫的是它的 local 值，所以它的父節點就是「整段動畫的原點」。")]
        [SerializeField] private Transform _cameraRig;

        [Tooltip("你希望「演出第 0 幀」時相機在哪裡（例如門前、人眼高度的一個空節點）。\n"
                 + "填了並勾下面的自動對位，播放時會把整條路徑平移/旋轉，讓相機從這裡開始。")]
        [SerializeField] private Transform _cameraAlignTo;

        [Tooltip("勾 = 每次播放前自動把整條運鏡路徑對到 Camera Align To（座標 + 水平朝向）。\n"
                 + "不勾 = 用你在 prefab 裡手動調好的 CabinShakeOffset。")]
        [SerializeField] private bool _alignCameraOnPlay;

        [Tooltip("自動對位時要不要一起轉水平方向（Y 軸）。")]
        [SerializeField] private bool _alignYawToo = true;

        [Header("平走修正（沙盤的列車會隨坡度俯仰）")]
        [Tooltip("★ 沙盤的列車會跟著軌道坡度『點頭』（TrainConvoy.followSlope），"
                 + "所以 clip 裡明明平走的位移，在世界座標看起來會往斜上方。\n"
                 + "勾起來 = 演出期間把運鏡換算到『只有水平朝向』的基底，走路就真的平。\n"
                 + "prefab 裡拉進度條看不出這個問題（那時列車是平的），只有 Play 沙盤才看得到。")]
        [SerializeField] private bool _levelCameraToWorld;   // 預設關：先量測再決定要不要開

        CameraModeSwitcher _cameraOwned;
        float _nextCamLog;

        // ---------------------------------------------------------------------
        //  結束後
        // ---------------------------------------------------------------------
        [Header("結束後")]
        [Tooltip("勾 = 播完把被 Timeline 動過的物件**還原**到演出前的姿勢。\n"
                 + "★ 抽屜／蓋子這種「要留著打開」的別勾；鏡頭搖一下、杯子晃一下這種就勾。")]
        [SerializeField] private bool _restoreOnFinish = false;

        [Tooltip("額外要還原的物件（綁定自動收集不到時才需要填）。\n"
                 + "留空 = 只還原這條 Timeline 上有綁定的那些物件。")]
        [SerializeField] private Transform[] _extraRestoreTargets = new Transform[0];

        // ---------------------------------------------------------------------
        //  提示
        // ---------------------------------------------------------------------
        [Header("提示")]
        [Tooltip("平常看向它時顯示的字。")]
        [SerializeField] private string _prompt = "按 E 查看";

        [Tooltip("演出中顯示的字（玩家通常看不到，因為射線關了）。")]
        [SerializeField] private string _promptPlaying = "演出中…";

        [Tooltip("只能演一次、且演過之後顯示的字。")]
        [SerializeField] private string _promptUsed = "已看過";

        // ---------------------------------------------------------------------
        //  運行態
        // ---------------------------------------------------------------------
        private bool _playing;
        private bool _used;
        private bool _suppressStopped;
        private float _readyAt;
        private int _playFrame;

        private PlayerFirstPerson _fp;
        private PlayerInteractor _interactor;
        private bool _hadFpInput = true;
        private bool _hadInteractorInput = true;
        private bool _locked;

        private readonly List<Transform> _restoreTargets = new List<Transform>();
        private readonly List<Vector3> _snapLocalPos = new List<Vector3>();
        private readonly List<Quaternion> _snapLocalRot = new List<Quaternion>();
        private readonly List<Vector3> _snapLocalScale = new List<Vector3>();

        // ---------------------------------------------------------------------
        //  對外
        // ---------------------------------------------------------------------
        /// <summary>這條演出正在播。</summary>
        public bool IsPlaying { get { return _playing; } }

        /// <summary>這條演出已經演過（配合「只能一次」）。</summary>
        public bool HasPlayed { get { return _used; } }

        /// <summary>給編輯器檢查工具用（唯讀）。</summary>
        public PlayableDirector Director { get { return _director; } }
        public bool RestoreOnFinish { get { return _restoreOnFinish; } }

        /// <summary>演出播完時通知（UI／音效／存檔可以接這裡）。</summary>
        public event Action<InteractableTimeline> finished;

        // ---------------------------------------------------------------------
        //  生命週期
        // ---------------------------------------------------------------------
        protected override string DefaultMassage
        {
            get { return _playOnce && _used ? _promptUsed : _prompt; }
        }

        private void Awake()
        {
            if (_director == null) _director = GetComponent<PlayableDirector>();
        }

        private void OnEnable()
        {
            if (_director == null) _director = GetComponent<PlayableDirector>();
            if (_director != null) _director.stopped += OnDirectorStopped;
        }

        private void OnDisable()
        {
            UnlockTimelinePlayer();     // 安全網：這個 OnDisable 會蓋掉基底訊息，自己補一次
            if (_director != null) _director.stopped -= OnDirectorStopped;

            // 演出中途被停用（換場景／物件被關）⇒ 至少把玩家放開，別把人鎖死
            if (_playing)
            {
                _playing = false;
                EndCameraOverride();
                UnlockTimelinePlayer();
            }
        }

        // ---------------------------------------------------------------------
        //  互動介面
        // ---------------------------------------------------------------------
        /// <summary>
        /// 沒有 director（例如五節車共用 prefab，只有 Car_0 放了演出）時**不顯示提示**，
        /// 避免其他車的門出現「按 E 開門」卻什麼都不會發生。
        /// </summary>
        public override bool IsNotShowOutline()
        {
            if (notShowOutline) return true;
            return _director == null;
        }

        public override string IsHasCondition()
        {
            if (_director == null) return "沒有接 Timeline";
            if (_director.playableAsset == null) return "Timeline 是空的";
            if (_director.playableAsset.duration <= 0.0) return "Timeline 長度是 0";

            // Loop 的演出永遠不會結束 ⇒ `stopped` 不會來 ⇒ 玩家會被鎖死。
            if (_director.extrapolationMode == DirectorWrapMode.Loop)
                return "Timeline 設成循環播放（會鎖住玩家）";

            if (_playing && _blockWhilePlaying) return _promptPlaying;
            if (_playOnce && _used) return _promptUsed;
            if (Time.time < _readyAt) return "等一下";
            return null;
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (_playOnce && _used) return;
            Play(interactor);
        }

        /// <summary>
        /// 播這條演出。**演出與觸發解耦** —— 劇情、按鈕、走近觸發都可以直接呼叫。
        /// </summary>
        public void Play(GameObject interactor = null)
        {
            if (_director == null || _director.playableAsset == null) return;
            if (_playing && _blockWhilePlaying) return;

            _used = true;

            LockTimelinePlayer(interactor);
            BeginCameraOverride();
            if (_restoreOnFinish) Capture();

            Restart();

            _playing = true;
            _playFrame = Time.frameCount;

            if (logInteractions)
                Debug.Log("[互動] 「" + ID + "」播 Timeline「" + _director.playableAsset.name
                    + "」（" + _director.playableAsset.duration.ToString("0.##") + "s）");

            DumpBindingsOnce();
        }

        /// <summary>
        /// 印出這條 director 的「每條軌 → 綁到哪個物件」。
        /// Timeline 綁錯時**不會報錯**，只會安靜地不動或動錯東西，所以必須自己印。
        /// </summary>
        private void DumpBindingsOnce()
        {
            if (_director == null || _director.playableAsset == null) return;

            var sb = new System.Text.StringBuilder();
            sb.Append("[互動][綁定] ").Append(_director.playableAsset.name).Append("：\n");
            foreach (PlayableBinding output in _director.playableAsset.outputs)
            {
                UnityEngine.Object bound = _director.GetGenericBinding(output.sourceObject);
                sb.Append("  · ").Append(output.streamName)
                  .Append(" → ").Append(bound != null ? bound.name : "（未綁定）")
                  .Append('\n');
            }
            sb.Append("  cameraRig = ").Append(_cameraRig != null ? _cameraRig.name : "（未設定）")
              .Append("，cameraAnchor = ").Append(_cameraAnchor != null ? _cameraAnchor.name : "（未設定）");
            Debug.Log(sb.ToString());
        }

        /// <summary>中斷演出並放開玩家（除錯／劇情搶斷用）。</summary>
        public void StopNow()
        {
            if (_director != null)
            {
                _suppressStopped = true;
                _director.Stop();
                _suppressStopped = false;
            }
            if (_playing) Finish();
        }

        /// <summary>給劇情／除錯用：把「已演過」清掉，可以再演一次。</summary>
        public void ResetUsed()
        {
            _used = false;
            _readyAt = 0f;
        }

        /// <summary>右鍵就能演一次（不進 Play 模式沒意義，只是方便測）。</summary>
        [ContextMenu("演一次")]
        public void PlayFromContextMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[互動] 「" + ID + "」的演出要在 **Play 模式**下才有意義。");
                return;
            }
            Play();
        }

        // ---------------------------------------------------------------------
        //  起播
        // ---------------------------------------------------------------------
        /// <summary>
        /// 從頭起播。**不能只呼叫 Play()** —— 那是續播，播過一次之後時間停在片尾，
        /// 再按等於「從結尾播」，看起來就是完全沒反應（同 MapIntroDirector 的坑）。
        /// </summary>
        private void Restart()
        {
            _suppressStopped = true;
            _director.Stop();          // 這一步才會把時間歸零
            _director.time = 0.0;      // 雙保險
            _director.Evaluate();      // 先把第 0 幀擺上，免得舊姿勢閃一幀
            _suppressStopped = false;
            _director.Play();
        }

        private void OnDirectorStopped(PlayableDirector d)
        {
            if (_suppressStopped) return;   // 是我們自己 Stop 的，不是演完
            Finish();
        }

        /// <summary>
        /// 安全網：不依賴 `stopped` 事件（不同播放模式／時間軸被外部停掉時事件不一定會來）。
        /// 每幀確認 director 還在不在播，不在就收尾。重複呼叫是安全的。
        /// </summary>
        private void Update()
        {
            if (!_playing) return;
            if (Time.frameCount <= _playFrame) return;      // 起播那一幀不要誤判

            if (_director == null || _director.state != PlayState.Playing)
                Finish();
        }

        // ---------------------------------------------------------------------
        //  運鏡接管
        // ---------------------------------------------------------------------
        /// <summary>
        /// 把整條運鏡路徑對到 <see cref="_cameraAlignTo"/>：
        /// clip 每幀只寫 `_cameraRig` 的 local，所以**移動它的父節點**＝整段動畫一起平移/旋轉。
        /// </summary>
        private void AlignCameraRig()
        {
            if (_director == null || _cameraAnchor == null || _cameraAlignTo == null) return;

            Transform rig = _cameraRig != null ? _cameraRig : _cameraAnchor.parent;
            if (rig == null) return;
            Transform root = rig.parent != null ? rig.parent : rig;

            // 1) 先把演出擺到第 0 幀，量出相機目前落在哪
            _director.Stop();
            _director.time = 0;
            _director.Evaluate();

            Vector3 have = _cameraAnchor.position;
            Quaternion haveRot = _cameraAnchor.rotation;

            // 2) 先轉水平方向（繞目前的相機位置轉，才不會把相機甩出去）
            if (_alignYawToo)
            {
                float deltaYaw = Mathf.DeltaAngle(haveRot.eulerAngles.y, _cameraAlignTo.eulerAngles.y);
                if (Mathf.Abs(deltaYaw) > 0.01f)
                {
                    root.RotateAround(have, Vector3.up, deltaYaw);
                    _director.Evaluate();
                    have = _cameraAnchor.position;
                }
            }

            // 3) 再平移
            Vector3 delta = _cameraAlignTo.position - _cameraAnchor.position;
            root.position += delta;

            _director.Evaluate();

            if (logInteractions)
                Debug.Log(string.Format("[互動] 「{0}」運鏡對位：{1} 平移 ({2:0.00}, {3:0.00}, {4:0.00})、"
                    + "相機現在 ({5:0.00}, {6:0.00}, {7:0.00})",
                    ID, root.name, delta.x, delta.y, delta.z,
                    _cameraAnchor.position.x, _cameraAnchor.position.y, _cameraAnchor.position.z));
        }

        /// <summary>演出開始：讓 CameraModeSwitcher 把相機貼到 _cameraAnchor。</summary>
        private void BeginCameraOverride()
        {
            if (_cameraAnchor == null) return;

            if (_alignCameraOnPlay) AlignCameraRig();

            CameraModeSwitcher switcher = CameraModeSwitcher.EnsureInScene();
            if (switcher == null) return;

            switcher.BeginOverride(_cameraAnchor);
            _cameraOwned = switcher;

            if (logInteractions)
                Debug.Log("[互動] 「" + ID + "」接管相機 → " + _cameraAnchor.name);
        }

        /// <summary>演出結束／中斷：把相機還給 CameraModeSwitcher。</summary>
        private void EndCameraOverride()
        {
            if (_cameraOwned != null && _restoreCameraOnFinish)
            {
                _cameraOwned.EndOverride();
                if (logInteractions) Debug.Log("[互動] 「" + ID + "」交還相機。");
            }
            _cameraOwned = null;
        }

        /// <summary>
        /// 演出期間把「clip 的 local 位移」換算到**只有水平朝向（yaw）**的基底，
        /// 這樣列車隨坡度俯仰時，鏡頭仍然是平的往前走。
        /// 必須在 LateUpdate 做：PlayableDirector 在 Update 推進，這裡才拿得到當幀的值。
        /// </summary>
        /// <summary>
        /// 診斷用：演出期間每 0.5 秒印一次「clip 時間 / 本地位移 / 車廂世界座標 / 相機世界座標」。
        /// 用來分辨「斜上」是 clip 的本地位移在飄，還是列車本身在世界裡爬坡。
        /// </summary>
        private void LogCameraSample()
        {
            if (!_playing || _cameraAnchor == null || _director == null) return;
            if (Time.unscaledTime < _nextCamLog) return;
            _nextCamLog = Time.unscaledTime + 0.5f;

            Transform rig = _cameraRig != null ? _cameraRig : _cameraAnchor.parent;
            Transform basis = rig != null ? rig.parent : null;
            Camera cam = Camera.main;

            Debug.Log(string.Format(
                "[運鏡量測] t={0:0.00}s | clip.local=({1:0.000}, {2:0.000}, {3:0.000}) | 車廂 world y={4:0.000} pitchX={5:0.0} | 相機 world=({6:0.000}, {7:0.000}, {8:0.000})",
                _director.time,
                rig != null ? rig.localPosition.x : 0f,
                rig != null ? rig.localPosition.y : 0f,
                rig != null ? rig.localPosition.z : 0f,
                basis != null ? basis.position.y : 0f,
                basis != null ? Mathf.DeltaAngle(0f, basis.eulerAngles.x) : 0f,
                cam != null ? cam.transform.position.x : 0f,
                cam != null ? cam.transform.position.y : 0f,
                cam != null ? cam.transform.position.z : 0f));
        }

        private void LateUpdate()
        {
            LogCameraSample();
            if (!_playing || _cameraAnchor == null || !_levelCameraToWorld) return;

            CameraModeSwitcher switcher = _cameraOwned != null ? _cameraOwned : CameraModeSwitcher.EnsureInScene();
            if (switcher == null || switcher.targetCamera == null) return;

            Transform rig = _cameraRig != null ? _cameraRig : _cameraAnchor.parent;   // clip 驅動的那顆（CabinShake）
            if (rig == null) return;

            Transform basis = rig.parent;                                             // 車廂（會隨坡度俯仰）
            Vector3 basisPos = basis != null ? basis.position : rig.position;
            Quaternion yaw = basis != null
                ? Quaternion.Euler(0f, basis.eulerAngles.y, 0f)
                : Quaternion.Euler(0f, rig.eulerAngles.y, 0f);

            // rig 的 local（clip 寫的）＋ anchor 自己的 local offset
            Vector3 pos = basisPos + yaw * rig.localPosition;
            Quaternion rot = yaw * rig.localRotation;

            pos += rot * _cameraAnchor.localPosition;
            rot = rot * _cameraAnchor.localRotation;

            switcher.targetCamera.transform.SetPositionAndRotation(pos, rot);
        }

        private void Finish()
        {

            if (!_playing) return;
            _playing = false;
            _readyAt = Time.time + _cooldownSeconds;

            if (_restoreOnFinish) Restore();
            EndCameraOverride();
            UnlockTimelinePlayer();

            if (logInteractions) Debug.Log("[互動] 「" + ID + "」演出結束。");

            Action<InteractableTimeline> handler = finished;
            if (handler != null) handler(this);
        }

        // ---------------------------------------------------------------------
        //  鎖玩家 / 還原玩家
        // ---------------------------------------------------------------------
        /// <summary>
        /// 關掉玩家的輸入。**只關 input，不動 transform** ——
        /// 玩家的位置歸 `PlayerPlatformRider` 管（它每幀要把車廂位移補給玩家）。
        /// 這裡若順手寫一下 transform，列車開走時人就會被釘在原地。
        /// </summary>
        private void LockTimelinePlayer(GameObject interactor)
        {
            if (!_lockPlayerInput && !_lockInteractor) return;
            if (_locked) return;

            GameObject source = interactor != null ? interactor : FindPlayerObject();
            if (source == null) return;

            if (_lockPlayerInput)
            {
                _fp = source.GetComponent<PlayerFirstPerson>();
                if (_fp == null) _fp = source.GetComponentInChildren<PlayerFirstPerson>(true);
                if (_fp != null)
                {
                    _hadFpInput = _fp.inputEnabled;
                    _fp.SetInputEnabled(false);
                }
            }

            if (_lockInteractor)
            {
                _interactor = source.GetComponent<PlayerInteractor>();
                if (_interactor == null) _interactor = source.GetComponentInChildren<PlayerInteractor>(true);
                if (_interactor != null)
                {
                    _hadInteractorInput = _interactor.inputEnabled;
                    _interactor.inputEnabled = false;
                }
            }

            _locked = true;
        }

        /// <summary>
        /// 放開玩家。**還原成進場前的值**，不是硬設 true ——
        /// 如果演出被觸發時玩家本來就因為 UI 模式而鎖著，硬解鎖會把 UI 模式一起解掉。
        /// </summary>
        private void UnlockTimelinePlayer()
        {
            if (!_locked) return;

            if (_fp != null) _fp.SetInputEnabled(_hadFpInput);
            if (_interactor != null) _interactor.inputEnabled = _hadInteractorInput;

            _fp = null;
            _interactor = null;
            _locked = false;
        }

        private static GameObject FindPlayerObject()
        {
            PlayerFirstPerson fp = FindObjectOfType<PlayerFirstPerson>();
            return fp != null ? fp.gameObject : null;
        }

        // ---------------------------------------------------------------------
        //  姿勢快照 / 還原（★ 只認局部座標）
        // ---------------------------------------------------------------------
        private void Capture()
        {
            _restoreTargets.Clear();
            _snapLocalPos.Clear();
            _snapLocalRot.Clear();
            _snapLocalScale.Clear();

            CollectBoundTransforms(_restoreTargets);

            if (_extraRestoreTargets != null)
            {
                for (int i = 0; i < _extraRestoreTargets.Length; i++)
                {
                    Transform t = _extraRestoreTargets[i];
                    if (t != null && !_restoreTargets.Contains(t)) _restoreTargets.Add(t);
                }
            }

            for (int i = 0; i < _restoreTargets.Count; i++)
            {
                Transform t = _restoreTargets[i];
                _snapLocalPos.Add(t.localPosition);
                _snapLocalRot.Add(t.localRotation);
                _snapLocalScale.Add(t.localScale);
            }
        }

        /// <summary>
        /// 把這條 Timeline 上有綁定的物件收進來。
        /// 綁定是「軌道 → 場景物件」的對應，存在 PlayableDirector 上，所以從 outputs 反查。
        /// </summary>
        private void CollectBoundTransforms(List<Transform> into)
        {
            if (_director == null || _director.playableAsset == null) return;

            foreach (PlayableBinding binding in _director.playableAsset.outputs)
            {
                TrackAsset track = binding.sourceObject as TrackAsset;
                if (track == null) continue;

                UnityEngine.Object bound = _director.GetGenericBinding(track);
                Transform tr = ToTransform(bound);
                if (tr != null && !into.Contains(tr)) into.Add(tr);
            }
        }

        private static Transform ToTransform(UnityEngine.Object obj)
        {
            if (obj == null) return null;
            Transform tr = obj as Transform;
            if (tr != null) return tr;
            GameObject go = obj as GameObject;
            if (go != null) return go.transform;
            Component comp = obj as Component;
            return comp != null ? comp.transform : null;
        }

        /// <summary>
        /// 回到演出前。★ 只寫局部座標：這物件是車廂的子物體，
        /// 寫世界座標等於「把它釘回列車出發時的位置」—— 車早就開走了。
        /// </summary>
        private void Restore()
        {
            for (int i = 0; i < _restoreTargets.Count; i++)
            {
                Transform t = _restoreTargets[i];
                if (t == null) continue;

                t.localPosition = _snapLocalPos[i];
                t.localRotation = _snapLocalRot[i];
                t.localScale = _snapLocalScale[i];
            }
        }

        // ---------------------------------------------------------------------
        //  自檢
        // ---------------------------------------------------------------------
        /// <summary>一行摘要（面板／檢查工具用）。</summary>
        public string OneLine()
        {
            string asset = _director != null && _director.playableAsset != null
                ? _director.playableAsset.name + " " + _director.playableAsset.duration.ToString("0.##") + "s"
                : "★ 沒接 Timeline";

            return ID + " → " + asset
                + (_playOnce ? "／只能一次" : "／可重播")
                + (_restoreOnFinish ? "／播完還原" : "／播完保留");
        }
    }
}
