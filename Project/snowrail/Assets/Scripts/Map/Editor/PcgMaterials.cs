using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 材质库：地形 6 档 + 水面 4 档，全部建成**磁盘上的真资产**。
    /// 为什么不用 new Material 临时造：存 prefab / 存场景时临时材质会丢引用变洋红。
    /// </summary>
    public sealed class PcgMaterials
    {
        public const string Dir = "Assets/Materials/PCG";

        /// <summary>蒸汽软圆贴图（64×64 径向渐变，中心白不透明 → 边缘全透明）。和 .mat 放同一个目录</summary>
        public const string SteamTexPath = Dir + "/SteamSoft.png";

        /// <summary>地形类型基础色：山 / 雪原 / 平原 / 森林 / 湖底 / 河床</summary>
        private static readonly Color[] TerrainColors =
        {
            new Color(1f, 1f, 1f),               // 山：纯白（不再用灰蓝，灰就显脏）
            new Color(1f, 1f, 1f),               // 雪原：纯白
            new Color(1f, 1f, 1f),               // 平原：纯白
            new Color(1f, 1f, 1f),               // 森林：纯白 —— 大雪封山林下也是雪，森林靠树认，不靠地面
            new Color(0.180f, 0.330f, 0.345f),   // 湖底：青
            new Color(0.170f, 0.310f, 0.330f)    // 河床：更深一点的青
        };

        private static readonly Color[] IceColors =
        {
            new Color(0.165f, 0.520f, 0.620f, 1f),   // 敞水：亮松石（画面唯一高饱和）
            new Color(0.520f, 0.780f, 0.800f, 1f),   // 冰边
            new Color(0.830f, 0.910f, 0.930f, 0.72f),// 冰盖（半透明）
            new Color(0.925f, 0.945f, 0.955f, 0.90f) // 雪盖
        };

        public Material[] TerrainMats { get; private set; }
        public Material[] WaterKinds { get; private set; }

        /// <summary>地热蒸汽用的粒子材质（URP Particles/Unlit，半透明软圆贴图）</summary>
        public Material Steam { get; private set; }

        /// <summary>
        /// 确保材质都存在于磁盘并加载进内存。
        /// overwriteColors=false（生成地图时用）：**已存在**的材质不动颜色，
        ///   这样你在 Inspector 里手调的颜色不会被下次生成覆盖掉；
        /// overwriteColors=true（菜单「重置材质颜色」用）：用代码里的默认色强制刷一遍。
        /// </summary>
        public PcgMaterials EnsureAll(bool overwriteColors = false)
        {
            EnsureFolder();
            Shader terrShader = FindTerrainShader();
            TerrainMats = new Material[MapData.TerrainCount];
            for (int t = 0; t < TerrainMats.Length; t++)
            {
                bool created;
                Material m = LoadOrCreateTyped(Dir + "/Terrain_" + MapData.TerrainName(t) + ".mat", terrShader, out created);
                if (created || overwriteColors) m.SetColor("_BaseColor", TerrainColors[t]);
                if (t == 3)
                {
                    // 2026-10-25：森林地表改纯色。绿斑噪声贴图在航拍下会被读成"苔原"，
                    // 而森林的质感现在由树层给（几千棵低模针叶树）。这里顺手清掉旧引用。
                    m.SetTexture("_MainTex", null);
                }
                m.SetFloat("_AmbientBoost", 1.0f);
                m.SetFloat("_Cull", 2f);
                EditorUtility.SetDirty(m);
                TerrainMats[t] = m;
            }

            WaterKinds = new Material[MapData.IceKindCount];
            for (int k = 0; k < WaterKinds.Length; k++)
            {
                bool createdW;
                Material m = LoadOrCreate(Dir + "/Water_" + WaterLayer.IceName(k) + ".mat", out createdW);
                if (createdW || overwriteColors) m.SetColor("_BaseColor", IceColors[k]);
                m.SetFloat("_Smoothness", 0.72f);
                // 水面/水墙两面可见：Render Face = Both。水墙只发一组三角，靠这里开双面。
                m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                if (IceColors[k].a < 0.999f) MakeTransparent(m);
                EditorUtility.SetDirty(m);
                WaterKinds[k] = m;
            }

            AssetDatabase.SaveAssets();
            return this;
        }

        /// <summary>
        /// 建/取地热蒸汽材质。它必须是**磁盘上的真资产**（临时材质存场景会丢引用变洋红）。
        /// shader 优先 URP 粒子 Unlit；工程里没有就退回内置粒子 shader，再不行才用 Lit（最差也能看见）。
        /// </summary>
        public Material EnsureSteam()
        {
            EnsureFolder();
            bool created;
            Steam = LoadOrCreateTyped(Dir + "/Steam.mat", FindParticleShader(), out created);

            // ★ 2026-10-30 用户：「可以试试让喷出的气作为一个规则的正方形？」
            //   ⇒ 不给贴图。URP 粒子 Unlit 在 _BaseMap 为空时按纯白渲染，
            //     而 Billboard 渲染的就是一个四边形 ⇒ 每颗粒子就是一块边缘干净的方块，
            //     和这张硬边六棱柱地图的风格是一路的（柔和圆雾反而出戏）。
            //   想切回"柔和圆雾"：把 Assets/Materials/PCG/SteamSoft.png 拖到 Steam.mat 的 Base Map 即可。
            if (Steam.HasProperty("_BaseMap")) Steam.SetTexture("_BaseMap", null);
            if (Steam.HasProperty("_MainTex")) Steam.SetTexture("_MainTex", null);

            if (created)
            {
                Steam.SetColor("_BaseColor", new Color(0.96f, 0.98f, 1f, 0.80f));
                MakeTransparent(Steam);
            }
            // 浓度每代都兜一遍（2026-10-30：用户说"太淡"，底色 alpha 提到 0.80）
            if (Steam.HasProperty("_BaseColor"))
            {
                Color c = Steam.GetColor("_BaseColor");
                Steam.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.80f));
            }
            EditorUtility.SetDirty(Steam);
            AssetDatabase.SaveAssets();
            return Steam;
        }

        /// <summary>按指定 shader 取/建材质（换过 shader 的旧 .mat 会被就地改回来）</summary>
        private static Material LoadOrCreateTyped(string path, Shader shader, out bool created)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
                created = true;
                return m;
            }
            if (shader != null && m.shader != shader) m.shader = shader;
            created = false;
            return m;
        }

        private static Material LoadOrCreate(string path, out bool created)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) { created = false; return m; }
            m = new Material(FindLitShader());
            AssetDatabase.CreateAsset(m, path);
            created = true;
            return m;
        }

        /// <summary>URP Lit 切半透明：Surface=Transparent / Blend=Alpha / 队列 3000</summary>
        private static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static Shader FindTerrainShader()
        {
            Shader s = Shader.Find("Snowrail/TerrainFlat");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            return s;
        }

        private static Shader FindLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        /// <summary>粒子 shader：优先 URP 的 Particles/Unlit（这个工程是 URP 14），退回内置</summary>
        private static Shader FindParticleShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = FindLitShader();
            return s;
        }

        private static void EnsureFolder()
        {
            if (AssetDatabase.IsValidFolder(Dir)) return;
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            AssetDatabase.CreateFolder("Assets/Materials", "PCG");
        }
    }
}
