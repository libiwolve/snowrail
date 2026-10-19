#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// MapIntroDiveBuilder —— 生成「进沙盘」那段运镜的动画 clip（三段运镜里的 **第 ③ 段**）。
///
/// ★ 这个场景（intro-cabin）一共只有 3 段运镜，本工具**只产第 ③ 段**，另外两段一个字节都不碰：
///     ① 开场运镜       CameraMoveDriver（脚本，5 秒，车门口 → 俯视沙盘）—— 它的曲线/端点/时长全不动
///     ② 走向门口开门    CameraWalkToDoor_v1.anim + DoorOpen_v1 + HandMove
///                      ← 装在 Hierarchy 里 [转场] 那个物体上的 DoorIntro.playable 里
///     ③ 进沙盘俯冲      本工具产出 CameraDiveToBoard_vN.anim
///                      → 拖进 [游戏开始转场] 那个物体上的 gamebeginTimeline.playable
///
/// 用法：打开 intro-cabin 场景 → 菜单 **Tools ▸ Snowrail ▸ 沙盘 ▸ 生成进沙盘运镜（俯冲）**。
///       还有第二个菜单 **… ▸ 生成进沙盘摇晃（强度曲线）** —— 产出第 ③ 段期间的「车厢摇晃强度」曲线。
///       摇晃的**波形**（左右摇 / 点头 / 过轨缝）归 CabinShakeDriver，本工具只写它的**强度**：
///       **起点接住"悬停在沙盘上方"时的强度**（读 `CameraMoveDriver._shakeFloor`）、末帧归 0（切场景时就不晃了）。
///       两个菜单可以各点各的。
///
/// ★ 起点不是「相机现在在哪」，而是「**开场运镜停在哪儿**」：
///   玩家点「开始游戏」的那一刻，相机已经停在 ① 的终点了，所以本 clip 的第 0 帧必须和它
///   严丝合缝地对上，否则 Timeline 一播就「啪」地跳一下。
///   （上一版 v1 取的是相机静止姿态 —— 那正好是 ① 的**起点**，所以起手会跳回车厢门口视角。）
///
/// ★ 终点只有一个旋钮：离薄板中心多少米（`EndDistanceToBoard`，默认 0.35 m）。
///   起点（= 开场运镜的终点）本来就悬在薄板斜上方 **0.875 m**，所以这段本质是「继续往里推」——
///   画面上的戏剧性由 FOV 变焦（`DollyZoomDriver`）负责，本 clip **不写 FOV**。
///   ⚠️ 越推近越吃 FOV：薄板 1.10 m 宽，要完整入画，末帧竖直 FOV（16:9）至少 ≈ 69°(0.45 m) / 83°(0.35 m) / 92°(0.30 m)。
///
/// ★ 为什么用 SerializedObject 按字段名读、而不直接引用 CameraMoveDriver 类型：
///   门禁 `工具\check-map.ps1` 的 M2 只编 `Assets\Scripts\Map`（+ Map\Editor），不编 Intro ⇒
///   一写 `using Snowrail.Intro;` 门禁就红。这里只需要它两个序列化字段，读一眼就够。
///   ⇒ 哪天你把这两个字段改名了，菜单会打**黄字**说「起点退回相机现位」——改下面两个常量即可。
/// </summary>
public static class MapIntroDiveBuilder
{
    // ---- 可调：改完再点一次菜单（会生成新版本，旧的留着做对比）----
    private const float DiveSeconds = 4.5f;             // 这一段运镜总共多久
    private const int KeyCount = 7;                     // 关键帧个数（稀疏到能在 Animation 窗口一个个拖）
    private const float ArcLiftRatio = 0.12f;           // 中途往上鼓一点，按「推进距离」的比例算（不是固定米数）
    // 终点：停在离薄板中心多少米。改小之前先看这三条约束 ——
    //   ① 薄板约 1.10 m 宽（沿画面水平方向）⇒ 想让它**完整入画**，末帧竖直 FOV（按 16:9 画面算）至少要 2·atan((1.10/2÷d)÷aspect)：
    //      d = 0.45 → 约 69°；d = 0.35 → 约 83°；d = 0.30 → 约 92°（越近越吃 FOV，太近就只能靠 DollyZoom 撑开）
    //   ② 本工程相机的 near clip plane 实测 = 0.01 m（不是引擎默认的 0.3）⇒ 贴到薄板跟前也不会被裁，这条不构成下限
    //   ③ 起点在 0.875 m ⇒ d 越小，相机推得越深、背景抻得越开（"冲进去"的劲儿越强），
    //      而薄板最后占画面多大由 DollyZoomDriver 的 `_strength` 决定 —— 两个旋钮要一起拨。
    private const float EndDistanceToBoard = 0.35f;

    private const string OutputFolder = "Assets/Animation/MapIntro";
    private const string ClipBaseName = "CameraDiveToBoard";

    // CameraMoveDriver 里那两个「终点」序列化字段名
    private const string IntroEndPositionField = "_endLocalPosition";
    private const string IntroEndEulerField = "_endLocalEuler";

    // ---- 第 ③ 段的「车厢摇晃」强度曲线（第二个菜单产出）----
    //   摇晃的波形（左右摇 / 点头 / 过轨缝那一下）归 CabinShakeDriver，本工具**只写它的强度**：
    //   **起点接住"悬停在沙盘上方"时的强度** → 俯冲期间保持 → **切场景前收干净**（末帧必须是 0）。
    //   强度是倍率：1 = 开场那种正常晃；CabinShakeDriver 面板上的幅度参数一个都不用动。
    //   ★ 悬停时的强度**不在这里填** —— 它归 CameraMoveDriver 的 `_shakeFloor`（唯一旋钮，本工具去读它），
    //     这样"悬停"与"俯冲"不会各说各话、交界处也不会把晃动猛地掐断。
    //   ★ 曲线形状按 DiveSeconds 的比例走 ⇒ 改了时长只要把这两个菜单各点一次。
    private const float FallbackShakeWeight = 0.35f;         // 读不到运镜组件时的兜底（= `_shakeFloor` 的默认值）
    private const string ShakeFloorField = "_shakeFloor";    // CameraMoveDriver：落定后残留的摇晃强度
    private const string ShakeFadeField = "_fadeOutShake";   // CameraMoveDriver：要不要压摇晃（关掉 = 全程满幅）
    private const string ShakeWeightField = "_weight";       // CabinShakeDriver：「强度」属性 Weight 背后的序列化字段
    private const string ShakeClipBaseName = "CabinShakeDive";

    [MenuItem("Tools/Snowrail/沙盘/生成进沙盘运镜（俯冲）")]
    public static void Generate()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("[进沙盘运镜] 场景里没有主相机（Main Camera）—— 先打开 intro-cabin 场景再点这个菜单。");
            return;
        }

        Transform board = FindBoard();
        if (board == null)
        {
            Debug.LogError("[进沙盘运镜] 没找到「地图占位薄板」—— 先打开 intro-cabin 场景，或确认那块薄板还在场景里。");
            return;
        }

        Vector3 startWorld;
        Vector3 startForward;
        string startSource = ResolveStartPose(camera, out startWorld, out startForward);

        Vector3 toStart = startWorld - board.position;
        float startDistance = toStart.magnitude;
        if (startDistance < 0.05f)
        {
            Debug.LogError("[进沙盘运镜] 起点离薄板只有 " + startDistance.ToString("0.###") + " m —— 薄板或运镜终点拖错了吧？先不生成。");
            return;
        }

        float endDistance = EndDistanceToBoard;
        if (endDistance >= startDistance)
        {
            endDistance = startDistance * 0.6f;
            Debug.LogWarning("[进沙盘运镜] 终点距离 EndDistanceToBoard = " + EndDistanceToBoard.ToString("0.###")
                + " m 并不比起点更近（起点 " + startDistance.ToString("0.###") + " m）⇒ 这次按 "
                + endDistance.ToString("0.###") + " m 生成。");
        }

        Vector3 endWorld = board.position + toStart.normalized * endDistance;
        float travelDistance = (endWorld - startWorld).magnitude;
        Quaternion startRotation = Quaternion.LookRotation(startForward, Vector3.up);
        Quaternion endRotation = LookAt(endWorld, board.position, Vector3.up);
        Transform parent = camera.transform.parent;

        AnimationClip clip = new AnimationClip();
        clip.frameRate = 60f;

        AnimationCurve posX = new AnimationCurve();
        AnimationCurve posY = new AnimationCurve();
        AnimationCurve posZ = new AnimationCurve();
        AnimationCurve eulerX = new AnimationCurve();
        AnimationCurve eulerY = new AnimationCurve();
        AnimationCurve eulerZ = new AnimationCurve();

        Vector3 previousEuler = Vector3.zero;
        for (int i = 0; i < KeyCount; i++)
        {
            float t = (float)i / (KeyCount - 1);

            // 起手慢、收尾稳（smoothstep），再加一点向上的弧线（弧高按推进距离的比例算）。
            float k = t * t * (3f - 2f * t);
            Vector3 worldPosition = Vector3.Lerp(startWorld, endWorld, k)
                + Vector3.up * (ArcLiftRatio * travelDistance * Mathf.Sin(Mathf.PI * t));
            Quaternion worldRotation = Quaternion.Slerp(startRotation, endRotation, k);

            Vector3 localPosition = parent != null ? parent.InverseTransformPoint(worldPosition) : worldPosition;
            Quaternion localRotation = parent != null ? Quaternion.Inverse(parent.rotation) * worldRotation : worldRotation;
            Vector3 localEuler = i == 0 ? localRotation.eulerAngles : KeepContinuous(previousEuler, localRotation.eulerAngles);
            previousEuler = localEuler;

            float time = t * DiveSeconds;
            posX.AddKey(time, localPosition.x);
            posY.AddKey(time, localPosition.y);
            posZ.AddKey(time, localPosition.z);
            eulerX.AddKey(time, localEuler.x);
            eulerY.AddKey(time, localEuler.y);
            eulerZ.AddKey(time, localEuler.z);
        }

        Smooth(posX);
        Smooth(posY);
        Smooth(posZ);
        Smooth(eulerX);
        Smooth(eulerY);
        Smooth(eulerZ);

        // 曲线绑在「被 Timeline 绑定的那个物体」自己身上（path 留空），写它的局部位置 + 局部欧拉角。
        clip.SetCurve("", typeof(Transform), "m_LocalPosition.x", posX);
        clip.SetCurve("", typeof(Transform), "m_LocalPosition.y", posY);
        clip.SetCurve("", typeof(Transform), "m_LocalPosition.z", posZ);
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.x", eulerX);
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", eulerY);
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z", eulerZ);

        EnsureFolder();
        string path = NextFreePath(ClipBaseName);
        AssetDatabase.CreateAsset(clip, path);
        AssetDatabase.SaveAssets();

        if (!VerifyBindings(clip, path))
        {
            return;
        }

        Debug.Log("[进沙盘运镜] 已生成**第 ③ 段**运镜：" + AssetNameOf(path) + "\n"
            + "  起点 " + Format(startWorld) + "   ← 取自" + startSource + "\n"
            + "  终点 " + Format(endWorld) + "（离薄板 " + endDistance.ToString("0.###") + " m；"
            + "起点是 " + startDistance.ToString("0.###") + " m，净推进 " + travelDistance.ToString("0.###") + " m）\n"
            + "  时长 " + DiveSeconds.ToString("0.##") + " s / " + KeyCount + " 个关键帧 / 只写位置+旋转（FOV 归 DollyZoomDriver）\n"
            + "  文件 " + path + "\n"
            + "  ★ 它属于 [游戏开始转场] 上的 gamebeginTimeline —— 别拖进 [转场] 上的 DoorIntro.playable（那是第 ② 段）。");
    }

    // ---------------------------------------------------------------------
    //  第二个菜单：第 ③ 段期间的「车厢摇晃」强度曲线
    // ---------------------------------------------------------------------

    [MenuItem("Tools/Snowrail/沙盘/生成进沙盘摇晃（强度曲线）")]
    public static void GenerateShake()
    {
        int matches;
        MonoBehaviour shake = FindShakeDriver(out matches);
        if (shake == null)
        {
            Debug.LogError("[进沙盘摇晃] 场景里找不到带「" + ShakeWeightField + "」字段的组件（CabinShakeDriver）"
                + " —— 先确认相机那个空父物体上挂着它，或者去改本文件顶上的字段名常量。");
            return;
        }

        if (matches > 1)
        {
            Debug.LogWarning("[进沙盘摇晃] 场景里有 " + matches + " 个组件带「" + ShakeWeightField + "」字段 ⇒ 我先用了第一个（「"
                + shake.name + "」）。如果用错了，告诉我该用哪个。");
        }

        // ★ 起点必须**接住悬停时的强度**，否则俯冲第一帧会把晃动猛地掐断（"晃 → 停 → 又晃"）。
        string hoverSource;
        float hover = ResolveShakeStartWeight(out hoverSource);
        if (hoverSource == null)
        {
            Debug.LogWarning("[进沙盘摇晃] 场景里没找到带 `" + ShakeFloorField + "` 的开场运镜组件 ⇒ 悬停强度按兜底值 "
                + FallbackShakeWeight.ToString("0.##") + " 算。先确认相机上挂着 CameraMoveDriver。");
        }

        // 五个关键帧：接住悬停 → 保持 → 收干净。时间点全部按 DiveSeconds 的比例算 ⇒ 和运镜 clip 同长。
        float holdUntil = DiveSeconds * 0.36f;
        float fadeOutStart = DiveSeconds * 0.67f;
        float fadeOutMid = DiveSeconds * 0.87f;

        AnimationCurve weight = new AnimationCurve();
        weight.AddKey(0f, hover);                        // ★ 接住「悬停在沙盘上方」时的强度
        weight.AddKey(holdUntil, hover);                 // 俯冲期间保持（想更晃就把中间两个点往上拖）
        weight.AddKey(fadeOutStart, hover * 0.72f);      // 开始收
        weight.AddKey(fadeOutMid, hover * 0.25f);
        weight.AddKey(DiveSeconds, 0f);                  // ★ 切场景前收干净
        Smooth(weight);

        AnimationClip clip = new AnimationClip();
        // path 留空 = 「Timeline 上那条轨绑到哪个物体，就写那个物体上的组件」。
        // 类型直接用场景里那个组件自己的 Type ⇒ 不必 using Snowrail.Intro（门禁 M2 不编 Intro）。
        clip.SetCurve("", shake.GetType(), ShakeWeightField, weight);

        EnsureFolder();
        string path = NextFreePath(ShakeClipBaseName);
        AssetDatabase.CreateAsset(clip, path);
        AssetDatabase.SaveAssets();

        if (!VerifyShakeBinding(clip, path))
        {
            return;
        }

        Debug.Log("[进沙盘摇晃] 已生成**第 ③ 段**的摇晃强度曲线：" + AssetNameOf(path) + "\n"
            + "  绑定 " + shake.GetType().Name + "（在 Hierarchy 的「" + shake.name + "」上）的「" + ShakeWeightField + "」\n"
            + "  起点强度 " + hover.ToString("0.##") + "（接住悬停，读自开场运镜的 " + ShakeFloorField
            + (hoverSource == null ? "；★ 没找到运镜组件，用的兜底值" : "（在「" + hoverSource + "」上）") + "）\n"
            + "  时长 " + DiveSeconds.ToString("0.##") + " s、末帧归 0（切场景时不晃）\n"
            + "  文件 " + path + "\n"
            + "  ★ 它属于 [游戏开始转场] 上的 gamebeginTimeline —— 给它**再加一条 Animation Track**，"
            + "绑到上面那个物体，再把这份 clip 拖进去。别拖进 [转场] 的 DoorIntro.playable。");
    }

    /// <summary>
    /// 问开场运镜：它落定时把摇晃压到多少 —— 那就是第 ③ 段该接上去的起点。
    /// 读 `_fadeOutShake`（勾了才压）与 `_shakeFloor`（压到多少）；**勾掉了 = 全程满幅 = 1**。
    /// 同样只认字段名、不认类型 ⇒ 不必 using Snowrail.Intro（门禁 M2 不编 Intro）。
    /// 读不到就把 `source` 置 null，调用方据此打黄字并用兜底值。
    /// </summary>
    private static float ResolveShakeStartWeight(out string source)
    {
        MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            SerializedObject serialized = new SerializedObject(behaviours[i]);
            SerializedProperty floor = serialized.FindProperty(ShakeFloorField);
            if (floor == null || floor.propertyType != SerializedPropertyType.Float)
            {
                continue;
            }
            if (serialized.FindProperty(ShakeFadeField) == null)
            {
                continue;
            }

            source = behaviours[i].name;
            return serialized.FindProperty(ShakeFadeField).boolValue ? Mathf.Clamp01(floor.floatValue) : 1f;
        }

        source = null;
        return FallbackShakeWeight;
    }

    /// <summary>
    /// 找场景里那个「带 `_weight` 浮点字段」的组件（就是 CabinShakeDriver）。
    /// 和起点那段同一个套路：只认字段名、不认类型 ⇒ 不必 using Snowrail.Intro。
    /// </summary>
    private static MonoBehaviour FindShakeDriver(out int matches)
    {
        MonoBehaviour found = null;
        matches = 0;

        MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            SerializedObject serialized = new SerializedObject(behaviours[i]);
            SerializedProperty weight = serialized.FindProperty(ShakeWeightField);
            if (weight == null || weight.propertyType != SerializedPropertyType.Float)
            {
                continue;
            }

            matches++;
            if (found == null)
            {
                found = behaviours[i];
            }
        }
        return found;
    }

    private static bool VerifyShakeBinding(AnimationClip clip, string path)
    {
        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        if (bindings.Length != 1 || bindings[0].propertyName != ShakeWeightField)
        {
            Debug.LogError("[进沙盘摇晃] 自检没过：曲线绑定 " + bindings.Length + " 条（应正好 1 条「" + ShakeWeightField
                + "」）—— " + path + " 这份 clip 别用，先告诉我。");
            return false;
        }

        Debug.Log("[进沙盘摇晃] 自检通过：1 条曲线绑定「" + bindings[0].propertyName + "」。");
        return true;
    }

    // ---------------------------------------------------------------------
    //  起点：去场景里问开场运镜「你最后停在哪儿」
    // ---------------------------------------------------------------------

    /// <summary>
    /// 起点 = 开场运镜的终点。做法：在场景里找那个带 `_endLocalPosition` / `_endLocalEuler`
    /// 两个序列化字段的组件（就是 CameraMoveDriver），把它的「终点」还原成世界位姿。
    /// 找不到（字段被改名 / 驱动不在场景里）就退回相机现位，并打黄字说明。
    /// </summary>
    private static string ResolveStartPose(Camera camera, out Vector3 worldPosition, out Vector3 worldForward)
    {
        worldPosition = camera.transform.position;
        worldForward = camera.transform.forward;

        MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            SerializedObject serialized = new SerializedObject(behaviours[i]);
            SerializedProperty localPosition = serialized.FindProperty(IntroEndPositionField);
            SerializedProperty localEuler = serialized.FindProperty(IntroEndEulerField);
            if (localPosition == null || localEuler == null || localPosition.propertyType != SerializedPropertyType.Vector3)
            {
                continue;
            }

            Quaternion localRotation = Quaternion.Euler(localEuler.vector3Value);
            Vector3 forward = localRotation * Vector3.forward;
            Transform parent = camera.transform.parent;
            if (parent != null)
            {
                worldPosition = parent.TransformPoint(localPosition.vector3Value);
                worldForward = parent.rotation * forward;
            }
            else
            {
                worldPosition = localPosition.vector3Value;
                worldForward = forward;
            }

            return "开场运镜的终点（" + behaviours[i].name + "." + IntroEndPositionField + "）";
        }

        Debug.LogWarning("[进沙盘运镜] 没找到开场运镜（CameraMoveDriver）的终点字段 " + IntroEndPositionField
            + " ⇒ 起点退回「相机现位」。要么把运镜驱动的进度滑块拖到 1 再点本菜单，要么去改本文件顶上的字段名常量。");
        return "相机现位（没找到开场运镜的终点）";
    }

    // ---------------------------------------------------------------------
    //  自检：曲线真的写进去了吗（不静默）
    // ---------------------------------------------------------------------

    private static bool VerifyBindings(AnimationClip clip, string path)
    {
        int positionCurves = 0;
        int rotationCurves = 0;
        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        for (int i = 0; i < bindings.Length; i++)
        {
            string propertyName = bindings[i].propertyName;
            if (propertyName.StartsWith("m_LocalPosition"))
            {
                positionCurves++;
            }
            else if (propertyName.StartsWith("localEulerAnglesRaw"))
            {
                rotationCurves++;
            }
        }

        if (positionCurves < 3 || rotationCurves < 3)
        {
            Debug.LogError("[进沙盘运镜] 自检没过：位置曲线 " + positionCurves + " 条、旋转曲线 " + rotationCurves
                + " 条（各要 3 条）—— " + path + " 这份 clip 别用，先告诉我。");
            return false;
        }

        Debug.Log("[进沙盘运镜] 自检通过：位置 " + positionCurves + " 条 + 旋转 " + rotationCurves
            + " 条曲线，共 " + bindings.Length + " 条绑定。");
        return true;
    }

    // ---------------------------------------------------------------------
    //  小工具
    // ---------------------------------------------------------------------

    /// <summary>欧拉角防翻面：让每个分量都贴着上一帧走，避免曲线在 360° / −360° 处「啪」地转一圈。</summary>
    private static Vector3 KeepContinuous(Vector3 previous, Vector3 current)
    {
        return new Vector3(
            KeepClose(previous.x, current.x),
            KeepClose(previous.y, current.y),
            KeepClose(previous.z, current.z));
    }

    private static float KeepClose(float previous, float value)
    {
        while (value - previous > 180f)
        {
            value -= 360f;
        }
        while (value - previous < -180f)
        {
            value += 360f;
        }
        return value;
    }

    private static Quaternion LookAt(Vector3 from, Vector3 target, Vector3 up)
    {
        Vector3 forward = target - from;
        if (forward.sqrMagnitude < 1e-8f)
        {
            return Quaternion.identity;
        }
        return Quaternion.LookRotation(forward, up);
    }

    /// <summary>稀疏关键帧 + 平滑切线（Unity 自己的 Smooth 切线，能在 Animation 窗口里继续手拖）。</summary>
    private static void Smooth(AnimationCurve curve)
    {
        for (int i = 0; i < curve.length; i++)
        {
            curve.SmoothTangents(i, 0f);
        }
    }

    private static Transform FindBoard()
    {
        Transform[] all = UnityEngine.Object.FindObjectsOfType<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name.Contains("薄板"))
            {
                return all[i];
            }
        }
        return null;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            AssetDatabase.CreateFolder("Assets/Animation", "MapIntro");
        }
    }

    private static string NextFreePath(string baseName)
    {
        int version = 1;
        while (AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + "/" + baseName + "_v" + version + ".anim") != null)
        {
            version++;
        }
        return OutputFolder + "/" + baseName + "_v" + version + ".anim";
    }

    private static string AssetNameOf(string assetPath)
    {
        int slash = assetPath.LastIndexOf('/');
        string file = slash >= 0 ? assetPath.Substring(slash + 1) : assetPath;
        return file.Replace(".anim", "");
    }

    private static string Format(Vector3 value)
    {
        return "(" + value.x.ToString("F3") + ", " + value.y.ToString("F3") + ", " + value.z.ToString("F3") + ")";
    }
}
#endif
