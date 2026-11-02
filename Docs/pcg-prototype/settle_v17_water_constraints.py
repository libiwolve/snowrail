# -*- coding: utf-8 -*-
"""v11：三条约束的河道。
① 终止：流到海平面/边界、或遇到悬崖（坡度>90%）就停（视为落进地下）。
② 连续性：从每个水源沿下行指针走到头，如果中途断了水，就继续"注水"直到整条路径都成河。
③ 湖：洼地必须被足够多的上游汇流喂饱才算湖，否则只是湿地（不算水面）。
④ 平地：填洼后给一个朝出口的微坡，水面在那里摊开（湖/湿地），有出口就流出去。
"""
import csv, math, re, heapq
import numpy as np
from PIL import Image, ImageDraw, ImageFont

CSV = r"E:\Desktop\my-project\snowrail\工具\_baseline\terrain-harness-input.csv"
SCENE = r"E:\Desktop\my-project\snowrail\Project\snowrail\Assets\Scenes\SandboxMap.unity"
OUT = r"E:\Desktop\my-project\snowrail\工具\聚落试算"
CELL_W = math.sqrt(3.0)
AMP = 8.0
DROPS = 45000
STEPS = 30
ERODE = 0.30
MIN_FEED = 12          # 湖至少要被这么多个上游格子喂

tiles = []
with open(CSV, encoding="utf-8") as f:
    for row in csv.DictReader(f):
        tiles.append({"aq": int(row["aq"]), "ar": int(row["ar"]),
                      "x": float(row["worldX"]), "z": float(row["worldZ"])})
elev, name = {}, None
pat = re.compile(r"m_Name:\s*Hex_(\d+)_(\d+)")
with open(SCENE, encoding="utf-8", errors="ignore") as f:
    for line in f:
        m = pat.search(line)
        if m:
            name = (int(m.group(1)), int(m.group(2)))
        elif "elevation:" in line and name is not None:
            try:
                elev[name] = float(line.split(":")[1])
            except ValueError:
                pass
            name = None

N = len(tiles)
xs = np.array([t["x"] for t in tiles])
zs = np.array([t["z"] for t in tiles])
pts = np.column_stack([xs, zs])
nbrs = []
for i in range(N):
    d = np.hypot(pts[:, 0] - xs[i], pts[:, 1] - zs[i])
    nbrs.append([int(j) for j in np.where((d > 0.5) & (d < CELL_W * 1.15))[0]])
border = np.array([len(nbrs[i]) < 6 for i in range(N)])

h0 = np.array([elev.get((t["aq"], t["ar"]), 0.0) for t in tiles])
h0 = 2.0 + (h0 - h0.min()) / max(1e-9, h0.max() - h0.min()) * (AMP - 2.0)   # 基面 0 在地形最低点之下 2 米，水才有"冲穿"的余地
SEA = h0.min() + 0.02

# ---------------- 水力侵蚀 ----------------
h = h0.copy()
sed = np.zeros(N)
underground = np.zeros(N, dtype=bool)
rng = np.random.default_rng(7)
src_ids = np.argsort(-h)[: max(8, int(N * 0.08))]
stopped_cliff = 0
stopped_sea = 0
for _ in range(DROPS):
    i = int(src_ids[rng.integers(len(src_ids))]) if rng.random() < 0.75 else int(rng.integers(N))
    water = 1.0
    for _s in range(STEPS):
        if not nbrs[i]:
            break
        j = min(nbrs[i], key=lambda k: h[k])
        drop = h[i] - h[j]
        if h[i] <= 0.0:                      # ① 被冲穿到基面 0 以下 → 地下河，不再显示
            stopped_sea += 1
            underground[i] = True
            break
        if drop > CELL_W * 0.9:              # ① 悬崖：落差大也照样往下走，只是能量散掉
            stopped_cliff += 1
            water *= 0.55
            h[j] += sed[i] * 0.35
            sed[i] *= 0.65
        if drop <= 1e-4:                     # 洼地/平地：卸泥沙，停
            h[i] += sed[i] * 0.5
            sed[i] *= 0.5
            break
        cut = min(drop * ERODE, 0.13 * water)
        h[i] -= cut
        sed[i] += cut
        if drop < 0.06:
            dep = min(sed[i] * 0.30, drop)
            h[j] += dep
            sed[i] -= dep
        i = j
        water *= 0.97

ug = h < 0.0
for _ in range(2):                           # 轻抹平
    nh = h.copy()
    for i in range(N):
        if nbrs[i]:
            nh[i] = 0.7 * h[i] + 0.3 * float(np.mean([h[j] for j in nbrs[i]]))
    h = nh

# ---------------- 填洼 + 平地微坡 ----------------
def priority_flood(hh):
    filled = hh.copy()
    seen = np.zeros(N, dtype=bool)
    heap = []
    for i in range(N):
        if border[i]:
            heapq.heappush(heap, (hh[i], i)); seen[i] = True
    while heap:
        hh2, i = heapq.heappop(heap)
        for j in nbrs[i]:
            if seen[j]:
                continue
            seen[j] = True
            filled[j] = max(hh[j], hh2)
            heapq.heappush(heap, (filled[j], j))
    return filled

filled = priority_flood(h)
# ④ 平地微坡：填过的地方按"离边界步数"给一个极小的倾斜，保证水有去处
dist = np.full(N, 1e9)
dq = [i for i in range(N) if border[i]]
for i in dq:
    dist[i] = 0
while dq:
    i = dq.pop(0)
    for j in nbrs[i]:
        if dist[j] > dist[i] + 1:
            dist[j] = dist[i] + 1
            dq.append(j)
filled = filled + dist * 1e-4

down = np.full(N, -1, dtype=int)
order = np.argsort(-filled)
for i in order:
    cand = [j for j in nbrs[i] if filled[j] < filled[i] - 1e-9]
    if cand:
        down[i] = min(cand, key=lambda j: filled[j])
acc = np.ones(N)
for i in order:
    if down[i] >= 0:
        acc[down[i]] += acc[i]

# ---------------- ② 连续性：断流就继续注水 ----------------
AM = acc.max()
thr_main = max(14.0, AM * 0.42)
thr_small = max(6.0, AM * 0.14)
# ---------------- ② 河床下切：越往下游切得越深，切穿基面 0 就成了地下河 ----------------
inc = 2.9 * (np.log1p(acc) / np.log1p(AM))
riv = (acc >= thr_main) | (acc >= thr_small)
h[riv] -= inc[riv]
ug = h < 0.0
print("河床下切：最深 %.2f 米，切穿基面 %d 格" % (float(inc[riv].max()), int(ug.sum())))

# 河床变深后重算一遍流向与汇流
filled = priority_flood(h) + dist * 1e-4
order = np.argsort(-filled)
down = np.full(N, -1, dtype=int)
for i in order:
    cand = [j for j in nbrs[i] if filled[j] < filled[i] - 1e-9]
    if cand:
        down[i] = min(cand, key=lambda j: filled[j])
acc = np.ones(N)
for i in order:
    if down[i] >= 0:
        acc[down[i]] += acc[i]
AM = acc.max()
thr_main = max(14.0, AM * 0.42)
thr_small = max(6.0, AM * 0.14)

poured = 0
for s in src_ids:
    i = int(s)
    path = []
    while down[i] >= 0 and len(path) < N:
        path.append(i)
        i = int(down[i])
    path.append(i)
    if acc[path[-1]] >= thr_small or border[path[-1]] or (filled[path[-1]] - h[path[-1]]) > 0.05:
        continue                          # 已经流到河/湖/海了
    for c in path:                        # 还没连成河 → 继续注水直到通路
        if acc[c] < thr_small:
            acc[c] = thr_small
            poured += 1

main = acc >= thr_main
small = (acc >= thr_small) & (~main)
lake_raw = ((filled - h) > 0.05) & (~ug)
feed = np.zeros(N)
for i in range(N):
    if down[i] >= 0:
        feed[down[i]] += acc[i]
lake = lake_raw & (feed >= MIN_FEED)
wetland = lake_raw & (~lake)
sea = border & (filled <= filled.min() + 0.03)
water = main | small | lake | sea

print("侵蚀：高差 %.2f 米 坡度 %.4f→%.4f  悬崖停 %d 滴 / 入海停 %d 滴"
      % (h0.max() - h0.min(), 
         float(np.mean([max(abs(h0[i] - h0[j]) for j in nbrs[i]) for i in range(N) if nbrs[i]])),
         float(np.mean([max(abs(h[i] - h[j]) for j in nbrs[i]) for i in range(N) if nbrs[i]])),
         stopped_cliff, stopped_sea))
print("地下河段 %d 格（被冲穿到基面以下）" % int(ug.sum()))
print("河道 主干 %d / 支流 %d / 湖 %d / 湿地(不算水) %d / 海 %d / 水合计 %d (%.0f%%)  补注入水 %d 格"
      % (main.sum(), (small & ~main).sum(), lake.sum(), wetland.sum(), sea.sum(),
         (water & ~wetland).sum(), 100 * (water & ~wetland).sum() / N, poured))

# ---------------- ② 补完：孤立水格并入河网、湖必须连成片 ----------------
wm = main | small | lake
for _ in range(3):
    for i in range(N):
        if small[i] and not main[i] and not any(wm[j] for j in nbrs[i]):
            small[i] = False
            wm[i] = False
# 湖：只保留面积 >= 4 的连通片，其余降级成湿地
seen = np.zeros(N, dtype=bool)
for i in range(N):
    if not lake[i] or seen[i]:
        continue
    comp, stack = [], [i]
    seen[i] = True
    while stack:
        c = stack.pop()
        comp.append(c)
        for j in nbrs[c]:
            if lake[j] and not seen[j]:
                seen[j] = True
                stack.append(j)
    if len(comp) < 4:
        for c in comp:
            lake[c] = False
            wetland[c] = True
water = main | small | lake | sea
# ---------------- 出图 ----------------
S = 17.0
minx, minz = xs.min(), zs.min()
pad = 86
w_px = int((xs.max() - minx) / CELL_W * S * 2 + pad * 2)
h_px = int((zs.max() - minz) / 1.5 * S * 2 + pad * 2)


def to_px(x, z):
    return (pad + (x - minx) / CELL_W * S * 2, pad + (z - minz) / 1.5 * S * 2)


def hexagon(cx, cy, r):
    return [(cx + r * math.cos(math.radians(90 + 60 * k)),
             cy + r * math.sin(math.radians(90 + 60 * k))) for k in range(6)]


try:
    F = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 19)
    F2 = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 16)
except Exception:
    F = F2 = ImageFont.load_default()

im = Image.new("RGB", (w_px, h_px), (28, 30, 32))
d = ImageDraw.Draw(im)
lo, hi = h.min(), h.max()
for i in range(N):
    cxp, cyp = to_px(xs[i], zs[i])
    if ug[i] and not (main[i] or small[i]):
        col = (30, 34, 46)
    elif ug[i]:
        col = (24, 44, 74)
    elif sea[i]:
        col = (38, 62, 84)
    elif lake[i]:
        col = (52, 118, 172)
    elif main[i]:
        col = (40, 104, 168)
    elif small[i]:
        col = (96, 158, 204)
    elif wetland[i]:
        col = (54, 68, 58)
    else:
        g = int(56 + 140 * (h[i] - lo) / max(1e-9, hi - lo))
        col = (g, g + 3, g + 6)
    d.polygon(hexagon(cxp, cyp, S * 0.94), fill=col)

d.text((18, 12), "侵蚀 + 河床下切后的河网（深蓝主干｜浅蓝支流｜亮蓝湖｜近黑=切穿基面以下的地下段）",
       font=F, fill=(245, 238, 220))
d.text((18, 38), "高差 %.2f 米　主干 %d 格　支流 %d 格　湖 %d 格　湿地 %d 格　补注入水 %d 格"
       % (h.max() - h.min(), main.sum(), (small & ~main).sum(), lake.sum(), wetland.sum(), poured),
       font=F2, fill=(198, 190, 172))
im.save(OUT + r"\20-河道-河床下切.png")

# 单看河谷：灰阶地形 + 只有水
im2 = Image.new("RGB", (w_px, h_px), (24, 26, 28))
d2 = ImageDraw.Draw(im2)
for i in range(N):
    cxp, cyp = to_px(xs[i], zs[i])
    g = int(40 + 150 * (h[i] - lo) / max(1e-9, hi - lo))
    d2.polygon(hexagon(cxp, cyp, S * 0.94), fill=(g, g, g - 4))
for i in range(N):
    cxp, cyp = to_px(xs[i], zs[i])
    if main[i]:
        d2.polygon(hexagon(cxp, cyp, S * 0.92), fill=(36, 98, 162))
    elif small[i]:
        d2.polygon(hexagon(cxp, cyp, S * 0.66), fill=(92, 152, 200))
    elif lake[i] or sea[i]:
        d2.polygon(hexagon(cxp, cyp, S * 0.92), fill=(52, 118, 172))
d2.text((18, 12), "河谷（灰阶=高程，水只画在真正的河/湖/海上）", font=F, fill=(245, 238, 220))
im2.save(OUT + r"\21-河谷-河床下切.png")
print("SAVED")
