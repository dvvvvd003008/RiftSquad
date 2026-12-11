# 裂隙小队 · 角色 LOD 烘焙管线
# 原始高模（只读）-> 拆成身体 / 武器 -> 每级 LOD 直接从高模减面 + 重新展 UV + 烘焙颜色 / 金属粗糙度 / 法线贴图
# 用法:  python Tools/bake_lods.py Art/Kane            （读 Art/Kane/lods.json 和 rig.json）
# 输出:  lods.json 里 output 目录下的 LOD0..LODn/body.bytes、gun.bytes 和各自的贴图 + rig.json 副本；只覆盖生成物，不碰 src
import sys, os, json, hashlib, numpy as np, trimesh, xatlas, fast_simplification as fs
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from PIL import Image

art = sys.argv[1]
root = os.path.abspath(os.path.join(art, '..', '..'))
cfg = json.load(open(os.path.join(art, 'lods.json'), encoding='utf-8'))
rig = json.load(open(os.path.join(art, 'rig.json'), encoding='utf-8'))
src = os.path.join(art, cfg['source'])
man = json.load(open(os.path.join(art, 'manifest.json'), encoding='utf-8'))
h = hashlib.sha256(open(src, 'rb').read()).hexdigest().upper()
if not any(x['file'] == cfg['source'] and x['sha256'].upper() == h for x in man['files']):
    sys.exit('原始高模的 SHA256 和 manifest.json 不一致，停止（不会覆盖任何东西）')

hi = trimesh.load(src, force='mesh', process=False)
V = np.asarray(hi.vertices, np.float64); F = np.asarray(hi.faces, np.int64)
UV = np.asarray(hi.visual.uv, np.float64)
mat = hi.visual.material
def arr(img, mode): return None if img is None else np.asarray(img.convert(mode), np.float32) / 255.
TEX_C = arr(mat.baseColorTexture, 'RGB'); TEX_MR = arr(getattr(mat, 'metallicRoughnessTexture', None), 'RGB')
HN = np.asarray(hi.vertex_normals, np.float64)
print('high', len(V), 'verts', len(F), 'tris')

# ---------- 拆分武器：rig.json 里的盒子（模型空间）圈出武器；整块几乎都在盒子里的连通分量也算武器 ----------
key = np.round(V, 6)
uq, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1)
Fw = inv[F]
n = len(uq)
e = np.concatenate([Fw[:, [0, 1]], Fw[:, [1, 2]], Fw[:, [2, 0]]])
g = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(n, n))
ncomp, lab = connected_components(g, directed=False)
cen = uq[Fw].mean(1)
gb = rig['gun']; bmin, bmax = np.array(gb['boxMin']), np.array(gb['boxMax'])
inside = np.all((cen >= bmin) & (cen <= bmax), 1)
fl = lab[Fw[:, 0]]
tot = np.bincount(fl, minlength=ncomp); ins = np.bincount(fl, weights=inside, minlength=ncomp)
gunComp = (ins / np.maximum(tot, 1)) >= gb.get('minComponentInside', 0.9)
isGun = inside | gunComp[fl]
print('components', ncomp, 'gun tris', int(isGun.sum()), 'body tris', int((~isGun).sum()))
tree = cKDTree(V)

def dilate(img, mask, n=8):
    img = img.copy(); mask = mask.copy()
    for _ in range(n):
        acc = np.zeros_like(img); c = np.zeros(mask.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(np.roll(img * mask[..., None], dy, 0), dx, 1); c += np.roll(np.roll(mask, dy, 0), dx, 1)
        add = (~mask) & (c > 0); img[add] = acc[add] / c[add][:, None]; mask = mask | add
    return img

def bake(faces, target, RES, outdir, name):
    Fs = Fw[faces]; Fs = Fs[(Fs[:, 0] != Fs[:, 1]) & (Fs[:, 1] != Fs[:, 2]) & (Fs[:, 0] != Fs[:, 2])]
    used = np.unique(Fs); remap = -np.ones(n, np.int64); remap[used] = np.arange(len(used))
    Pu, Fu = uq[used], remap[Fs]
    P, T = fs.simplify(Pu.astype(np.float32), Fu, target_count=min(target, len(Fu)), agg=7)
    lo = trimesh.Trimesh(np.asarray(P, np.float64), T, process=True); lo.remove_unreferenced_vertices()
    P, T = np.asarray(lo.vertices), np.asarray(lo.faces); LN = np.asarray(lo.vertex_normals)
    vmap, Tn, Un = xatlas.parametrize(P, T); P2, N2 = P[vmap], LN[vmap]
    px = Un * (RES - 1)
    pos = np.zeros((RES, RES, 3)); nrm = np.zeros((RES, RES, 3)); fid = -np.ones((RES, RES), np.int64)
    for i, tri in enumerate(Tn):
        a, b, c = px[tri]
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, RES - 1) + 1), np.arange(max(y0, 0), min(y1, RES - 1) + 1))
        q = np.stack([xs.ravel() + .5, ys.ravel() + .5], 1)
        v0, v1 = b - a, c - a; d = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(d) < 1e-12: continue
        w = q - a; l1 = (w[:, 0] * v1[1] - v1[0] * w[:, 1]) / d; l2 = (v0[0] * w[:, 1] - w[:, 0] * v0[1]) / d; l0 = 1 - l1 - l2
        m = (l0 >= -.01) & (l1 >= -.01) & (l2 >= -.01)
        if not m.any(): continue
        L = np.stack([l0[m], l1[m], l2[m]], 1); yy, xx = ys.ravel()[m], xs.ravel()[m]
        pos[yy, xx] = L @ P2[tri]; nrm[yy, xx] = L @ N2[tri]; fid[yy, xx] = i
    cov = fid >= 0
    Q = pos[cov]; QN = nrm[cov] / (np.linalg.norm(nrm[cov], axis=1, keepdims=True) + 1e-12)
    dist, idx = tree.query(Q, k=16, workers=-1)
    dots = np.einsum('qkj,qj->qk', HN[idx], QN)
    best = idx[np.arange(len(idx)), (dist + (dots < 0.2) * 10.0).argmin(1)]
    huv = UV[best]
    def sample(tex):
        hh, ww = tex.shape[:2]
        return tex[np.clip(((1 - huv[:, 1]) * (hh - 1)).round().astype(int), 0, hh - 1), np.clip((huv[:, 0] * (ww - 1)).round().astype(int), 0, ww - 1)]
    out_c = np.zeros((RES, RES, 3)); out_c[cov] = sample(TEX_C)
    out_mr = np.zeros((RES, RES, 3)); out_mr[cov] = sample(TEX_MR) if TEX_MR is not None else [0, 1, 0]
    fa = Tn[fid[cov]]
    e1, e2 = P2[fa[:, 1]] - P2[fa[:, 0]], P2[fa[:, 2]] - P2[fa[:, 0]]
    d1, d2 = Un[fa[:, 1]] - Un[fa[:, 0]], Un[fa[:, 2]] - Un[fa[:, 0]]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = 1.0 / np.where(np.abs(det) < 1e-12, 1e-12, det)
    Tg = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) * r[:, None]
    Tg = Tg - QN * np.einsum('ij,ij->i', Tg, QN)[:, None]; Tg /= np.linalg.norm(Tg, axis=1, keepdims=True) + 1e-12
    Bt = np.cross(QN, Tg) * np.sign(det)[:, None]; hn = HN[best]   # UV 镜像的图块：副切线反向
    ts = np.stack([np.einsum('ij,ij->i', hn, Tg), np.einsum('ij,ij->i', hn, Bt), np.einsum('ij,ij->i', hn, QN)], 1)
    ts[:, 2] = np.abs(ts[:, 2]); ts /= np.linalg.norm(ts, axis=1, keepdims=True) + 1e-12
    out_n = np.zeros((RES, RES, 3)); out_n[..., 2] = 1; out_n[cov] = ts; out_n = out_n * .5 + .5
    c_img, mr_img, n_img = [np.clip(dilate(x, cov), 0, 1) for x in (out_c, out_mr, out_n)]
    os.makedirs(outdir, exist_ok=True)
    Image.fromarray((c_img * 255).astype(np.uint8)[::-1]).save(os.path.join(outdir, name + '_baseColor.png'))
    # Unity Standard：R = 金属度，A = 光滑度（1 - 粗糙度）；glTF 里 G = 粗糙度，B = 金属度
    ms = np.zeros((RES, RES, 4)); ms[..., 0] = mr_img[..., 2]; ms[..., 3] = 1 - mr_img[..., 1]
    Image.fromarray((ms * 255).astype(np.uint8)[::-1], 'RGBA').save(os.path.join(outdir, name + '_metalSmooth.png'))
    Image.fromarray((n_img * 255).astype(np.uint8)[::-1]).save(os.path.join(outdir, name + '_normal.png'))
    # Unity 用的网格：.bytes（Unity 左手坐标：x 取反、三角形绕序反转）。格式：'RSM1', nV, nI, pos[nV*3], nrm[nV*3], uv[nV*2], idx[nI]（int32）
    Pu3 = P2 * [-1, 1, 1]; Nu3 = N2 * [-1, 1, 1]; Iu = Tn[:, [0, 2, 1]].astype(np.int32).ravel()
    with open(os.path.join(outdir, name + '.bytes'), 'wb') as f:
        f.write(b'RSM1'); f.write(np.array([len(Pu3), len(Iu)], np.int32).tobytes())
        f.write(Pu3.astype(np.float32).tobytes()); f.write(Nu3.astype(np.float32).tobytes()); f.write(Un.astype(np.float32).tobytes()); f.write(Iu.tobytes())
    print('  ', name, len(P2), 'verts', len(Tn), 'tris', 'tex', RES, 'coverage %.1f%%' % (100 * cov.mean()))
    return len(Tn)

out = os.path.join(root, cfg['output'])
report = []
for L in cfg['lods']:
    d = os.path.join(out, L['name']); print(L['name'])
    bt = bake(np.where(~isGun)[0], L['bodyTris'], L['tex'], d, 'body')
    gt = bake(np.where(isGun)[0], L['gunTris'], max(256, L['tex'] // 2), d, 'gun')
    report.append({'lod': L['name'], 'bodyTris': bt, 'gunTris': gt, 'tex': L['tex']})
import shutil; shutil.copyfile(os.path.join(art, 'rig.json'), os.path.join(out, 'rig.json'))   # Unity 读这一份
json.dump({'sourceSha256': h, 'rigVersion': rig['version'], 'lods': report}, open(os.path.join(out, 'bake_report.json'), 'w'), indent=2)
print('done')
