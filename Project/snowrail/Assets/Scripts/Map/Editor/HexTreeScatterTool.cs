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
