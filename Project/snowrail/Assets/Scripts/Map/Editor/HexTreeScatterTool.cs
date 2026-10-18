// =============================================================================
//  HexTreeScatterTool.cs —— 装饰层的编辑器入口
//
//  菜单 Tools ▸ Snowrail ▸ 装饰层 ▸ 生成装饰树
//    1) 在场景里找 HexGrid；
//    2) 在它下面建（或复用）一个 Decor_Trees 物体；
//    3) 把 Assets/Art/Decor/Trees 里的三张贴图做成 Snowrail/TreeBillboard 材质；
//    4) 调 HexTreeScatter.Rebuild() 把树烤成 mesh。
//
//  为什么要走菜单而不是直接改 SandboxMap.unity：
//    那个场景一次重序列化就是 4.8~5 万行 diff（工程红线）。走菜单只多一个物体 + 一个组件，
//    diff 小、能单独回退；不满意直接删掉 Decor_Trees 即可。
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEngine;

public static class HexTreeScatterTool
{
    private const string TexDir = "Assets/Art/Decor/Trees";
    private const string MatDir = "Assets/Materials/Decor";
    private const string HolderName = "Decor_Trees";

    [MenuItem("Tools/Snowrail/装饰层/生成装饰树")]
    public static void Build()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null)
        {
            Debug.LogError("[装饰树] 当前场景里没有 HexGrid，先打开 SandboxMap。");
            return;
        }

        Material[] mats = EnsureMaterials(3);
        if (mats == null) return;

        Transform holder = grid.transform.Find(HolderName);
        GameObject go;
        if (holder == null)
        {
            go = new GameObject(HolderName);
            go.transform.SetParent(grid.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "生成装饰树");
        }
        else
        {
            go = holder.gameObject;
        }

        HexTreeScatter scatter = go.GetComponent<HexTreeScatter>();
        if (scatter == null)
        {
            scatter = Undo.AddComponent<HexTreeScatter>(go);
        }
        scatter.variants = mats;
        scatter.Rebuild();

        EditorUtility.SetDirty(go);
        Selection.activeGameObject = go;
        Debug.Log("[装饰树] 完成。想重撒换 HexTreeScatter 上的 seed；想调密度改 snowCount / grassCount。", go);
    }

    /// <summary>把已经挂在场景里的 HexTreeScatter 参数刷成当前推荐值并重撒。
    /// 为什么要这个菜单：字段值一旦序列化进场景，改代码里的默认值对已有组件不生效，
    /// 只能靠这个一键刷（不用删树重建，也不会丢你已经调好的材质槽）。</summary>
    [MenuItem("Tools/Snowrail/装饰层/重置为推荐参数")]
    public static void ResetTuning()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null)
        {
            Debug.LogWarning("[装饰树] 场景里没有 HexGrid。");
            return;
        }

        Transform holder = grid.transform.Find(HolderName);
        if (holder == null)
        {
            Debug.LogWarning("[装饰树] 还没建过装饰树，先跑「生成装饰树」。");
            return;
        }

        HexTreeScatter s = holder.GetComponent<HexTreeScatter>();
        if (s == null)
        {
            Debug.LogWarning("[装饰树] 装饰树物体上没有 HexTreeScatter 组件。");
            return;
        }

        Undo.RecordObject(s, "重置装饰树参数");
        s.widthMin = 0.46f;
        s.widthMax = 0.72f;
        s.heightRatio = 1.45f;
        s.minDistance = 0.34f;
        s.cloudRadius = 1.05f;
        s.snowCount = 8;
        s.grassCount = 5;
        s.standardCount = 2;
        s.sink = 0.02f;
        s.sunDirection = new Vector3(0.35f, 0.80f, 0.45f);
        s.backShade = 0.72f;
        s.verticalShade = 0.22f;
        s.forestCoverage = 0.22f;
        s.forestPatchCells = 11f;
        s.forestEdge = 0.15f;
        s.forestCoreCount = 16;
        s.forestEdgeCount = 5;
        s.wildCount = 1;
        s.forestGroundRadius = 0.95f;
        s.treeFootRadius = 0.62f;
        EditorUtility.SetDirty(s);

        s.Rebuild();

        Selection.activeGameObject = holder.gameObject;
        Debug.Log("[装饰树] 参数已重置为推荐值并重撒（树宽 0.46~0.72 = 格宽 27%~42%，假明暗已开）。", s);
    }

    private const string Tree3DPath = "Assets/Models/Props/pine_snow.fbx";

    /// <summary>一键切到 3D 松树：自动把 mesh / 材质填进组件再重撒。
    /// 为什么要这个菜单：3D 模式要手动拖两个资产槽，漏填就静默跑回面片模式，很难发现。</summary>
    [MenuItem("Tools/Snowrail/装饰层/用 3D 松树（自动填好并重撒）")]
    public static void Use3DTrees()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null)
        {
            Debug.LogError("[装饰树·3D] 当前场景没有 HexGrid，先打开 SandboxMap。");
            return;
        }

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(Tree3DPath);
        Mesh mesh = null;
        Material mat = null;
        foreach (Object o in assets)
        {
            if (mesh == null && o is Mesh) mesh = (Mesh)o;
            if (mat == null && o is Material) mat = (Material)o;
        }

        if (mesh == null || mat == null)
        {
            Debug.LogError("[装饰树·3D] " + Tree3DPath + " 里没找到 mesh 或材质。模型没导入完的话 Ctrl+R 刷新一下再点。");
            return;
        }

        Transform holder = grid.transform.Find(HolderName);
        GameObject go;
        if (holder == null)
        {
            go = new GameObject(HolderName);
            go.transform.SetParent(grid.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "生成装饰树");
        }
        else
        {
            go = holder.gameObject;
        }

        HexTreeScatter s = go.GetComponent<HexTreeScatter>();
        if (s == null) s = Undo.AddComponent<HexTreeScatter>(go);

        Undo.RecordObject(s, "切换到 3D 松树");
        s.treeMesh = mesh;
        s.treeMaterial = mat;
        s.treeHeight = 1.2f;
        s.densityScale3D = 0.8f;
        s.splitByChunk = true;
        s.mergeBlockCells = 4;

        // 森林分布 + LOD 的推荐起点：看起来三成地块是林地，林地核心每格 16 棵，拉远到一格不足 30 像素换林冠色块
        s.forestCoverage = 0.22f;
        s.forestPatchCells = 11f;
        s.forestSeed = 7788;
        s.forestEdge = 0.15f;
        s.forestCoreCount = 16;
        s.forestEdgeCount = 5;
        s.wildCount = 1;
        s.enableLod = false;          // 先不做 LOD：编辑时 Scene 相机离得远会把树整片关掉，看着像「树没了」
        s.lodHideCellPixels = 30f;
        s.lodHysteresis = 6f;
        s.enableForestGround = true;
        s.forestGroundRadius = 0.95f;

        Material canopy = EnsureCanopyMaterial();
        if (canopy != null)
        {
            s.canopyMaterial = canopy;
            s.forestGroundMaterial = canopy;   // 地面绿跟着林子走，和林冠同一色
        }

        Material[] variantMats = Ensure3DVariantMaterials(mat);
        if (variantMats != null && variantMats.Length > 0) s.treeVariantMaterials = variantMats;

        Material foot = EnsureFlatMaterial("Tree3DFoot.mat", new Color(0.090f, 0.130f, 0.115f, 1f), "树脚接触片");
        if (foot != null) s.treeFootMaterial = foot;

        // 树脚六边形片：三档深浅，按「这一格实际种了几棵树 / 这格的目标树数」自动选档，
        // 于是「林子越密、地面越暗」是画出来的，而不是靠圆片重叠叠出来的。
        Material[] footTiers = EnsureFootTierMaterials();
        if (footTiers != null && footTiers.Length > 0) s.treeFootMaterials = footTiers;

        // 林地预览：调参时先把「哪些格算林地」画出来，不然全靠猜
        Material preview = EnsureFlatMaterial("ForestPreview.mat", new Color(0.95f, 0.85f, 0.20f, 1f), "林地预览");
        if (preview != null) s.forestPreviewMaterial = preview;

        EditorUtility.SetDirty(s);

        s.Rebuild();
        EditorUtility.SetDirty(go);
        Selection.activeGameObject = go;
        Debug.Log("[装饰树·3D] 已切到 3D 松树：一棵 " + (mesh.triangles.Length / 3)
                  + " 三角面，按 Chunk 合成一份 mesh。", go);
    }

    /// <summary>找到场景里的装饰树组件（挂在 HexGrid 下名为 Decor_Trees 的物体上）。</summary>
    private static HexTreeScatter FindScatter()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null)
        {
            Debug.LogWarning("[装饰树] 场景里没有 HexGrid。");
            return null;
        }

        Transform holder = grid.transform.Find(HolderName);
        if (holder == null)
        {
            Debug.LogWarning("[装饰树] 还没建过装饰树，先跑「生成装饰树」。");
            return null;
        }

        HexTreeScatter s = holder.GetComponent<HexTreeScatter>();
        if (s == null) Debug.LogWarning("[装饰树] 装饰树物体上没有 HexTreeScatter 组件。");
        return s;
    }

    [MenuItem("Tools/Snowrail/装饰层/预览林地格子")]
    public static void PreviewForest()
    {
        HexTreeScatter s = FindScatter();
        if (s == null) return;

        Material preview = EnsureFlatMaterial("ForestPreview.mat", new Color(0.95f, 0.85f, 0.20f, 1f), "林地预览");
        if (preview != null) s.forestPreviewMaterial = preview;
        EditorUtility.SetDirty(s);

        s.BuildForestPreview();
        EditorUtility.SetDirty(s);
    }

    [MenuItem("Tools/Snowrail/装饰层/清除林地预览")]
    public static void ClearPreview()
    {
        HexTreeScatter s = FindScatter();
        if (s == null) return;
        s.ClearForestPreview();
        EditorUtility.SetDirty(s);
        Debug.Log("[林地预览] 已清除。", s);
    }

    [MenuItem("Tools/Snowrail/装饰层/删掉装饰树")]
    public static void Remove()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null) return;
        Transform holder = grid.transform.Find(HolderName);
        if (holder == null)
        {
            Debug.Log("[装饰树] 场景里没有 " + HolderName + "。");
            return;
        }
        Undo.DestroyObjectImmediate(holder.gameObject);
        Debug.Log("[装饰树] 已删除 " + HolderName + "。");
    }

    [MenuItem("Tools/Snowrail/装饰层/诊断：打印树/地面/格子的 Y")]
    public static void DiagnoseY()
    {
        HexGrid grid = Object.FindObjectOfType<HexGrid>();
        if (grid == null) { Debug.LogError("[诊断] 没有 HexGrid，先打开 SandboxMap。"); return; }

        HexTile[] tiles = Object.FindObjectsOfType<HexTile>();
        if (tiles == null || tiles.Length == 0) { Debug.LogError("[诊断] 场景里没有 HexTile。"); return; }

        float tMin = float.MaxValue, tMax = float.MinValue;
        int fowOn = 0, tileChildBelow = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            float y = tiles[i].transform.position.y;
            if (y < tMin) tMin = y;
            if (y > tMax) tMax = y;
            if (tiles[i].fow != null && tiles[i].fow.activeSelf) fowOn++;
            if (tiles[i].tile != null && tiles[i].tile.transform.position.y < y - 0.06f) tileChildBelow++;
        }

        var sb = new System.Text.StringBuilder();
        sb.Append("[诊断] HexTile ").Append(tiles.Length).Append(" 个，y 范围 [")
          .Append(tMin.ToString("F3")).Append(", ").Append(tMax.ToString("F3")).Append("]；")
          .Append("fow 开着的 ").Append(fowOn).Append(" 个；")
          .Append("tile 子物体比根低 0.06 以上的 ").Append(tileChildBelow).Append(" 个\n");

        Transform holder = grid.transform.Find(HolderName);
        if (holder == null)
        {
            sb.Append("[诊断] 场景里没有 ").Append(HolderName).Append("。");
            Debug.Log(sb.ToString(), grid);
            return;
        }

        int childCount = holder.childCount;
        for (int i = 0; i < childCount && i < 40; i++)
        {
            Transform c = holder.GetChild(i);
            Renderer r = c.GetComponent<Renderer>();
            string line = "  " + c.name + "  y=" + c.position.y.ToString("F3");
            if (r != null) line += "  boundsY[" + r.bounds.min.y.ToString("F3") + ", " + r.bounds.max.y.ToString("F3") + "]";
            sb.Append(line).Append("\n");
        }
        if (childCount > 40) sb.Append("  ...（还有 ").Append(childCount - 40).Append(" 个）\n");

        sb.Append("[诊断] 对照：随便挑一格 HexTile 的 y = ").Append(tiles[0].transform.position.y.ToString("F3"))
          .Append("，它下面 tile 子物体 y = ")
          .Append(tiles[0].tile != null ? tiles[0].tile.transform.position.y.ToString("F3") : "null");
        Debug.Log(sb.ToString(), holder.gameObject);
    }

    /// <summary>林冠 / 林地地面片材质：贴地的深绿，让「绿」跟着林子走而不是跟着草地类型走。
    /// 必须双面（_Cull = 0），否则圆片绕序反了就会被剔掉、远看直接消失。</summary>
    private static Material EnsureCanopyMaterial()
    {
        return EnsureFlatMaterial("TreeCanopy.mat", new Color(0.290f, 0.450f, 0.340f, 1f), "林冠层");
    }

    /// <summary>建一个贴地纯色材质（URP Unlit、双面、无高光）。林冠片和树脚接触片共用一份逻辑。</summary>
    private static Material EnsureFlatMaterial(string fileName, Color c, string label)
    {
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Materials/Decor"));

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            Debug.LogWarning("[装饰树] 找不到 unlit shader，" + label + " 不建（远看会没有东西替代树）。");
            return null;
        }

        string path = MatDir + "/" + fileName;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    /// <summary>3D 树的三档色调变体。同一张贴图靠 _BaseColor 乘出层次 ——
    /// URP Lit 的 _BaseColor 本来就乘在 _BaseMap 上，所以不用重做贴图、也不用写自定义 shader。
    /// 三档一起轮换，远看才不是「一地同色小黑点」。</summary>
    private static Material[] Ensure3DVariantMaterials(Material baseMat)
    {
        if (baseMat == null) return null;

        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Materials/Decor"));

        Color[] tints =
        {
            new Color(1.00f, 1.00f, 1.00f, 1f),   // A 原色
            new Color(0.78f, 0.90f, 0.96f, 1f),   // B 更冷、压暗（阴影里的树）
            new Color(1.26f, 1.18f, 1.02f, 1f),   // C 更亮、微暖（向阳的树）
        };

        Material[] result = new Material[tints.Length];
        for (int i = 0; i < tints.Length; i++)
        {
            string letter = ((char)('A' + i)).ToString();
            string path = MatDir + "/Tree3D_" + letter + ".mat";

            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(baseMat);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.shader != baseMat.shader) m.shader = baseMat.shader;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tints[i]);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tints[i]);

            EditorUtility.SetDirty(m);
            result[i] = m;
        }

        AssetDatabase.SaveAssets();
        return result;
    }

    /// <summary>树脚六边形片的三档材质：浅 / 中 / 深。颜色越深 = 这一格的树越密。</summary>
    private static Material[] EnsureFootTierMaterials()
    {
        Color[] tiers =
        {
            new Color(0.430f, 0.490f, 0.450f, 1f),   // 浅：荒野零星几棵，只求把枝缝的白点压掉一点
            new Color(0.265f, 0.350f, 0.300f, 1f),   // 中：林子边缘
            new Color(0.135f, 0.210f, 0.175f, 1f),   // 深：林地核心，密不透风
        };

        Material[] result = new Material[tiers.Length];
        for (int i = 0; i < tiers.Length; i++)
        {
            result[i] = EnsureFlatMaterial("TreeFoot_" + (char)('A' + i) + ".mat", tiers[i], "树脚六边形片 " + i);
        }
        return result;
    }

    private static readonly string[] Textures = { "tree_a.png", "tree_b.png", "tree_c.png" };

    private static Material[] EnsureMaterials(int count)
    {
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Materials/Decor"));

        Shader shader = Shader.Find("Snowrail/TreeBillboard");
        if (shader == null)
        {
            Debug.LogError("[装饰树] 找不到 Shader Snowrail/TreeBillboard，确认 Assets/Shaders/HexTreeBillboard.shader 已导入。");
            return null;
        }

        Material[] result = new Material[count];
        for (int i = 0; i < count; i++)
        {
            string letter = ((char)('A' + i)).ToString();
            string matPath = MatDir + "/TreeDecor_" + letter + ".mat";
            string texPath = TexDir + "/" + Textures[i % Textures.Length];

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                Debug.LogError("[装饰树] 找不到贴图 " + texPath);
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.SetTexture("_MainTex", tex);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                mat.SetTexture("_MainTex", tex);
                EditorUtility.SetDirty(mat);
            }
            result[i] = mat;
        }

        AssetDatabase.SaveAssets();
        return result;
    }
}
