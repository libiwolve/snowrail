using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[ExecuteInEditMode]
public class HexTile : MonoBehaviour
{
    public HexTileGenerationSettings settings;

    public HexTileGenerationSettings.TileType tileType;

    public GameObject tile;

    public GameObject fow;

    public Vector2Int offsetCoordinate;

    public Vector3Int cubeCoordinate;

    public List<HexTile> neighbours;

    [Tooltip("高度场值：0 = 最低、1 = 最高。由菜单 Tools ▸ Snowrail ▸ 生成连片地形 写入，人手不用改它。")]
    [Range(0f, 1f)]
    public float elevation;

    // ApplyElevation 的去重：值没变就不写 transform（免得编辑模式里每帧把场景标脏）。
    private float appliedAmplitude = -1f;
    private float appliedElevation = -1f;

    private bool isDirty = false;

    private void OnValidate()
    {
        if(tile == null)
        {
            return;
        }
        isDirty = true;
    }
    private void OnEnable()
    {
        ApplyElevation();
    }

    private void Update()
    {
        ApplyElevation();

        if(isDirty)
        {
            if (Application.isPlaying)
            {
                GameObject.Destroy(tile);
            }
            else
            {
                GameObject.DestroyImmediate(tile);
            }

            AddTile();
            isDirty = false;
        }
    }
    
    /// <summary>
    /// 把 elevation 变成真正的高度：局部 y = 高度场值 × 幅度（米）。
    ///
    /// ★ 为什么是**绝对赋值**而不是往上加：本工程 784 格的局部 Y 基准恒为 0（2026-10-14 实测
    ///   784/784，基准由父物体 Chunk 承担）⇒ 绝对写多少次都不会「每跑一次生成器就再抬一点」。
    /// ★ 只写自己这一格的 Y（一台相机/一个物体的唯一写者纪律）：六边形侧壁、MeshCollider、
    ///   迷雾 FoW、小火车、高亮框读的全是 transform.position ⇒ 抬根 = 它们自动跟随，
    ///   不需要第二处改动。
    /// ★ 幅度填 0 ⇒ 写回 y = 0 = 改造前的样子，所以这条永远可以安全地退回去。
    /// </summary>
    private void ApplyElevation()
    {
        if (settings == null)
        {
            return;
        }

        float amplitude = settings.heightAmplitude;
        if (appliedAmplitude == amplitude && appliedElevation == elevation)
        {
            return;
        }
        appliedAmplitude = amplitude;
        appliedElevation = elevation;

        Vector3 p = transform.localPosition;
        p.y = elevation * amplitude;
        transform.localPosition = p;
    }

    public void RollTileType()
    {
        tileType = (HexTileGenerationSettings.TileType)Random.Range(0, System.Enum.GetValues(typeof(HexTileGenerationSettings.TileType)).Length);
    }

    public void AddTile()
    {
        tile = GameObject.Instantiate(settings.GetTile(tileType),transform);
        if(gameObject.GetComponent<MeshCollider>() == null)
        {
            MeshCollider collider = gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = GetComponentInChildren<MeshFilter>().sharedMesh;
        }
    }
    private void OnDrawGizmosSelected()
    {
        foreach (HexTile neighbour in neighbours)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawSphere(transform.position, 0.1f);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, neighbour.transform.position);
        }
    }
    public void OnHightlightTile()
    {
        TileManager.instance.OnHighlightTile(this);
    }

    public void OnSelectTile()
    {
        TileManager.instance.OnSelectTile(this);
    }
    public void Reveal()
    {
        gameObject.layer = LayerMask.NameToLayer("Default");
        if (fow != null)
        {
            fow.SetActive(false);
        }
    }
}
