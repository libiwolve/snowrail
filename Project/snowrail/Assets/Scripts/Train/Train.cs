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

    public LineRenderer _renderer;

    // True from the moment FollowPath is called until the last tile is reached. Drivers
    // (PathPointManager) poll this to know when the current segment is done.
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
            Vector3[] points = new Vector3[tiles.Count];
            for (int i = 0; i < tiles.Count; i++)
            {
                points[i] = GetTileWorldPos(tiles[i]);
            }

            yield return MoveAlongPath(tiles, points);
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
    private IEnumerator MoveAlongPath(List<HexTile> tiles, Vector3[] points)
    {
        float[] travelledTo = new float[tiles.Count];
        for (int i = 1; i < tiles.Count; i++)
        {
            travelledTo[i] = travelledTo[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        float total = travelledTo[tiles.Count - 1];
        if (total <= 0f)
        {
            yield break;
        }

        float speed = total / ((tiles.Count - 1) * moveDuration);

        int reached = 0;
        float travelled = 0f;

        // While stopped nothing moves, not even the initial snap.
        if (!isStop)
        {
            transform.position = points[0];
        }

        while (travelled < total)
        {
            if (isStop)
            {
                yield return null;   // hold position: travelled is untouched, so we resume from this exact spot
                continue;
            }

            while (reached < tiles.Count - 1 && travelled >= travelledTo[reached + 1])
            {
                reached++;
                MarkReached(tiles[reached]);
            }

            if (reached < tiles.Count - 1)
            {
                nextTile = tiles[reached + 1];

                float segmentStart = travelledTo[reached];
                float segmentLength = travelledTo[reached + 1] - segmentStart;
                float t = segmentLength > 0f ? (travelled - segmentStart) / segmentLength : 0f;
                transform.position = Vector3.Lerp(points[reached], points[reached + 1], t);
            }

            travelled += speed * Time.deltaTime;
            yield return null;
        }
        transform.position = points[points.Length - 1];

        // The loop above exits the moment the distance is covered, so the last tile (or several,
        // after a long frame) still needs its arrival bookkeeping.
        while (reached < tiles.Count - 1)
        {
            reached++;
            MarkReached(tiles[reached]);
        }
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
