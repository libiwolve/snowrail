using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Train : MonoBehaviour
{
    public Vector3 targetPos;
    public HexTile currentTile;
    private HexTile nextTile;
    public List<HexTile> currentPath;

    [Header("Movement")]
    [Tooltip("Seconds it takes to travel one tile. 0 = snap instantly.")]
    public float moveDuration = 0.2f;
    [Tooltip("Stopped: holds position and keeps the remaining path until StartTrain is called.")]
    public bool isStop = false;

    [Header("Facing（车头对齐轨道）")]
    [Tooltip("模型自身正前方与 +Z 的夹角（度）。当前车模长轴是 X（scale.x=2）⇒ 默认 -90；" +
             "如果车头反了改成 90；若换成车头朝 +Z 的模型就填 0。")]
    public float facingYawOffset = -90f;
    [Tooltip("true = 车身永远水平，只做水平转向；false = 连坡度一起对齐（上坡抬头、下坡低头）。")]
    public bool flattenPitch = false;

    public LineRenderer _renderer;

    // True from the moment FollowPath is called until the last tile is reached. Drivers
    // (PathPointManager) poll this to know when the current segment is done.
    // 曲线平滑：1 = 纯样条，0 = 纯折线。0.8 时列车贴站点走得顺，又不会切太远。
    private const float SmoothBlend = 0.80f;
    // 样条重采样步长（世界单位）。0.25 对一条 1.73 宽的格子够密了。
    private const float PathSampleStep = 0.25f;

    public bool IsMoving { get; private set; }

    private Coroutine moveRoutine;
    private readonly List<Vector3> linePoints = new List<Vector3>();

    private void Awake()
    {
        _renderer = GetComponent<LineRenderer>();
    }

    // Entry point for TileManager: cancels the previous move so two routines never fight over transform.position.
    public void FollowPath(List<HexTile> path)
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
        }

        currentPath = path;
        // Set before StartCoroutine: a one-tile path finishes synchronously inside it and
        // clears the flag itself, so assigning afterwards would wrongly leave IsMoving true.
        IsMoving = true;
        moveRoutine = StartCoroutine(HandleMovement());
    }

    // Stop button: freeze the train where it is. currentPath is left untouched, so StartTrain picks
    // the remaining route up from exactly this spot.
    public void StopTrain()
    {
        isStop = true;
    }

    // Go button: continue along the remaining path.
    public void StartTrain()
    {
        isStop = false;
    }

    // The tile the train is on, or the closest one while it is between tiles.
    public HexTile NearestTile()
    {
        HexTile[] all = TileManager.instance != null ? TileManager.instance.hexTiles : null;
        if (all == null || all.Length == 0)
        {
            return currentTile;
        }

        Vector3 from = transform.position;
        HexTile nearest = currentTile;
        float best = float.MaxValue;

        foreach (HexTile tile in all)
        {
            if (tile == null)
            {
                continue;
            }

            float distance = (tile.transform.position - from).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                nearest = tile;
            }
        }

        return nearest;
    }
    public IEnumerator HandleMovement()
    {
        if (currentPath == null || currentPath.Count == 0)
        {
            UpdateLineRenderer(null);
            moveRoutine = null;
            IsMoving = false;
            yield break;
        }

        currentTile = currentPath[0];
        TileManager.instance.playerPos = currentTile.cubeCoordinate;
        UpdateLineRenderer(currentPath);

        bool animated = currentPath.Count > 1 && moveDuration > 0f;

        if (animated)
        {
            // Snapshot the tiles, then walk the whole path in one continuous pass.
            List<HexTile> tiles = new List<HexTile>(currentPath);
            // 沿样条重采样：直接在格心之间做直线插值，六边形格心会走出锯齿。
            Vector3[] points = RailPath.SmoothWorld(tiles, PathSampleStep, SmoothBlend, 1f);
            int[] arrive = RailPath.ArrivalIndices(tiles, points);
            yield return MoveAlongPath(tiles, points, arrive);
        }

        // Snap onto the destination tile.
        if (currentPath.Count > 1)
        {
            currentPath.RemoveRange(0, currentPath.Count - 1);
        }

        currentTile = currentPath[0];
        nextTile = currentTile;
        targetPos = GetTileWorldPos(currentTile);
        transform.position = targetPos;
        TileManager.instance.playerPos = currentTile.cubeCoordinate;

        if (!animated)
        {
            // Nothing was animated (instant snap), so the arrival reveal never ran.
            TileManager.instance.RevealTile(currentTile);
        }

        UpdateLineRenderer(null);

        moveRoutine = null;
        IsMoving = false;
    }

    // Constant world-space speed along the whole polyline: the distance counter is never reset per
    // tile, so leftover time carries into the next segment instead of being rounded away.
    private IEnumerator MoveAlongPath(List<HexTile> tiles, Vector3[] points, int[] arrive)
    {
        int count = points.Length;
        if (count < 2)
        {
            yield break;
        }

        // 弧长表按采样点记，不按格子：一条曲线几十个点，只有几个是格子中心。
        float[] travelledTo = new float[count];
        for (int i = 1; i < count; i++)
        {
            travelledTo[i] = travelledTo[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        float total = travelledTo[count - 1];
        if (total <= 0f)
        {
            yield break;
        }

        float speed = total / ((tiles.Count - 1) * moveDuration);

        int reached = 0;
        int cursor = 0;
        float travelled = 0f;

        // While stopped nothing moves, not even the initial snap.
        if (!isStop)
        {
            transform.position = points[0];
        }
        ApplyFacing(points, 0);   // 停着的时候也要车头对齐轨道

        while (travelled < total)
        {
            if (isStop)
            {
                yield return null;   // hold position: travelled is untouched, so we resume from this exact spot
                continue;
            }

            // 到站判定按格子：arrive[i] 是"第 i 格对应哪个采样点"
            while (reached < tiles.Count - 1 && travelled >= travelledTo[arrive[reached + 1]])
            {
                reached++;
                MarkReached(tiles[reached]);
            }

            // 位置按采样点走：这样列车才会沿着曲线而不是格心折线
            while (cursor < count - 2 && travelled >= travelledTo[cursor + 1])
            {
                cursor++;
            }

            {
                float segmentStart = travelledTo[cursor];
                float segmentLength = travelledTo[cursor + 1] - segmentStart;
                float t = segmentLength > 0f ? (travelled - segmentStart) / segmentLength : 0f;
                transform.position = Vector3.Lerp(points[cursor], points[cursor + 1], t);
                ApplyFacing(points, cursor);
            }

            if (reached < tiles.Count - 1)
            {
                nextTile = tiles[reached + 1];
            }

            travelled += speed * Time.deltaTime;
            yield return null;
        }
        transform.position = points[count - 1];
        ApplyFacing(points, count - 2);

        // The loop above exits the moment the distance is covered, so the last tile (or several,
        // after a long frame) still needs its arrival bookkeeping.
        while (reached < tiles.Count - 1)
        {
            reached++;
            MarkReached(tiles[reached]);
        }
    }

    /// <summary>
    /// 让车头对齐轨道：位置由上面的 Lerp 决定，朝向由切线决定。
    /// ★ 抽成方法是因为「停在轨道上」和「正在跑」都要对齐 —— 只写在移动循环里的话，
    ///   刚进场景还停着的列车就会保持场景里手摆的那个朝向。
    /// </summary>
    private void ApplyFacing(Vector3[] points, int cursor)
    {
        if (points == null || points.Length < 2)
        {
            return;
        }

        Vector3 tangent = RailPath.Tangent(points, cursor);
        transform.rotation = RailPath.Facing(tangent, facingYawOffset, flattenPitch);
    }

    // Everything that must happen exactly once, on the frame the train steps onto a tile.
    private void MarkReached(HexTile tile)
    {
        currentTile = tile;
        currentPath.RemoveAt(0);
        TileManager.instance.playerPos = tile.cubeCoordinate;
        TileManager.instance.RevealTile(tile);   // fog of war: uncover the tile we just stepped onto
        UpdateLineRenderer(currentPath);
    }

    private static Vector3 GetTileWorldPos(HexTile tile)
    {
        return tile.transform.position + new Vector3(0f, 1f, 0f);
    }

    // Reuses one buffer and writes points one by one: no per-tile array allocation, so no GC hitch mid-move.
    public void UpdateLineRenderer(List<HexTile> tiles)
    {
        if (_renderer == null)
        {
            return;
        }

        linePoints.Clear();

        if (tiles != null)
        {
            foreach (HexTile tile in tiles)
            {
                linePoints.Add(tile.transform.position + new Vector3(0f, 0.5f, 0f));
            }
        }

        _renderer.positionCount = linePoints.Count;
        for (int i = 0; i < linePoints.Count; i++)
        {
            _renderer.SetPosition(i, linePoints[i]);
        }
    }
}
