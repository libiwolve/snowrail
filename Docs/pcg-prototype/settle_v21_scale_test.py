# -*- coding: utf-8 -*-
"""v21：同一套地形+水文配方，跑三种地图尺寸（28×28 / 40×40 / 64×64），
量「河网成形需要多大汇水面积」，出一张三联对比图。
"""
import math, heapq
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = r"E:\Desktop\my-project\snowrail\工具\聚落试算"
CELL_W = math.sqrt(3.0)


def vnoise(seed, cells, uu, vv):
    r = np.random.default_rng(seed)
    g = r.random((cells + 1, cells + 1))
    fu = np.clip(uu, 0, 0.9999) * cells
    fv = np.clip(vv, 0, 0.9999) * cells
    i0 = fu.astype(int); j0 = fv.astype(int)
    tu = fu - i0; tv = fv - j0
    tu = tu * tu * (3 - 2 * tu); tv = tv * tv * (3 - 2 * tv)
    a = g[j0, i0]; b = g[j0, i0 + 1]; c = g[j0 + 1, i0]; d = g[j0 + 1, i0 + 1]
    return (a * (1 - tu) + b * tu) * (1 - tv) + (c * (1 - tu) + d * tu) * tv


def fbm(seed, cells, oct_, uu, vv):
    s, w, tot = np.zeros_like(uu), 1.0, 0.0
    for k in range(oct_):
        s += w * vnoise(seed + k * 17, int(cells * (2 ** k)), uu, vv)
        tot += w; w *= 0.5
    return s / tot


def ridged(seed, cells, oct_, uu, vv):
    s, w, tot = np.zeros_like(uu), 1.0, 0.0
    for k in range(oct_):
        n = vnoise(seed + k * 31, int(cells * (2 ** k)), uu, vv)
        s += w * (1.0 - np.abs(2.0 * n - 1.0)) ** 2
        tot += w; w *= 0.5
    return s / tot


def run(cols, rows, seed=5):
    xs, zs = [], []
    for r in range(rows):
        for c in range(cols):
            xs.append(CELL_W * (c + 0.5 * (r & 1)))
            zs.append(1.5 * r)
    xs = np.array(xs); zs = np.array(zs)
    N = len(xs)
    pts = np.column_stack([xs, zs])
    nbrs = []
    for i in range(N):
        d = np.hypot(pts[:, 0] - xs[i], pts[:, 1] - zs[i])
        nbrs.append([int(j) for j in np.where((d > 0.5) & (d < CELL_W * 1.12))[0]])
    border = np.array([len(nbrs[i]) < 6 for i in range(N)])
    u = (xs - xs.min()) / (xs.max() - xs.min())
    v = (zs - zs.min()) / (zs.max() - zs.min())

    def ridge(ang_deg, cu, cv, width):
        a = math.radians(ang_deg)
        du, dv = u - cu, v - cv
        return np.clip(1.0 - np.abs(-math.sin(a) * du + math.cos(a) * dv) / width, 0, 1) ** 1.6

    h_raw = (0.70 * ridged(91, 3, 5, u, v)
             + 0.45 * ridge(18, 0.30, 0.30, 0.075)
             + 0.40 * ridge(-38, 0.74, 0.48, 0.065)
             + 0.34 * ridge(78, 0.55, 0.86, 0.055)) ** 1.7
    basin = np.exp(-(((u - 0.62) ** 2 + (v - 0.30) ** 2) / (2 * 0.15 ** 2)))
    h_raw = h_raw - 0.55 * basin * h_raw.max()
    h0 = 2.0 + (h_raw - h_raw.min()) / max(1e-9, h_raw.max() - h_raw.min()) * 11.0
    elev_n = (h_raw - h_raw.min()) / max(1e-9, h_raw.max() - h_raw.min())
    snow = np.clip(0.50 * fbm(303, 3, 3, u, v) + 0.50 * (1.0 - v) ** 1.4, 0, 1)
    snow = (snow - snow.min()) / max(1e-9, snow.max() - snow.min())
    melt = 0.55 * elev_n + 0.45 * snow
    src_ids = np.argsort(-melt)[: max(20, int(N * 0.12))]

    h = h0.copy(); sed = np.zeros(N); ug = np.zeros(N, dtype=bool)
    rng = np.random.default_rng(seed)
    w_src = melt[src_ids]; w_src = w_src / w_src.sum()
    drops = int(12000 + 14 * N)
    for _ in range(drops):
        i = int(rng.choice(src_ids, p=w_src)) if rng.random() < 0.85 else int(rng.integers(N))
        water = 1.0
        for _s in range(28):
            if not nbrs[i]:
                break
            j = min(nbrs[i], key=lambda k: h[k])
            drop = h[i] - h[j]
            if h[i] <= 0.0:
                ug[i] = True; break
            if drop > CELL_W * 0.9:
                water *= 0.55
                h[j] += sed[i] * 0.35; sed[i] *= 0.65
            elif drop <= 1e-4:
                h[i] += sed[i] * 0.5; sed[i] *= 0.5; break
            else:
                cut = min(drop * 0.30, 0.10 * water)
                h[i] -= cut; sed[i] += cut
                if drop < 0.06:
                    dep = min(sed[i] * 0.30, drop); h[j] += dep; sed[i] -= dep
            i = j
            water *= 0.97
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
            hh2, i = heapq.heappop(heap)
            for j in nbrs[i]:
                if not seen[j]:
                    seen[j] = True
                    filled[j] = max(hh[j], hh2)
                    heapq.heappush(heap, (filled[j], j))
        return filled

    dist = np.full(N, 1e9)
    dq = [i for i in range(N) if border[i]]
    for i in dq:
        dist[i] = 0
    while dq:
        i = dq.pop(0)
        for j in nbrs[i]:
            if dist[j] > dist[i] + 1:
                dist[j] = dist[i] + 1; dq.append(j)

    def flow(filled):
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
        return down, acc

    filled = pflood(h) + dist * 1e-4
    down, acc = flow(filled)
    AM = acc.max()
    inc = 3.6 * (np.log1p(acc) / np.log1p(AM))
    t_small = max(6.0, AM * 0.14)
    h[acc >= t_small] -= inc[acc >= t_small]
    ug = h < 0.0
    filled = pflood(h) + dist * 1e-4
    down, acc = flow(filled)
    AM = acc.max()
    thr_main = max(14.0, AM * 0.42)
    thr_small = max(6.0, AM * 0.14)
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

    junc = sum(1 for i in range(N) if water[i] and sum(1 for j in nbrs[i] if water[j]) >= 3)
    # 最长下游链（沿 down 指针，严格递减 → 无环）
    chain = np.ones(N, dtype=int)
    for i in np.argsort(filled):
        if down[i] >= 0:
            chain[i] = chain[down[i]] + 1
    longest = int(chain[water].max()) if water.any() else 0
    return dict(N=N, xs=xs, zs=zs, nbrs=nbrs, h=h, h0=h0,
                main=main, small=small, lake=lake, wetland=wetland, ug=ug,
                junc=junc, longest=longest,
                width_m=float(xs.max()), height_m=float(zs.max()))


try:
    F = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 19)
    F2 = ImageFont.truetype(r"C:\Windows\Fonts\simkai.ttf", 14)
except Exception:
    F = F2 = ImageFont.load_default()


def hexa(cx, cy, r):
    return [(cx + r * math.cos(math.radians(90 + 60 * k)),
             cy + r * math.sin(math.radians(90 + 60 * k))) for k in range(6)]


panels = []
print("%-10s %6s %8s %6s %6s %6s %6s" % ("尺寸", "格数", "约米", "主干", "支流", "分叉", "最长链"))
for cols, rows, S in ((28, 28, 21.0), (40, 40, 14.0), (64, 64, 9.0)):
    r = run(cols, rows)
    panels.append((r, S))
    print("%-10s %6d %8.0f %6d %6d %6d %6d"
          % ("%dx%d" % (cols, rows), r["N"], r["width_m"],
             r["main"].sum(), (r["small"] & ~r["main"]).sum(), r["junc"], r["longest"]))

imgs = []
for r, S in panels:
    pad = 76
    w_px = int(r["width_m"] / CELL_W * S * 2 + pad * 2)
    h_px = int(r["height_m"] / 1.5 * S * 2 + pad * 2)
    im = Image.new("RGB", (w_px, h_px), (26, 28, 30))
    d = ImageDraw.Draw(im)
    lo, hi = r["h"].min(), r["h"].max()
    for i in range(r["N"]):
        cx = pad + r["xs"][i] / CELL_W * S * 2
        cy = pad + r["zs"][i] / 1.5 * S * 2
        if r["ug"][i]:
            col = (16, 26, 44)
        elif r["lake"][i]:
            col = (52, 118, 172)
        elif r["main"][i]:
            col = (36, 98, 162)
        elif r["small"][i]:
            col = (92, 152, 200)
        elif r["wetland"][i]:
            col = (54, 68, 58)
        else:
            g = int(44 + 150 * (r["h"][i] - lo) / max(1e-9, hi - lo))
            col = (g, g + 2, g + 4)
        d.polygon(hexa(cx, cy, S * 0.94), fill=col)
    d.rectangle([0, 0, w_px, pad - 6], fill=(26, 28, 30))
    d.text((12, 8), "%d×%d 格（%.0f×%.0f 米）" % (
        int((2 * r["N"]) ** 0.5 + 0.5) if False else 0, 0, r["width_m"], r["height_m"]),
        font=F, fill=(245, 238, 220))
    d.text((12, 32), "主干 %d｜支流 %d｜湖 %d｜分叉 %d｜最长链 %d"
           % (r["main"].sum(), (r["small"] & ~r["main"]).sum(),
              r["lake"].sum(), r["junc"], r["longest"]), font=F2, fill=(196, 188, 170))
    imgs.append(im)

W = sum(i.width for i in imgs) + 20 * (len(imgs) - 1)
H = max(i.height for i in imgs)
combo = Image.new("RGB", (W, H), (16, 18, 20))
xoff = 0
for im in imgs:
    combo.paste(im, (xoff, 0)); xoff += im.width + 20
combo.save(OUT + r"\25-三种尺寸-河网对比.png")
print("SAVED")
