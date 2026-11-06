#!/usr/bin/env python3
# =============================================================================
#  scan_art.py —— 美术资源盘点：哪些在用、哪些没被引用
#  位置：Tools/ArtAudit/scan_art.py（仓库内，随 PR 一起提交，方便队友复跑）
#
#  判定规则（保守）：
#    1. 在 `_UnusedArt/` 下 → 已归档（未使用）；
#    2. 被 场景(.unity) / 预制体(.prefab) / 材质(.mat) / 资源(.asset) 按 **GUID** 引用 → 在用；
#    3. 在 `Resources/` 下（运行时按名加载）→ 在用；
#    4. 代码里出现字面文件名 `"Foo.png"` / `"Foo.fbx"`（含扩展名）→ 在用（工具/编辑器脚本按路径加载）；
#    5. 只剩文档提到 → 文档引用（保留，不算在用）；
#    6. 其余 → 未使用。
#
#  用法：
#    python3 Tools/ArtAudit/scan_art.py                        # 打印汇总
#    python3 Tools/ArtAudit/scan_art.py --csv Docs/美术资源清单.csv
#    python3 Tools/ArtAudit/scan_art.py --doc Docs/美术资源清单.md
# =============================================================================
import argparse
import csv
import os
import re
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))      # 仓库根（GamePrototype/snowrail）
ASSETS = os.path.join(ROOT, "Project", "snowrail", "Assets")
ARCHIVE_PREFIX = "_UnusedArt/"

ART_EXT = {".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff", ".exr", ".hdr",
           ".fbx", ".obj", ".glb", ".gltf", ".blend"}
TEXT_EXT = {".unity", ".prefab", ".mat", ".asset", ".anim", ".controller", ".overrideController",
            ".shadergraph", ".shadersubgraph", ".renderTexture", ".physicMaterial", ".spriteatlas",
            ".lighting", ".json", ".txt", ".md", ".cs", ".uxml", ".uss", ".shader", ".hlsl"}
DOC_EXT = {".md", ".txt"}
SCENE_REF_EXT = {".unity", ".prefab", ".mat", ".asset", ".anim", ".controller", ".overrideController"}
SKIP_DIRS = {"Library", "Temp", "Logs", "obj", ".git", "UserSettings", "Builds", "Build"}

GUID_RE = re.compile(r"\b([0-9a-f]{32})\b")
META_GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")

# 归档分组说明（原路径前缀 → 为什么归档）
ARCHIVE_REASONS = [
    ("Textures/Exploration/Terrain/", "旧 C 版冷调套图（迭代备份）"),
    ("Textures/Exploration/Terrain_B/", "旧 B 版套图（迭代备份）"),
    ("Textures/Exploration/TerrainAgnes/", "Agnes 生图试验套图"),
    ("Textures/Exploration/TerrainInk/", "墨线试验套图"),
    ("Textures/Exploration/TerrainUnified/", "统一风格试验套图"),
    ("Textures/Exploration/MapParchment.jpg", "旧羊皮纸底图（已被 ParchmentBase_Cool 取代）"),
    ("Art/Meshes/DoorCurtain.fbx", "无任何场景/预制体引用的网格"),
    ("Models/HY3D/", "Hyper3D 试生成资产（未接入）"),
    ("Models/ExpeditionMap/ExpeditionMap.glb", "与同名 .fbx 重复的格式（工程用 .fbx）"),
]


def walk():
    art, text = [], []
    for dirpath, dirnames, filenames in os.walk(ASSETS):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for fn in filenames:
            if fn == ".DS_Store":
                continue
            full = os.path.join(dirpath, fn)
            ext = os.path.splitext(fn)[1].lower()
            if ext == ".meta":
                continue
            if ext in ART_EXT:
                art.append(full)
            elif ext in TEXT_EXT:
                text.append(full)
    return art, text


def build_refs(text_files):
    """GUID → 引用它的文件；同时收集代码里带扩展名的字面文件名。"""
    refs = defaultdict(list)
    literal_names = defaultdict(list)
    for p in text_files:
        ext = os.path.splitext(p)[1].lower()
        try:
            if os.path.getsize(p) > 8 * 1024 * 1024:
                continue
            content = open(p, encoding="utf-8", errors="ignore").read()
        except Exception:
            continue
        rel = os.path.relpath(p, ASSETS)
        for g in set(GUID_RE.findall(content)):
            refs[g].append(rel)
        if ext in {".cs", ".md", ".txt", ".json", ".shader"}:
            for name in set(re.findall(r"[\"'/]([\w\-. ]+?\.(?:png|jpg|jpeg|tga|psd|fbx|obj|glb|gltf))[\"']", content)):
                literal_names[name].append(rel)
    return refs, literal_names


def classify(path, guid, refs, literal_names):
    rel = os.path.relpath(path, ASSETS).replace(os.sep, "/")
    base = os.path.basename(path)
    if rel.startswith(ARCHIVE_PREFIX):
        return "archived", ""
    r = refs.get(guid, [])
    scene = [x for x in r if os.path.splitext(x)[1].lower() in SCENE_REF_EXT]
    if scene:
        return "used", "引用: " + scene[0]
    if rel.startswith("Resources/"):
        return "used", "Resources 加载"
    if literal_names.get(base):
        return "used", "代码加载: " + literal_names[base][0]
    doc = [x for x in r if os.path.splitext(x)[1].lower() in DOC_EXT]
    if doc:
        return "docs", "仅文档提到"
    return "unused", ""


def archive_reason(original_rel):
    for prefix, reason in ARCHIVE_REASONS:
        if original_rel.startswith(prefix):
            return reason
    return ""


def collect():
    art, text = walk()
    refs, literal_names = build_refs(text)
    rows = []
    for p in sorted(art):
        rel = os.path.relpath(p, ASSETS).replace(os.sep, "/")
        guid = None
        mp = p + ".meta"
        if os.path.exists(mp):
            m = META_GUID_RE.search(open(mp, encoding="utf-8", errors="ignore").read())
            guid = m.group(1) if m else None
        cls, why = classify(p, guid, refs, literal_names)
        size = os.path.getsize(p)
        original = rel[len(ARCHIVE_PREFIX):] if cls == "archived" else rel
        rows.append(dict(path=rel, original=original, size=size, group=cls, why=why,
                         reason=archive_reason(original) if cls == "archived" else ""))
    return rows


def summarize(rows):
    by_group = defaultdict(lambda: [0, 0])
    for r in rows:
        by_group[r["group"]][0] += 1
        by_group[r["group"]][1] += r["size"]
    return by_group


def write_csv(rows, path):
    os.makedirs(os.path.dirname(os.path.abspath(path)) or ".", exist_ok=True)
    with open(path, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["分组", "路径", "归档前路径", "大小(字节)", "判定", "归档原因"])
        for r in rows:
            w.writerow([r["group"], r["path"], r["original"], r["size"], r["why"], r["reason"]])


def fmt_mb(n):
    return "%.2f MB" % (n / 1048576.0)


def write_doc(rows, path):
    by_group = summarize(rows)
    used = [r for r in rows if r["group"] == "used"]
    archived = [r for r in rows if r["group"] == "archived"]
    docs = [r for r in rows if r["group"] == "docs"]
    unused = [r for r in rows if r["group"] == "unused"]

    def dir_rows(items):
        d = defaultdict(lambda: [0, 0])
        for r in items:
            key = os.path.dirname(r["original"]) or "(Assets 根)"
            d[key][0] += 1
            d[key][1] += r["size"]
        return sorted(d.items())

    lines = []
    A = lines.append
    A("# 美术资源清单（在用 / 未使用）")
    A("")
    A("> 自动生成，**不要手改**：`python3 Tools/ArtAudit/scan_art.py --doc Docs/美术资源清单.md --csv Docs/美术资源清单.csv`")
    A("> 判定依据：GUID 引用（场景/预制体/材质/资源）+ Resources + 代码里的字面文件名；详见 §1。")
    A("")
    A("## 0 一句话")
    A("")
    A("工程内共 **%d** 个美术文件（贴图 + 网格，%s）：**在用 %d 个（%s）**、"
      "**未使用并已归档 %d 个（%s）**%s。"
      % (len(rows), fmt_mb(sum(r["size"] for r in rows)),
         len(used), fmt_mb(sum(r["size"] for r in used)),
         len(archived), fmt_mb(sum(r["size"] for r in archived)),
         ("（另有 %d 个只在文档里提到）" % len(docs)) if docs else ""))
    A("")
    A("归档位置：`Assets/_UnusedArt/`（**镜像原路径**，文件和 `.meta` 一起搬，GUID 不变，"
      "所以引用不会断；要恢复原样直接搬回原位即可）。")
    A("")
    A("## 1 判定规则（保守）")
    A("")
    A("| # | 判为「在用」的条件 |")
    A("|---|---|")
    A("| 1 | 被任意 `.unity` / `.prefab` / `.mat` / `.asset` **按 GUID 引用** |")
    A("| 2 | 在 `Assets/Resources/` 下（运行时按名加载） |")
    A("| 3 | 代码/配置里出现**带扩展名的字面文件名**（如 `\"pine_snow.fbx\"`，编辑器工具按路径加载） |")
    A("")
    A("判为「未使用」= 以上都没有，且不在文档里被提到。补充说明：")
    A("")
    A("- 不区分场景是否在 Build Settings 里 —— 被任何场景引用就算在用（**宁可少归档，也不误删**）；")
    A("- 材质 / 预制体 / 脚本这次不搬（它们不是「美术源文件」），只搬贴图与网格；")
    A("- 归档只移动**文件 + .meta**，Unity 的 GUID 引用不受影响；")
    A("- 想把某套图切回来：把 `Assets/_UnusedArt/<原路径>` 搬回 `Assets/<原路径>`，"
      "再把 `ExpeditionPCGGenerator.PcgArtDir` 指过去即可。")
    A("")
    A("## 2 汇总")
    A("")
    A("| 分组 | 文件数 | 体积 |")
    A("|---|---|---|")
    A("| 在用 | %d | %s |" % (len(used), fmt_mb(sum(r["size"] for r in used))))
    A("| 已归档（未使用） | %d | %s |" % (len(archived), fmt_mb(sum(r["size"] for r in archived))))
    if docs:
        A("| 仅文档引用 | %d | %s |" % (len(docs), fmt_mb(sum(r["size"] for r in docs))))
    if unused:
        A("| 未使用（未归档） | %d | %s |" % (len(unused), fmt_mb(sum(r["size"] for r in unused))))
    A("| **合计** | **%d** | **%s** |" % (len(rows), fmt_mb(sum(r["size"] for r in rows))))
    A("")
    A("## 3 在用（按目录）")
    A("")
    A("| 目录 | 文件数 | 体积 |")
    A("|---|---|---|")
    for d, (n, s) in dir_rows(used):
        A("| `%s` | %d | %s |" % (d, n, fmt_mb(s)))
    A("")
    A("> 当前 PCG 唯一套图：`Assets/Textures/Exploration/Terrain_D/`（%d 个文件），"
      "由 `ExpeditionPCGGenerator` 的场景引用 + 编辑器自动绑定共同使用。"
      % len([r for r in used if r["original"].startswith("Textures/Exploration/Terrain_D/")]))
    A("")
    A("## 4 未使用（已归档到 `Assets/_UnusedArt/`）")
    A("")
    A("| 归档前路径 | 文件数 | 体积 | 原因 |")
    A("|---|---|---|---|")
    groups = defaultdict(lambda: [0, 0, ""])
    for r in archived:
        key = r["original"]
        # 按套图/目录聚合
        for prefix, reason in ARCHIVE_REASONS:
            if key.startswith(prefix):
                key = prefix
                break
        groups[key][0] += 1
        groups[key][1] += r["size"]
        groups[key][2] = r["reason"]
    for key, (n, s, reason) in sorted(groups.items()):
        A("| `%s` | %d | %s | %s |" % (key, n, fmt_mb(s), reason))
    A("")
    A("## 5 未纳入本次分组的资源")
    A("")
    A("- **材质 `.mat` / 预制体 `.prefab` / 脚本**：属于工程结构而非美术源文件，未移动；")
    A("- **`Assets/Art/` 里被场景引用的 41 个文件**：全部在用（内饰场景/预制体），未移动；")
    A("- **`Assets/Models/` 下的 `.fbx`**：`SnowPine.fbx`（ExpeditionDioramaBuilder 按路径加载）、"
      "`pine_snow.fbx`（HexTreeScatterTool 菜单用）、`ExpeditionMap.fbx`（ExpeditionMapBuilder）都在用；")
    A("- **`ParchmentBase.png`**：保留 —— `修复纸面材质` 菜单和贴图导入规则还在用它作回退。")
    A("")
    A("## 6 明细")
    A("")
    A("完整逐文件清单见同目录 [`美术资源清单.csv`](美术资源清单.csv)。")
    A("")
    open(path, "w", encoding="utf-8").write("\n".join(lines))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--csv", help="输出逐文件 CSV")
    ap.add_argument("--doc", help="输出 Markdown 清单")
    args = ap.parse_args()

    rows = collect()
    by = summarize(rows)
    for g in ("used", "archived", "docs", "unused"):
        n, s = by.get(g, [0, 0])
        print("%-9s %3d files %8s" % (g, n, fmt_mb(s)))
    if args.csv:
        write_csv(rows, os.path.join(ROOT, args.csv) if not os.path.isabs(args.csv) else args.csv)
        print("csv ->", args.csv)
    if args.doc:
        write_doc(rows, os.path.join(ROOT, args.doc) if not os.path.isabs(args.doc) else args.doc)
        print("doc ->", args.doc)


if __name__ == "__main__":
    main()
