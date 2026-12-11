# 裂隙小队 · 游戏用角色模型烘焙（T-pose 绑骨用）
# 输入: Art/<角色>/src 里的 T-pose 分块模型（lods.json -> game.partsSource，按 game.partsScale 放大并对齐到 game.source 的包围盒中心）
# 每一块分别从高模减面（块的面数按比例分配），所以每个顶点都有确定的部位标签；合并后重新展 UV，
# 从高模烘焙：法线贴图、AO（局部遮挡近似）、边缘磨损；颜色按 rig.json 的部位配色（PBR 金属度 / 光滑度）。
# 用法: python Tools/bake_game.py Art/Kane
# 输出: <game.output>/LOD0..n/body.bytes（带部位标签）+ body_baseColor / body_metalSmooth / body_normal.png + rig_game.json（关节自动测量）
import sys, os, json, hashlib, numpy as np, trimesh, xatlas, fast_simplification as fs
from scipy.spatial import cKDTree
from PIL import Image

art = sys.argv[1]
root = os.path.abspath(os.path.join(art, '..', '..'))
cfg = json.load(open(os.path.join(art, 'lods.json'), encoding='utf-8'))['game']
rig = json.load(open(os.path.join(art, 'rig.json'), encoding='utf-8'))
man = json.load(open(os.path.join(art, 'manifest.json'), encoding='utf-8'))
def check(rel):
    p = os.path.join(art, rel); h = hashlib.sha256(open(p, 'rb').read()).hexdigest().upper()
    if not any(f['file'] == rel and f['sha256'].upper() == h for f in man['files']):
        sys.exit(rel + ' 的 SHA256 和 manifest.json 不一致，停止（不会覆盖任何东西）')
    return p
whole = trimesh.load(check(cfg['source']), force='mesh', process=False)
W = np.asarray(whole.vertices)
cW = (W.min(0) + W.max(0)) / 2
scene = trimesh.load(check(cfg['partsSource']), process=False)
raw = scene.dump(concatenate=False)
A = np.concatenate([np.asarray(g.vertices) for g in raw]); cA = (A.min(0) + A.max(0)) / 2
S = cfg['partsScale']
PART = rig['game']['parts']          # 块序号 -> 部位名
names = [p['name'] for p in PART]
parts = []
for i, g in enumerate(raw):
    v = (np.asarray(g.vertices, np.float64) - cA) * S + cW
    parts.append((v, np.asarray(g.faces, np.int64)))
    print('part', i, PART[i]['name'], len(g.faces), 'tris', v.min(0).round(3), v.max(0).round(3))
hiV = np.concatenate([p[0] for p in parts])
hiN = np.concatenate([np.asarray(trimesh.Trimesh(p[0], p[1], process=False).vertex_normals) for p in parts])
hiL = np.concatenate([np.full(len(p[0]), i) for i, p in enumerate(parts)])
totalT = sum(len(p[1]) for p in parts)

# ---------- 关节自动测量（T-pose）：手臂取左右两块的中心线，腿 / 躯干按比例 ----------
def arm_line(i, sgn):
    v = parts[i][0]; xs = np.abs(v[:, 0]); x0, x1 = xs.min(), xs.max()
    def at(x):
        m = np.abs(xs - x) < 0.02
        return [sgn * x, float(np.median(v[m, 1])), float(np.median(v[m, 2]))]
    return x0, x1, at
yTop, yBot = W[:, 1].max(), W[:, 1].min(); Hh = yTop - yBot
def Y(f): return float(yBot + Hh * f)
J = {}
for side, sgn, key in (('R', -1, 'armR'), ('L', 1, 'armL')):
    x0, x1, at = arm_line(names.index(key), sgn)
    sh = 0.2; el = sh + (x1 - sh) * 0.42; wr = sh + (x1 - sh) * 0.8
    J['shoulder' + side] = [sgn * sh, at(min(x0 + 0.03, wr))[1], at(min(x0 + 0.03, wr))[2]]
    J['elbow' + side] = at(el); J['hand' + side] = at(wr); J['finger' + side] = at(x1 - 0.03)
torso = parts[names.index('body')][0]
def mid_z(y, x=0, r=0.05):
    m = (np.abs(torso[:, 1] - y) < 0.03) & (np.abs(torso[:, 0] - x) < r)
    z = torso[m, 2]; return float((np.percentile(z, 5) + np.percentile(z, 95)) / 2) if m.sum() > 20 else 0.0
for k, f, x in (('hips', 0.55, 0), ('chest', 0.73, 0), ('neck', 0.83, 0)):
    J[k] = [0.0, Y(f), mid_z(Y(f), x)]
head = parts[names.index('head')][0]
J['head'] = [0.0, Y(0.875), float(np.median(head[np.abs(head[:, 1] - Y(0.875)) < 0.03, 2]))]
for side, sgn in (('L', 1), ('R', -1)):
    leg = torso[(torso[:, 0] * sgn > 0.02)]
    def legc(y):
        m = np.abs(leg[:, 1] - y) < 0.02
        return [float(np.median(leg[m, 0])), y, float((np.percentile(leg[m, 2], 5) + np.percentile(leg[m, 2], 95)) / 2)]
    J['thigh' + side] = legc(Y(0.52)); J['thigh' + side][0] = sgn * 0.1
    J['knee' + side] = legc(Y(0.28)); J['foot' + side] = legc(Y(0.06))
for k in J: J[k] = [round(float(c), 4) for c in J[k]]
print('joints', json.dumps(J))

pal = rig['game']['palette']
def color_of(label, P, N):
    # 每个部位一套 PBR 参数；风衣内侧（法线朝身体中轴）用内衬色；躯干块按高度分出腰带 / 靴子
    nm = names[label]; base = pal[PART[label]['mat']]
    out = np.tile(np.array(base['color'] + [base['metal'], base['smooth']], np.float64), (len(P), 1))
    for rule in PART[label].get('rules', []):
        m = np.ones(len(P), bool)
        if 'y' in rule: m &= (P[:, 1] >= rule['y'][0]) & (P[:, 1] <= rule['y'][1])
        if 'absx' in rule: m &= (np.abs(P[:, 0]) >= rule['absx'][0]) & (np.abs(P[:, 0]) <= rule['absx'][1])
        if rule.get('inner'):
            ax = P[:, [0, 2]] - np.array([0, rig['game']['coatAxisZ']]); m &= np.einsum('ij,ij->i', N[:, [0, 2]], ax) < 0
        b = pal[rule['mat']]; out[m] = b['color'] + [b['metal'], b['smooth']]
    return out

def dilate(img, mask, n=8):
    img = img.copy(); mask = mask.copy()
    for _ in range(n):
        acc = np.zeros_like(img); c = np.zeros(mask.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(np.roll(img * mask[..., None], dy, 0), dx, 1); c += np.roll(np.roll(mask, dy, 0), dx, 1)
        add = (~mask) & (c > 0); img[add] = acc[add] / c[add][:, None]; mask = mask | add
    return img

treeHi = cKDTree(hiV)
sub = hiV[::6]; treeSub = cKDTree(sub)
out = os.path.join(root, cfg['output'])
report = []
for L in cfg['lods']:
    target = L['tris']; RES = L['tex']; d = os.path.join(out, L['name']); os.makedirs(d, exist_ok=True)
    Ps, Ts, Ls, off = [], [], [], 0
    for i, (v, f) in enumerate(parts):
        tgt = max(60, int(target * len(f) / totalT))
        key = np.round(v, 6); uq, inv = np.unique(key, axis=0, return_inverse=True); fw = inv.reshape(-1)[f]
        fw = fw[(fw[:, 0] != fw[:, 1]) & (fw[:, 1] != fw[:, 2]) & (fw[:, 0] != fw[:, 2])]
        P, T = fs.simplify(uq.astype(np.float32), fw, target_count=min(tgt, len(fw)), agg=7)
        lo = trimesh.Trimesh(np.asarray(P, np.float64), T, process=True); lo.remove_unreferenced_vertices()
        Ps.append(np.asarray(lo.vertices)); Ts.append(np.asarray(lo.faces) + off); Ls.append(np.full(len(lo.vertices), i)); off += len(lo.vertices)
    P = np.concatenate(Ps); T = np.concatenate(Ts); LB = np.concatenate(Ls)
    LN = np.asarray(trimesh.Trimesh(P, T, process=False).vertex_normals)
    # 每个低模顶点的 AO：沿法线外移一点，数周围高模点的密度（越挤越暗），两个尺度平均
    ao = np.ones(len(P))
    for r, w in ((0.025, 0.5), (0.07, 0.5)):
        cnt = np.array([len(x) for x in treeSub.query_ball_point(P + LN * r * 1.1, r, workers=-1)], np.float64)
        ref = np.percentile(cnt, 97) + 1
        ao -= w * np.clip(cnt / ref, 0, 1) * 0.9
    ao = np.clip(ao, 0.25, 1)
    vmap, Tn, Un = xatlas.parametrize(P, T)
    P2, N2, L2, AO2 = P[vmap], LN[vmap], LB[vmap], ao[vmap]
    px = Un * (RES - 1)
    pos = np.zeros((RES, RES, 3)); nrm = np.zeros((RES, RES, 3)); aot = np.ones((RES, RES)); fid = -np.ones((RES, RES), np.int64)
    for i, tri in enumerate(Tn):
        a, b, c = px[tri]
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, RES - 1) + 1), np.arange(max(y0, 0), min(y1, RES - 1) + 1))
        q = np.stack([xs.ravel() + .5, ys.ravel() + .5], 1)
        v0, v1 = b - a, c - a; dd = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(dd) < 1e-12: continue
        w = q - a; l1 = (w[:, 0] * v1[1] - v1[0] * w[:, 1]) / dd; l2 = (v0[0] * w[:, 1] - w[:, 0] * v0[1]) / dd; l0 = 1 - l1 - l2
        m = (l0 >= -.01) & (l1 >= -.01) & (l2 >= -.01)
        if not m.any(): continue
        Lm = np.stack([l0[m], l1[m], l2[m]], 1); yy, xx = ys.ravel()[m], xs.ravel()[m]
        pos[yy, xx] = Lm @ P2[tri]; nrm[yy, xx] = Lm @ N2[tri]; aot[yy, xx] = Lm @ AO2[tri]; fid[yy, xx] = i
    cov = fid >= 0
    Q = pos[cov]; QN = nrm[cov] / (np.linalg.norm(nrm[cov], axis=1, keepdims=True) + 1e-12)
    QL = L2[Tn[fid[cov], 0]]
    # 法线：只在同一部位的高模里找最近点（风衣不会抓到里面的腿）
    best = np.zeros(len(Q), np.int64)
    for i in range(len(parts)):
        mq = QL == i
        if not mq.any(): continue
        idxs = np.where(hiL == i)[0]; tr = cKDTree(hiV[idxs])
        dist, ii = tr.query(Q[mq], k=8, workers=-1)
        dots = np.einsum('qkj,qj->qk', hiN[idxs][ii], QN[mq])
        best[mq] = idxs[ii[np.arange(len(ii)), (dist + (dots < 0.2) * 10.0).argmin(1)]]
    hn = hiN[best]
    fa = Tn[fid[cov]]
    e1, e2 = P2[fa[:, 1]] - P2[fa[:, 0]], P2[fa[:, 2]] - P2[fa[:, 0]]
    d1, d2 = Un[fa[:, 1]] - Un[fa[:, 0]], Un[fa[:, 2]] - Un[fa[:, 0]]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = 1.0 / np.where(np.abs(det) < 1e-12, 1e-12, det)
    Tg = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) * r[:, None]
    Tg = Tg - QN * np.einsum('ij,ij->i', Tg, QN)[:, None]; Tg /= np.linalg.norm(Tg, axis=1, keepdims=True) + 1e-12
    Bt = np.cross(QN, Tg) * np.sign(det)[:, None]
    ts = np.stack([np.einsum('ij,ij->i', hn, Tg), np.einsum('ij,ij->i', hn, Bt), np.einsum('ij,ij->i', hn, QN)], 1)
    ts[:, 2] = np.abs(ts[:, 2]); ts /= np.linalg.norm(ts, axis=1, keepdims=True) + 1e-12
    # 颜色：部位配色 × AO；高模细节越突出（和低模法线差得越多）越亮，做出边缘磨损
    cm = np.zeros((len(Q), 5))
    for i in range(len(parts)):
        mq = QL == i
        if mq.any(): cm[mq] = color_of(i, Q[mq], QN[mq])
    wear = np.clip((1 - ts[:, 2]) * 3.0, 0, 1) * rig['game'].get('edgeWear', 0.35)
    A_ = aot[cov][:, None]
    col = np.clip(cm[:, :3] * (0.35 + 0.65 * A_) + wear[:, None] * (0.25 + 0.6 * cm[:, 3:4]) * np.array([1, 0.95, 0.85]), 0, 1)
    out_c = np.zeros((RES, RES, 3)); out_c[cov] = col
    out_ms = np.zeros((RES, RES, 3)); out_ms[cov, 0] = cm[:, 3]; out_ms[cov, 1] = np.clip(cm[:, 4] * (0.5 + 0.5 * A_[:, 0]) + wear * 0.3, 0, 1)
    out_n = np.zeros((RES, RES, 3)); out_n[..., 2] = 1; out_n[cov] = ts; out_n = out_n * .5 + .5
    c_img, ms_img, n_img = [np.clip(dilate(x, cov), 0, 1) for x in (out_c, out_ms, out_n)]
    Image.fromarray((c_img * 255).astype(np.uint8)[::-1]).save(os.path.join(d, 'body_baseColor.png'))
    ms = np.zeros((RES, RES, 4)); ms[..., 0] = ms_img[..., 0]; ms[..., 3] = ms_img[..., 1]
    Image.fromarray((ms * 255).astype(np.uint8)[::-1], 'RGBA').save(os.path.join(d, 'body_metalSmooth.png'))
    Image.fromarray((n_img * 255).astype(np.uint8)[::-1]).save(os.path.join(d, 'body_normal.png'))
    # 'RSM2': nV, nI, pos, nrm, uv, idx, label(uint8)；Unity 左手坐标（x 取反、绕序反转）
    Pu3 = P2 * [-1, 1, 1]; Nu3 = N2 * [-1, 1, 1]; Iu = Tn[:, [0, 2, 1]].astype(np.int32).ravel()
    with open(os.path.join(d, 'body.bytes'), 'wb') as f:
        f.write(b'RSM2'); f.write(np.array([len(Pu3), len(Iu)], np.int32).tobytes())
        for a_ in (Pu3, Nu3, Un): f.write(a_.astype(np.float32).tobytes())
        f.write(Iu.tobytes()); f.write(L2.astype(np.uint8).tobytes())
    print(L['name'], len(P2), 'verts', len(Tn), 'tris', 'tex', RES, 'coverage %.1f%%' % (100 * cov.mean()))
    report.append({'lod': L['name'], 'tris': int(len(Tn)), 'verts': int(len(P2)), 'tex': RES})
g = dict(rig['game']); g['joints'] = {k: v for k, v in J.items()}
g.update({k: v for k, v in rig['game'].get('jointOverride', {}).items()} and {'joints': {**J, **rig['game'].get('jointOverride', {})}})
g['height'] = float(Hh); g['footY'] = float(yBot); g['parts'] = names
json.dump(g, open(os.path.join(out, 'rig_game.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump({'lods': report}, open(os.path.join(out, 'bake_report.json'), 'w'), indent=2)
print('done')
