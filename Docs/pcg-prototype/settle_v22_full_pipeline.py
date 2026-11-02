# -*- coding: utf-8 -*-
"""v22：全链路（地形→水系→湿度→森林→资源→聚落→站点→铁轨）+ 河道蜿蜒修正。
输出：26-综合地图.png（丰富地图）、27-分步三联.png
"""
import csv, math, re, heapq
import numpy as np
from PIL import Image, ImageDraw, ImageFont

CSV = r"E:\Desktop\my-project\snowrail\工具\_baseline\terrain-harness-input.csv"
OUT = r"E:\Desktop\my-project\snowrail\工具\聚落试算"
CELL_W = math.sqrt(3.0)

tiles = []
with open(CSV, encoding="utf-8") as f:
    for row in csv.DictReader(f):
        tiles.append((float(row["worldX"]), float(row["worldZ"])))
N = len(tiles)
xs = np.array([t[0] for t in tiles]); zs = np.array([t[1] for t in tiles])
pts = np.column_stack([xs, zs])
nbrs = []
for i in range(N):
    d = np.hypot(pts[:, 0] - xs[i], pts[:, 1] - zs[i])
    nbrs.append([int(j) for j in np.where((d > 0.5) & (d < CELL_W * 1.15))[0]])
border = np.array([len(nbrs[i]) < 6 for i in range(N)])
u = (xs - xs.min()) / (xs.max() - xs.min()); v = (zs - zs.min()) / (zs.max() - zs.min())


def vnoise(seed, cells, uu, vv):
    r = np.random.default_rng(seed)
    g = r.random((cells + 1, cells + 1))
    fu = np.clip(uu, 0, 0.9999) * cells; fv = np.clip(vv, 0, 0.9999) * cells
    i0 = fu.astype(int); j0 = fv.astype(int)
    tu = fu - i0; tv = fv - j0
    tu = tu * tu * (3 - 2 * tu); tv = tv * tv * (3 - 2 * tv)
    return ((g[j0, i0] * (1 - tu) + g[j0, i0 + 1] * tu) * (1 - tv)
            + (g[j0 + 1, i0] * (1 - tu) + g[j0 + 1, i0 + 1] * tu) * tv)


def fbm(seed, cells, oct_, uu, vv):
    s, w, tot = np.zeros_like(uu), 1.0, 0.0
    for k in range(oct_):
        s += w * vnoise(seed + k * 17, int(cells * 2 ** k), uu, vv); tot += w; w *= 0.5
    return s / tot


def ridged(seed, cells, oct_, uu, vv):
    s, w, tot = np.zeros_like(uu), 1.0, 0.0
    for k in range(oct_):
        n = vnoise(seed + k * 31, int(cells * 2 ** k), uu, vv)
        s += w * (1 - np.abs(2 * n - 1)) ** 2; tot += w; w *= 0.5
    return s / tot


def ridge(ang, cu, cv, wd):
    a = math.radians(ang); du, dv = u - cu, v - cv
    return np.clip(1 - np.abs(-math.sin(a) * du + math.cos(a) * dv) / wd, 0, 1) ** 1.6


h_raw = (0.62 * ridged(91, 3, 5, u, v) + 0.40 * ridge(18, 0.30, 0.30, 0.085)
         + 0.34 * ridge(-38, 0.74, 0.48, 0.075) + 0.28 * ridge(78, 0.55, 0.86, 0.06)) ** 1.7
basin = np.exp(-(((u - 0.62) ** 2 + (v - 0.30) ** 2) / (2 * 0.17 ** 2)))
h_raw = h_raw - 0.5 * basin * h_raw.max()
h0 = 2.0 + (h_raw - h_raw.min()) / max(1e-9, h_raw.max() - h_raw.min()) * 10.0

elev_n = (h_raw - h_raw.min()) / max(1e-9, h_raw.max() - h_raw.min())
snow = np.clip(0.5 * fbm(303, 3, 3, u, v) + 0.5 * (1 - v) ** 1.4, 0, 1)
snow = (snow - snow.min()) / max(1e-9, snow.max() - snow.min())
melt = 0.55 * elev_n + 0.45 * snow
src_ids = np.argsort(-melt)[: max(16, int(N * 0.13))]

h = h0.copy(); sed = np.zeros(N); rng = np.random.default_rng(5)
w_src = melt[src_ids]; w_src /= w_src.sum()
for _ in range(26000):
    i = int(rng.choice(src_ids, p=w_src)) if rng.random() < 0.85 else int(rng.integers(N))
    water = 1.0
    for _s in range(28):
        if not nbrs[i]:
            break
        j = min(nbrs[i], key=lambda k: h[k])
        drop = h[i] - h[j]
        if h[i] <= 0.0:
            break
        if drop > CELL_W * 0.9:
            water *= 0.55; h[j] += sed[i] * 0.35; sed[i] *= 0.65
        elif drop <= 1e-4:
            h[i] += sed[i] * 0.5; sed[i] *= 0.5; break
        else:
            cut = min(drop * 0.30, 0.10 * water); h[i] -= cut; sed[i] += cut
            if drop < 0.06:
                dep = min(sed[i] * 0.30, drop); h[j] += dep; sed[i] -= dep
        i = j; water *= 0.97
for _ in range(2):
    nh = h.copy()
    for i in range(N):
        if nbrs[i]:
            nh[i] = 0.72 * h[i] + 0.28 * float(np.mean([h[j] for j in nbrs[i]]))
    h = nh


def pflood(hh):
    filled = hh.copy(); seen = np.zeros(N, dtype=bool); heap = []
    for i in range(N):
        if border[i]:
            heapq.heappush(heap, (hh[i], i)); seen[i] = True
    while heap:
        a, i = heapq.heappop(heap)
        for j in nbrs[i]:
            if not seen[j]:
                seen[j] = True; filled[j] = max(hh[j], a)
                heapq.heappush(heap, (filled[j], j))
    return filled


dist = np.full(N, 1e9); dq = [i for i in range(N) if border[i]]
for i in dq:
    dist[i] = 0
while dq:
    i = dq.pop(0)
    for j in nbrs[i]:
        if dist[j] > dist[i] + 1:
            dist[j] = dist[i] + 1; dq.append(j)

# ★ 蜿蜒修正：比较高度时叠加一个固定的微小抖动，打破"总是走最陡=直线"
jit = rng.normal(0, 0.055, N)


def flow(filled):
    f2 = filled + jit
    down = np.full(N, -1, dtype=int)
    order = np.argsort(-filled)
    for i in order:
        cand = [j for j in nbrs[i] if filled[j] < filled[i] - 1e-9]
        if cand:
            down[i] = min(cand, key=lambda j: f2[j])
    acc = np.ones(N)
    for i in order:
        if down[i] >= 0:
            acc[down[i]] += acc[i]
    return down, acc


filled = pflood(h) + dist * 1e-4
down, acc = flow(filled)
AM = acc.max()
inc = 3.6 * (np.log1p(acc) / np.log1p(AM))
t_small = max(6.0, AM * 0.14)
h[acc >= t_small] -= inc[acc >= t_small]
ug = h < 0
filled = pflood(h) + dist * 1e-4
down, acc = flow(filled)
AM = acc.max()
thr_main = max(14.0, AM * 0.40)
thr_small = max(6.0, AM * 0.13)
main = acc >= thr_main
small = (acc >= thr_small) & (~main)
lake_raw = ((filled - h) > 0.04) & (~ug)
feed = np.zeros(N)
for i in range(N):
    if down[i] >= 0:
        feed[down[i]] += acc[i]
lake = lake_raw & (feed >= 14)
wetland = lake_raw & (~lake)
water = main | small | lake

# ---------- 湿度 / 森林 / 资源 ----------
wdist = dist.copy()
for i in np.where(water)[0]:
    wdist[i] = 0
reached = np.zeros(N, dtype=bool)
dq = [int(i) for i in np.where(water)[0] if wdist[i] == 0]
for i in dq:
    reached[i] = True
while dq:
    i = dq.pop(0)
    for j in nbrs[i]:
        if not reached[j]:
            reached[j] = True; wdist[j] = wdist[i] + 1; dq.append(j)
hum = 0.55 * np.exp(-wdist / 3.2) + 0.22 * elev_n + 0.23 * fbm(77, 4, 3, u, v)
hum = (hum - hum.min()) / max(1e-9, hum.max() - hum.min())
forest = np.clip(hum * (0.55 + 0.45 * elev_n) * 1.25, 0, 1)

geo = fbm(511, 3, 4, u, v) * 0.7 + elev_n * 0.3
coal = geo > np.quantile(geo, 0.94)
iron = (fbm(512, 3, 4, u, v) * 0.6 + elev_n * 0.4) > np.quantile(geo, 0.955)
deer = (hum > 0.62) & (forest < 0.55) & (rng.random(N) > 0.72)
wood = forest > np.quantile(forest, 0.80)
farm = (hum > 0.45) & (hum < 0.75) & (h < np.quantile(h, 0.5))

# ---------- 聚落 ----------
hab = (0.30 * hum + 0.20 * (1 - forest) + 0.16 * (1 - elev_n) + 0.12 * (wdist < 3)
       + 0.10 * farm + 0.12 * fbm(900, 3, 3, u, v))
hab = (hab - hab.min()) / max(1e-9, hab.max() - hab.min())
hab = hab * (0.45 + 0.55 * fbm(901, 3, 3, u, v))
thr = np.quantile(hab, 0.80)
cand = (hab >= thr) & (~water) & (~ug)
seen = np.zeros(N, dtype=bool); patches = []
for i in range(N):
    if not cand[i] or seen[i]:
        continue
    comp, st = [], [i]; seen[i] = True
    while st:
        c = st.pop(); comp.append(c)
        for j in nbrs[c]:
            if cand[j] and not seen[j]:
                seen[j] = True; st.append(j)
    if len(comp) >= 3:
        patches.append(comp)
patches.sort(key=len, reverse=True)
settle_lv = np.zeros(N, dtype=int)
centers = []
for rank, comp in enumerate(patches):
    lv = 3 if len(comp) >= 26 else (2 if len(comp) >= 12 else 1)
    best = max(comp, key=lambda i: hab[i])
    if any(math.hypot(xs[best] - xs[c], zs[best] - zs[c]) < CELL_W * 4 for c in [b for b, _ in centers]):
        lv = max(1, lv - 1)
    for i in comp:
        settle_lv[i] = lv
    centers.append((best, lv))

# 铁轨：中心之间最小生成树
import itertools
def d2(a, b):
    return math.hypot(xs[a] - xs[b], zs[a] - zs[b])
idx = list(range(len(centers)))
edges = []
for a, b in itertools.combinations(idx, 2):
    edges.append((d2(centers[a][0], centers[b][0]), a, b))
edges.sort()
par = list(range(len(centers)))
def find(x):
    while par[x] != x:
        par[x] = par[par[x]]; x = par[x]
    return x
rail = []
for w, a, b in edges:
    ra, rb = find(a), find(b)
    if ra != rb:
        par[ra] = rb; rail.append((centers[a][0], centers[b][0]))

print("河道 主干 %d / 支流 %d / 湖 %d / 湿地 %d；聚落 %d 个（L3 %d / L2 %d / L1 %d）；铁轨 %d 段"
      % (main.sum(), (small & ~main).sum(), lake.sum(), wetland.sum(), len(centers),
         sum(1 for _, l in centers if l == 3), sum(1 for _, l in centers if l == 2),
         sum(1 for _, l in centers if l == 1), len(rail)))

# ---------- 出图 ----------
S = 19.0; pad = 96
w_px = int((xs.max() - xs.min()) / CELL_W * S * 2 + pad * 2)
h_px = int((zs.max() - zs.min()) / 1.5 * S * 2 + pad * 2)


def to_px(x, z):
    return (pad + (x - xs.min()) / CELL_W * S * 2, pad + (z - zs.min()) / 1.5 * S * 2)


def hexa(cx, cy, r):
    return [(cx + r * math.cos(math.radians(90 + 60 * k)),
             cy + r * math.sin(math.radians(90 + 60 * k))) for k in range(6)]


try:
    F = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 26)
    FS = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 19)
except Exception:
    F = FS = ImageFont.load_default()

im = Image.new("RGB", (w_px, h_px), (18, 20, 22)); d = ImageDraw.Draw(im)
lo, hi = h.min(), h.max()
for i in range(N):
    cx, cy = to_px(xs[i], zs[i])
    t = (h[i] - lo) / max(1e-9, hi - lo)
    if ug[i]:
        col = (26, 32, 44)
    elif lake[i]:
        col = (58, 126, 178)
    elif main[i]:
        col = (40, 104, 168)
    elif small[i]:
        col = (100, 160, 205)
    elif wetland[i]:
        col = (58, 76, 66)
    else:
        g = int(150 + 70 * t)
        f = forest[i]
        col = (int(46 + 60 * (1 - f)), int(58 + 105 * (1 - f) + 20 * t), int(44 + 50 * (1 - f)))
    d.polygon(hexa(cx, cy, S * 0.94), fill=col)
for i in range(N):
    cx, cy = to_px(xs[i], zs[i])
    if coal[i]:
        d.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], fill=(60, 60, 66), outline=(20, 20, 22))
    elif iron[i]:
        d.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], fill=(150, 96, 52), outline=(20, 20, 22))
    elif deer[i]:
        d.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=(168, 132, 84), outline=(20, 20, 22))
for a, b in rail:
    d.line([to_px(xs[a], zs[a]), to_px(xs[b], zs[b])], fill=(238, 196, 120), width=4)
for c, lv in centers:
    cx, cy = to_px(xs[c], zs[c])
    r = {3: 11, 2: 8, 1: 6}[lv]
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(212, 88, 72), outline=(250, 240, 220), width=2)
d.rectangle([0, 0, w_px, pad - 12], fill=(18, 20, 22))
d.text((20, 14), "雪原沙盘 · 程序化生成链路（地形 → 水系 → 湿度 → 森林 → 资源 → 聚落 → 铁轨）",
       font=F, fill=(244, 236, 216))
d.text((20, 52), "河 %d 格｜湖 %d｜湿地 %d｜聚落 %d 个（红点：大中小）｜铁轨 %d 段｜资源点 煤%d 铁%d 鹿%d"
       % (main.sum() + (small & ~main).sum(), lake.sum(), wetland.sum(), len(centers), len(rail),
          coal.sum(), iron.sum(), deer.sum()), font=FS, fill=(198, 190, 172))
im.save(OUT + r"\26-综合地图.png")

# 三联分步图
def mini(title, fn):
    m = Image.new("RGB", (w_px, h_px), (18, 20, 22)); dd = ImageDraw.Draw(m)
    for i in range(N):
        cx, cy = to_px(xs[i], zs[i])
        dd.polygon(hexa(cx, cy, S * 0.94), fill=fn(i))
    dd.rectangle([0, 0, w_px, pad - 12], fill=(18, 20, 22))
    dd.text((20, 14), title, font=F, fill=(244, 236, 216))
    return m


def c_terr(i):
    t = (h0[i] - h0.min()) / max(1e-9, h0.max() - h0.min())
    g = int(40 + 170 * t); return (g, g + 2, g + 4)


def c_water(i):
    if lake[i]:
        return (58, 126, 178)
    if main[i]:
        return (40, 104, 168)
    if small[i]:
        return (100, 160, 205)
    if wetland[i]:
        return (58, 76, 66)
    g = int(60 + 120 * (h[i] - lo) / max(1e-9, hi - lo)); return (g, g + 2, g + 4)


def c_forest(i):
    f = forest[i]
    return (int(120 - 90 * f), int(130 - 60 * f), int(110 - 80 * f))


im3 = Image.new("RGB", (w_px * 3 + 24, h_px), (14, 16, 18))
for k, (t, fn) in enumerate((("① 地形（起伏 10 米）+ 双水源融水", c_terr),
                             ("② 冲刷 + 河床下切 → 河网", c_water),
                             ("③ 湿度场 → 森林密度", c_forest))):
    im3.paste(mini(t, fn), (k * (w_px + 12), 0))
im3.save(OUT + r"\27-分步三联.png")
print("SAVED")
