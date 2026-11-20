using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 把 Blender 云团合并为少量分块网格。迷雾规则只提供覆盖度纹理，
    /// 本类只负责模型布局、云底高度、材质和运行时网格生命周期。
    /// </summary>
    public sealed class ExpeditionCloudLayer
    {
        private sealed class SourceMesh
        {
            public Vector3[] vertices;
            public Vector3[] normals;
            public int[] triangles;
        }

        private sealed class Chunk
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<int> triangles = new List<int>();
        }

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private GameObject _root;
        private Material _material;
        private ExpeditionCloudArt _art;
        private Texture2D _heightTexture;
        private float _buildBaseY;
        private MapData _mapData;
        private Transform _worldRoot;

        public float CeilingY { get; private set; }
        public float BaseY { get; private set; }
        public float ViewPitch { get; private set; }
        public float AngleLift { get; private set; }
        public string CeilingRenderer { get; private set; }
        public int CloudCount { get; private set; }
        public int ChunkCount { get; private set; }
        public int TriangleCount { get; private set; }
        public bool HasVisual => _root != null;
        public GameObject Root => _root;

        public void Build(Transform owner, float mapWidth, float mapLength, float mapCenterZ,
                          Texture2D coverage, int renderQueue, Color color, Color shadow,
                          float opacity, ExpeditionCloudArt overrideArt, MapData mapData,
                          Transform worldRoot, float viewPitch)
        {
            Clear();
            _mapData = mapData;
            _worldRoot = worldRoot;
            _art = overrideArt != null
                ? overrideArt
                : Resources.Load<ExpeditionCloudArt>("Expedition/WarClouds");
            if (_art == null)
                throw new MissingReferenceException("缺少 Resources/Expedition/WarClouds 3D 云层配置。");
            _art.Validate();
            if (coverage == null)
                throw new MissingReferenceException("3D 云层缺少揭雾覆盖度纹理。");

            if (_mapData != null && _worldRoot != null)
            {
                var terrainTop = _worldRoot.TransformPoint(new Vector3(0f, _mapData.MaxHeight, 0f));
                CeilingY = owner.InverseTransformPoint(terrainTop).y;
                CeilingRenderer = "MapData.MaxHeight";
            }
            else
            {
                float worldCeiling = MeasureCeiling(owner, out string highest);
                CeilingY = owner.InverseTransformPoint(new Vector3(owner.position.x, worldCeiling, owner.position.z)).y;
                CeilingRenderer = highest;
            }
            UpdateBaseForPitch(viewPitch, false);
            _buildBaseY = BaseY;

            Transform parent = owner.Find("[PCG Generated]");
            _root = new GameObject("FogOfWar_Clouds");
            _root.transform.SetParent(parent != null ? parent : owner, false);

            _material = new Material(_art.cloudShader) { name = "PCG_WarClouds_Volume" };
            _material.SetTexture("_FogTex", coverage);
            _material.SetVector("_MapRect", new Vector4(
                -mapWidth * 0.5f, mapCenterZ - mapLength * 0.5f, mapWidth, mapLength));
            _material.SetColor("_FogColor", color);
            _material.SetColor("_FogShadow", shadow);
            _material.SetFloat("_FogOpacity", opacity);
            _heightTexture = BuildHeightTexture(mapWidth, mapLength, mapCenterZ);
            _material.SetTexture("_HeightTex", _heightTexture);
            _material.SetFloat("_HasHeightTex", _heightTexture != null ? 1f : 0f);
            if (_art.surfaceTex != null) _material.SetTexture("_CloudTex", _art.surfaceTex);
            if (_art.erosionTex != null) _material.SetTexture("_ErosionTex", _art.erosionTex);
            _material.SetFloat("_CloudTiling", _art.surfaceTiling);
            _material.SetFloat("_DriftSpeed", _art.driftSpeed);
            _material.SetFloat("_ErosionTiling", _art.erosionTiling);
            _material.SetFloat("_EdgeSoftness", _art.edgeSoftness);
            _material.renderQueue = renderQueue;

            var sources = LoadSources(_art.prefabs);
            var chunks = new Dictionary<Vector2Int, Chunk>();
            int columns = Mathf.CeilToInt(mapWidth / _art.cellWidth) + 1;
            int rows = Mathf.CeilToInt(mapLength / _art.cellDepth) + 1;
            var random = new System.Random(_art.layoutSeed);

            for (int iz = -1; iz <= rows; iz++)
            {
                for (int ix = -1; ix <= columns; ix++)
                {
                    float x = -mapWidth * 0.5f + ix * _art.cellWidth;
                    float z = mapCenterZ - mapLength * 0.5f + iz * _art.cellDepth;
                    x += ((float)random.NextDouble() - 0.5f) * _art.cellWidth * _art.positionJitter;
                    z += ((float)random.NextDouble() - 0.5f) * _art.cellDepth * _art.positionJitter;
                    float yaw = (float)random.NextDouble() * 360f;
                    float horizontal = Mathf.Lerp(_art.horizontalScaleMin, _art.horizontalScaleMax,
                        (float)random.NextDouble());
                    float height = Mathf.Lerp(_art.heightScaleMin, _art.heightScaleMax,
                        (float)random.NextDouble());
                    float lift = (float)random.NextDouble() * 0.10f;
                    var source = sources[random.Next(sources.Count)];
                    var key = new Vector2Int(
                        Mathf.FloorToInt((float)ix / _art.chunkCells),
                        Mathf.FloorToInt((float)iz / _art.chunkCells));
                    if (!chunks.TryGetValue(key, out Chunk chunk))
                    {
                        chunk = new Chunk();
                        chunks.Add(key, chunk);
                    }
                    Append(chunk, source, new Vector3(x, BaseY + lift, z),
                        Quaternion.Euler(0f, yaw, 0f), new Vector3(horizontal, height, horizontal));
                    CloudCount++;
                }
            }

            foreach (var pair in chunks) CreateChunk(pair.Key, pair.Value);
            ChunkCount = chunks.Count;
            Debug.Log("[云层] Blender 云团=" + CloudCount + "，分块=" + ChunkCount
                + "，三角面=" + TriangleCount + "，地形高程=" + CeilingY.ToString("F3")
                + "（" + CeilingRenderer + "），视角=" + ViewPitch.ToString("F1")
                + "°，抬升=" + AngleLift.ToString("F2") + "，云底 Y=" + BaseY.ToString("F3")
                + "，地形高度贴图=" + (_heightTexture != null ? "已接入" : "平面兜底") + "。", owner);
        }

        private Texture2D BuildHeightTexture(float mapWidth, float mapLength, float mapCenterZ)
        {
            if (_mapData == null || _mapData.Cells == null || _mapData.Cells.Length == 0) return null;

            int width = Mathf.Clamp(_mapData.Cols * 4, 32, 256);
            int height = Mathf.Clamp(_mapData.Rows * 4, 24, 192);
            var pixels = new float[width * height];
            for (int y = 0; y < height; y++)
            {
                float worldZ = mapCenterZ - mapLength * 0.5f + (y + 0.5f) / height * mapLength;
                for (int x = 0; x < width; x++)
                {
                    float worldX = -mapWidth * 0.5f + (x + 0.5f) / width * mapWidth;
                    float localX = worldX;
                    float localZ = worldZ - mapCenterZ;
                    if (_worldRoot != null)
                    {
                        Vector3 local = _worldRoot.InverseTransformPoint(new Vector3(worldX, 0f, worldZ));
                        localX = local.x;
                        localZ = local.z;
                    }

                    float localHeight = ExpeditionWorldBuilder.HeightAt(_mapData, localX, localZ);
                    pixels[y * width + x] = _worldRoot != null
                        ? _worldRoot.TransformPoint(new Vector3(localX, localHeight, localZ)).y
                        : localHeight;
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RFloat, false, true)
            {
                name = "ExpeditionFogTerrainHeight",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            return texture;
        }

        public void SetViewPitch(float pitch)
        {
            if (!HasVisual || Mathf.Abs(pitch - ViewPitch) < 0.05f) return;
            UpdateBaseForPitch(pitch, true);
        }

        private void UpdateBaseForPitch(float pitch, bool moveRoot)
        {
            ViewPitch = Mathf.Clamp(pitch, 0f, 89f);
            float shallow = Mathf.InverseLerp(76f, 42f, ViewPitch);
            AngleLift = _art.shallowViewLift * shallow;
            float terrainClearance = CeilingY + _art.baseClearance + AngleLift;
            BaseY = _mapData != null && _worldRoot != null
                ? terrainClearance
                : Mathf.Max(_art.fallbackBaseY, terrainClearance);
            if (moveRoot && _root != null)
            {
                var position = _root.transform.localPosition;
                position.y = BaseY - _buildBaseY;
                _root.transform.localPosition = position;
            }
        }

        public bool RequiresHigherBase(Transform owner)
        {
            return HasVisual && _mapData == null && MeasureCeiling(owner, out _) > CeilingY + 0.01f;
        }

        public float MeasureCeiling(Transform owner, out string highest)
        {
            float ceiling = 0f;
            highest = "无 Renderer";
            var renderers = owner.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null) continue;
                if (_root != null && renderer.transform.IsChildOf(_root.transform)) continue;
                if (renderer.name.StartsWith("FogOfWar_", System.StringComparison.Ordinal)) continue;
                if (renderer.bounds.max.y > ceiling)
                {
                    ceiling = renderer.bounds.max.y;
                    highest = renderer.name;
                }
            }
            return ceiling;
        }

        private static List<SourceMesh> LoadSources(GameObject[] prefabs)
        {
            var result = new List<SourceMesh>();
            for (int i = 0; i < prefabs.Length; i++)
            {
                var filters = prefabs[i].GetComponentsInChildren<MeshFilter>(true);
                for (int j = 0; j < filters.Length; j++)
                {
                    Mesh mesh = filters[j].sharedMesh;
                    if (mesh == null || !mesh.isReadable)
                        throw new MissingReferenceException("云团网格缺失或未开启 Read/Write：" + prefabs[i].name);
                    // prefab 根已在原点，保留 FBX 的 Z-up → Y-up 轴向转换。
                    Matrix4x4 matrix = filters[j].transform.localToWorldMatrix;
                    var srcVertices = mesh.vertices;
                    var srcNormals = mesh.normals;
                    var vertices = new Vector3[srcVertices.Length];
                    var normals = new Vector3[srcVertices.Length];
                    for (int k = 0; k < srcVertices.Length; k++)
                    {
                        vertices[k] = matrix.MultiplyPoint3x4(srcVertices[k]);
                        normals[k] = srcNormals.Length == srcVertices.Length
                            ? matrix.MultiplyVector(srcNormals[k]).normalized
                            : Vector3.up;
                    }
                    result.Add(new SourceMesh
                    {
                        vertices = vertices,
                        normals = normals,
                        triangles = mesh.triangles
                    });
                }
            }
            return result;
        }

        private static void Append(Chunk chunk, SourceMesh source, Vector3 position,
                                   Quaternion rotation, Vector3 scale)
        {
            int offset = chunk.vertices.Count;
            for (int i = 0; i < source.vertices.Length; i++)
            {
                chunk.vertices.Add(position + rotation * Vector3.Scale(source.vertices[i], scale));
                var normal = new Vector3(
                    source.normals[i].x / scale.x,
                    source.normals[i].y / scale.y,
                    source.normals[i].z / scale.z).normalized;
                chunk.normals.Add(rotation * normal);
            }
            for (int i = 0; i < source.triangles.Length; i++)
                chunk.triangles.Add(offset + source.triangles[i]);
        }

        private void CreateChunk(Vector2Int key, Chunk data)
        {
            var mesh = new Mesh { name = "WarCloudChunk_" + key.x + "_" + key.y };
            if (data.vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.vertices);
            mesh.SetNormals(data.normals);
            mesh.SetTriangles(data.triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            TriangleCount += data.triangles.Count / 3;

            var go = new GameObject(mesh.name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            // 云层不投影、不接收阴影：否则 624 块云在阴影图上互相/投射出斑点，看起来像脏雪。
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear()
        {
            for (int i = 0; i < _meshes.Count; i++)
                if (_meshes[i] != null) DestroyObject(_meshes[i]);
            _meshes.Clear();
            if (_material != null) DestroyObject(_material);
            _material = null;
            if (_heightTexture != null) DestroyObject(_heightTexture);
            _heightTexture = null;
            if (_root != null) DestroyObject(_root);
            _root = null;
            CloudCount = 0;
            ChunkCount = 0;
            TriangleCount = 0;
            _mapData = null;
            _worldRoot = null;
            AngleLift = 0f;
        }

        private static void DestroyObject(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }
    }
}
