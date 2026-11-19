using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>探险战争云层的可复用美术配置；数据与迷雾规则分离。</summary>
    [CreateAssetMenu(menuName = "Snowrail/探险/3D 战争云层")]
    public sealed class ExpeditionCloudArt : ScriptableObject
    {
        [Tooltip("Blender 云团 prefab，至少一个；局部最低点必须是 Y=0。")]
        public GameObject[] prefabs = Array.Empty<GameObject>();
        [Tooltip("使用世界坐标揭雾遮罩的体积云着色器。")]
        public Shader cloudShader;

        [Header("布局")]
        [Min(0.4f)] public float cellWidth = 1.12f;
        [Min(0.35f)] public float cellDepth = 0.80f;
        [Range(2, 8)] public int chunkCells = 4;
        public int layoutSeed = 20261118;
        [Range(0f, 1f)] public float positionJitter = 0.58f;

        [Header("高度")]
        [Tooltip("云底高于地形表面的距离；树木和地标可自然穿出雾层。")]
        [Min(0.05f)] public float baseClearance = 0.45f;
        [Tooltip("镜头变平时额外抬高云层的距离；俯视时回落到基础高度。")]
        [Min(0f)] public float shallowViewLift = 0.85f;
        [Tooltip("没有任何可测量模型时的最低云底。")]
        [Min(0f)] public float fallbackBaseY = 2.2f;

        [Header("豆包云纹理（可选，留空则用纯色云）")]
        [Tooltip("俯视雪云表面纹理，按世界 XZ 平铺。")]
        public Texture2D surfaceTex;
        [Tooltip("絮状灰度噪声，用来把揭雾边缘揉散。")]
        public Texture2D erosionTex;
        [Min(0.02f)] public float surfaceTiling = 0.35f;
        [Min(0f)] public float driftSpeed = 0.015f;
        [Min(0.05f)] public float erosionTiling = 0.55f;
        [Range(0.01f, 0.5f)] public float edgeSoftness = 0.14f;

        [Header("云团变化")]
        [Min(0.5f)] public float horizontalScaleMin = 1.32f;
        [Min(0.5f)] public float horizontalScaleMax = 1.46f;
        [Min(0.3f)] public float heightScaleMin = 0.70f;
        [Min(0.3f)] public float heightScaleMax = 1.02f;

        public void Validate()
        {
            if (prefabs == null || prefabs.Length == 0)
                throw new InvalidOperationException("3D 战争云层缺少云团 prefab。");
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] == null)
                    throw new InvalidOperationException("3D 战争云层 prefab 有空槽：" + i);
                if (prefabs[i].GetComponentsInChildren<MeshFilter>(true).Length == 0)
                    throw new InvalidOperationException("云团 prefab 没有网格：" + prefabs[i].name);
            }
            if (cloudShader == null || !cloudShader.isSupported)
                throw new InvalidOperationException("3D 战争云层缺少受支持的着色器。");
            if (cellWidth <= 0f || cellDepth <= 0f || baseClearance < 0.05f || shallowViewLift < 0f)
                throw new InvalidOperationException("云层布局间距或云底安全距离无效。");
            if (horizontalScaleMax < horizontalScaleMin || heightScaleMax < heightScaleMin)
                throw new InvalidOperationException("云团缩放范围无效。");
        }
    }
}
