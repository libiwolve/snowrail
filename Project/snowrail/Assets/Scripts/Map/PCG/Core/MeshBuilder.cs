using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 攒网格的通用积木。一个实例攒一块 mesh，所有"加几何"的动作都收在这里，
    /// 于是 Layer 只负责"决定加什么"，不负责索引计算和顶点顺序。
    ///
    /// ★绕序纪律：Unity 正面 = 从外面看顺时针。所以
    ///   - 水平面朝上：Cross(a-center, b-center) 得到 -Y ⇒ 要反着写 (center, b, a)
    ///   - 侧面朝外：同理要反着写
    /// 绕序错了不会报错，只会被背面剔除（看着像"没画"）。
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>(4096);
        private readonly List<int> _tris = new List<int>(8192);
        private readonly List<Color32> _cols = new List<Color32>(4096);
        private Color32 _tint = new Color32(255, 255, 255, 255);
        private readonly List<Vector2> _uvs = new List<Vector2>(4096);

        /// <summary>UV 用世界 XZ 直接平铺（沙盘没有"贴图边界"，纹理不需要对格）</summary>
        private const float UvScale = 0.28f;

        public int VertexCount { get { return _verts.Count; } }
        public int TriangleCount { get { return _tris.Count / 3; } }
        public bool IsEmpty { get { return _tris.Count == 0; } }

        /// <summary>一个六棱柱：顶面（中心扇）+ 只画【露出来的】侧壁，没有底盖（看不到）</summary>
        public void AddHexPrism(float cx, float cz, float topY, float bottomY, float radius)
        {
            AddHexPrism(cx, cz, topY, bottomY, radius, null);
        }

        /// <summary>
        /// 带邻居高度约束的六棱柱。
        /// <paramref name="edgeFloor"/> 长度 6：第 k 条边往下只画到该高度（通常是邻居的格顶）。
        /// 邻居同高时这条边整块跳过 —— 否则每个格子都是一圈深色侧壁，
        /// 远看就是"每格描了个黑边"（2026-10-23 用户实测反馈）。null = 六条边都画到底。
        /// </summary>
        public void AddHexPrism(float cx, float cz, float topY, float bottomY, float radius, float[] edgeFloor)
        {
            int center = _verts.Count;
            Push(new Vector3(cx, topY, cz));

            int top = _verts.Count;
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = Corner(cx, cz, k, radius);
                Push(new Vector3(p.x, topY, p.z));
            }

            for (int k = 0; k < 6; k++)
            {
                int a = top + k;
                int b = top + (k + 1) % 6;
                _tris.Add(center); _tris.Add(b); _tris.Add(a);   // 顶面朝上
            }

            for (int k = 0; k < 6; k++)
            {
                float floorY = bottomY;
                if (edgeFloor != null && k < edgeFloor.Length) floorY = Mathf.Max(bottomY, edgeFloor[k]);
                if (floorY >= topY - 1e-4f) continue;            // 被邻居挡住，这条墙根本不用画

                Vector3 pa = Corner(cx, cz, k, radius);
                Vector3 pb = Corner(cx, cz, (k + 1) % 6, radius);

                int ta = _verts.Count;
                PushSide(new Vector3(pa.x, topY, pa.z));
                PushSide(new Vector3(pb.x, topY, pb.z));
                int ba = _verts.Count;
                PushSide(new Vector3(pa.x, floorY, pa.z));
                PushSide(new Vector3(pb.x, floorY, pb.z));

                _tris.Add(ta); _tris.Add(ba + 1); _tris.Add(ba);      // 侧壁朝外
                _tris.Add(ta); _tris.Add(ta + 1); _tris.Add(ba + 1);
            }
        }

        /// <summary>一条水平面带：从 (x1,z1,y1) 到 (x2,z2,y2)，两端各宽 w1/w2</summary>
        public void AddQuad(float x1, float z1, float y1, float x2, float z2, float y2, float w1, float w2)
        {
            float dx = x2 - x1, dz = z2 - z1;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6f) { dx = 0f; dz = 1f; len = 1f; }
            float px = -dz / len, pz = dx / len;

            int b = _verts.Count;
            Push(new Vector3(x1 + px * w1, y1, z1 + pz * w1));
            Push(new Vector3(x1 - px * w1, y1, z1 - pz * w1));
            Push(new Vector3(x2 + px * w2, y2, z2 + pz * w2));
            Push(new Vector3(x2 - px * w2, y2, z2 - pz * w2));
            _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 1);
            _tris.Add(b + 1); _tris.Add(b + 2); _tris.Add(b + 3);
        }

        /// <summary>
        /// 一段竖直水墙：沿 (px,pz) 方向横跨 2w 宽，从 yTop 竖到 yBot。
        /// 只发一组三角——两面可见靠材质的 Render Face = Both。
        /// </summary>
        public void AddWall(float x, float z, float yTop, float yBot, float w, float px, float pz)
        {
            int b = _verts.Count;
            Push(new Vector3(x - px * w, yTop, z - pz * w));
            Push(new Vector3(x + px * w, yTop, z + pz * w));
            Push(new Vector3(x - px * w, yBot, z - pz * w));
            Push(new Vector3(x + px * w, yBot, z + pz * w));
            _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 1);
            _tris.Add(b + 1); _tris.Add(b + 2); _tris.Add(b + 3);
        }

        /// <summary>一片水平六边形（薄冰/水面圆盘），朝上</summary>
        public void AddHexDisc(float cx, float y, float cz, float radius)
        {
            int center = _verts.Count;
            Push(new Vector3(cx, y, cz));

            int ring = _verts.Count;
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = Corner(cx, cz, k, radius);
                Push(new Vector3(p.x, y, p.z));
            }

            for (int k = 0; k < 6; k++)
            {
                _tris.Add(center);
                _tris.Add(ring + (k + 1) % 6);
                _tris.Add(ring + k);
            }
        }

        /// <summary>直接塞一个三角形（绕序由调用方负责：正面 = 从外面看顺时针）</summary>
        public void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = _verts.Count;
            Push(a); Push(b); Push(c);
            _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
        }

        /// <summary>给接下来 push 的顶点指定颜色（同一格统一一个值 => 格内不花）</summary>
        public void Tint(Color32 c) { _tint = c; }

        // 侧壁：压暗 16% 并偏冷，让每级台阶像一层沉积岩（2026-10-27 豆包评审的第 2 条）。
        // 高差只有 1.2 世界单位，侧壁很窄，不会变成写实 3D；但一圈暗面足以把"层理"读出来。
        private void PushSide(Vector3 v)
        {
            Color32 keep = _tint;
            _tint = new Color32(
                (byte)Mathf.Clamp(keep.r * 0.84f, 0f, 255f),
                (byte)Mathf.Clamp(keep.g * 0.85f, 0f, 255f),
                (byte)Mathf.Clamp(keep.b * 0.93f, 0f, 255f),
                keep.a);
            Push(v);
            _tint = keep;
        }

        private void Push(Vector3 v)
        {
            _verts.Add(v);
            _cols.Add(_tint);
            _uvs.Add(new Vector2(v.x * UvScale, v.z * UvScale));
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(_verts);
            mesh.SetUVs(0, _uvs);
            if (_cols.Count == _verts.Count) mesh.SetColors(_cols);
            // ★ 一次攒超过 65535 个顶点时必须切 32 位索引，否则索引回绕、三角形乱连
            //   （表现为整片"长丝线/尖刺"乱射，2026-10-26 灌木层实测）
            if (_verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>pointy-top 六边形第 k 个角</summary>
        public static Vector3 Corner(float cx, float cz, int k, float radius)
        {
            float a = Mathf.Deg2Rad * (60f * k + 30f);
            return new Vector3(cx + radius * Mathf.Cos(a), 0f, cz + radius * Mathf.Sin(a));
        }
    }
}
