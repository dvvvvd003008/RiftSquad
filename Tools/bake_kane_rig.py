# 裂隙小队 · 第三人称凯恩骨架 + 动作：把带骨架凯恩（Art/Kane/src/凯恩骨架动作.glb）的骨骼和 20 个动作接到游戏里的高精度凯恩上
# 用法: python Tools/bake_kane_rig.py Art/Kane
# 做法：
#   1. 用对应关节（髋、颈、头、肩、肘、腕、大腿、膝、脚）求一个相似变换（缩放 + 旋转 + 平移），把骨架模型摆到高模的网格空间
#   2. 每个 LOD 的每个顶点：找骨架模型上最近的 6 个顶点，按距离加权抄它们的蒙皮权重（保留最多 4 根骨）
#   3. 动作按 30 帧 / 秒采样成「每根骨的局部旋转 + 髋部位置」，去掉根运动（髋部水平位移去线性趋势）
# 输出 Assets/RiftSquad/Resources/Kane/Rig/：
#   skel.json        骨骼名、父骨、绑定姿势（高模网格空间，Unity 坐标）
#   LOD{n}_skin.bytes  'RSK1', nV, 然后 bi[nV*4](uint8), bw[nV*4](float)，顶点顺序和 Kane/Game/LOD{n}/body.bytes 一致
#   anim.bytes       'RSA2', nClip, 每个：名字(uint8 长度 + utf8)、nFrame(int)、fps(float)、loop(uint8)，然后每帧 髋位置 3f + nJ×四元数 4f
# 原始文件只读不改；SHA256 先和 manifest.json 核对。
import sys, os, json, struct, hashlib
import numpy as np

root = sys.argv[1] if len(sys.argv) > 1 else 'Art/Kane'
SRC = os.path.join(root, 'src', '凯恩骨架动作.glb')
GAME = os.path.join('Assets', 'RiftSquad', 'Resources', 'Kane', 'Game')
OUT = os.path.join('Assets', 'RiftSquad', 'Resources', 'Kane', 'Rig')

man = json.load(open(os.path.join(root, 'manifest.json'), encoding='utf-8'))
want = None
for f in man.get('sources', man.get('files', [])):
    if isinstance(f, dict) and f.get('file', f.get('name', '')).endswith('凯恩骨架动作.glb'): want = f.get('sha256')
raw = open(SRC, 'rb').read()
if want and want.upper() != hashlib.sha256(raw).hexdigest().upper(): sys.exit('SHA256 不匹配，停止：' + SRC)

b = raw
jl = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + jl])
bo = 20 + jl; bl = struct.unpack('<I', b[bo:bo + 4])[0]; BIN = b[bo + 8: bo + 8 + bl]
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def acc(i):
    a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]
    off = v.get('byteOffset', 0) + a.get('byteOffset', 0); n = NC[a['type']]; dt = np.dtype(CT[a['componentType']])
    stride = v.get('byteStride', 0)
    if stride and stride != dt.itemsize * n:
        out = np.stack([np.frombuffer(BIN, dt, count=n, offset=off + k * stride) for k in range(a['count'])])
    else:
        out = np.frombuffer(BIN, dt, count=a['count'] * n, offset=off).reshape(a['count'], n)
    if a.get('normalized'): out = out.astype(np.float32) / np.iinfo(dt).max
    return out.astype(np.float32) if dt == np.float32 or a.get('normalized') else out

# ---------------- 四元数 / 矩阵 ----------------
def q2m(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def m2q(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2; return np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s])
    i = int(np.argmax([m[0, 0], m[1, 1], m[2, 2]]))
    if i == 0:
        s = np.sqrt(1 + m[0, 0] - m[1, 1] - m[2, 2]) * 2; return np.array([0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s])
    if i == 1:
        s = np.sqrt(1 + m[1, 1] - m[0, 0] - m[2, 2]) * 2; return np.array([(m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s])
    s = np.sqrt(1 + m[2, 2] - m[0, 0] - m[1, 1]) * 2; return np.array([(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s, (m[1, 0] - m[0, 1]) / s])
def slerp(a, b, t):
    d = np.dot(a, b)
    if d < 0: b = -b; d = -d
    if d > 0.9995: r = a + (b - a) * t; return r / np.linalg.norm(r)
    th = np.arccos(d); return (np.sin((1 - t) * th) * a + np.sin(t * th) * b) / np.sin(th)
def trs(t, q, s):
    M = np.eye(4); M[:3, :3] = q2m(q) * s; M[:3, 3] = t; return M
MX = np.diag([-1.0, 1, 1])   # glTF（右手）→ Unity（左手）：x 取反

# ---------------- 骨架模型 ----------------
prim = J['meshes'][0]['primitives'][0]; A = prim['attributes']
P = acc(A['POSITION']); JI = acc(A['JOINTS_0']).astype(int); W = acc(A['WEIGHTS_0']).astype(np.float64)
W = W / (W.sum(1, keepdims=True) + 1e-9)
skin = J['skins'][0]; joints = skin['joints']; IBM = acc(skin['inverseBindMatrices']).reshape(-1, 4, 4)
nJ = len(joints); names = [J['nodes'][j]['name'] for j in joints]; jix = {n: k for k, n in enumerate(names)}
nodes = J['nodes']; par = {}
for i, n in enumerate(nodes):
    for c in n.get('children', []): par[c] = i
jpar = []
for j in joints:
    p = par.get(j)
    while p is not None and p not in joints: p = par.get(p)
    jpar.append(joints.index(p) if p is not None else -1)
Bind = [np.linalg.inv(IBM[k].T) for k in range(nJ)]   # 网格空间的绑定姿势（网格节点和骨架根都是单位变换）

def to_unity(M):   # 4x4 刚体（可能带缩放）→ Unity 坐标
    R = MX @ M[:3, :3] @ MX; t = MX @ M[:3, 3]; return R, t

# 对应关节：高模 rig_game.json 里的名字（文件里是原坐标，x 取反后才是 Unity / 网格空间）
rg = json.load(open(os.path.join(GAME, 'rig_game.json'), encoding='utf-8'))
HJ = {k: np.array([-v[0], v[1], v[2]]) for k, v in rg['joints'].items()}
pairs = [('hips', 'Hips'), ('neck', 'Neck'), ('head', 'Head'), ('shoulderL', 'LeftUpperArm'), ('shoulderR', 'RightUpperArm'),
         ('elbowL', 'LeftLowerArm'), ('elbowR', 'RightLowerArm'), ('handL', 'LeftHand'), ('handR', 'RightHand'),
         ('thighL', 'LeftUpperLeg'), ('thighR', 'RightUpperLeg'), ('kneeL', 'LeftLowerLeg'), ('kneeR', 'RightLowerLeg'), ('footL', 'LeftFoot'), ('footR', 'RightFoot')]
src = np.array([MX @ Bind[jix[g]][:3, 3] for _, g in pairs]); dst = np.array([HJ[h] for h, _ in pairs])
# Umeyama：dst ≈ s R src + t（只允许绕竖轴转，避免把人放倒）
ms, md = src.mean(0), dst.mean(0); X = src - ms; Y = dst - md
Hm = X[:, [0, 2]].T @ Y[:, [0, 2]]; U, S_, Vt = np.linalg.svd(Hm); R2 = (U @ Vt).T
if np.linalg.det(R2) < 0: Vt[-1] *= -1; R2 = (U @ Vt).T
RS = np.eye(3); RS[0, 0], RS[0, 2], RS[2, 0], RS[2, 2] = R2[0, 0], R2[0, 1], R2[1, 0], R2[1, 1]
s = np.sum(Y * (X @ RS.T)) / np.sum(X * X); ts = md - s * RS @ ms
res = np.linalg.norm((s * (RS @ src.T)).T + ts - dst, axis=1)
print('对齐：缩放 %.3f  转角 %.1f°  平均误差 %.3f  最大 %.3f（%s）' % (s, np.degrees(np.arctan2(RS[0, 2], RS[0, 0])), res.mean(), res.max(), pairs[int(res.argmax())][0]))
def to_hd(R, t): return RS @ R, s * (RS @ t) + ts

# 绑定姿势（高模网格空间）：只要旋转（去掉缩放）和位置
def ortho(R):
    U_, _, Vt_ = np.linalg.svd(R); return U_ @ Vt_
bindR, bindT = [], []
for k in range(nJ):
    R, t = to_unity(Bind[k]); R, t = to_hd(ortho(R), t); bindR.append(R); bindT.append(t)
os.makedirs(OUT, exist_ok=True)
skel = {'names': names, 'parent': jpar, 'pos': [list(map(float, t)) for t in bindT], 'rot': [list(map(float, m2q(R))) for R in bindR],
        'align': {'scale': float(s), 'meanErr': float(res.mean())}}
json.dump(skel, open(os.path.join(OUT, 'skel.json'), 'w', encoding='utf-8'), ensure_ascii=False)

# ---------------- 权重转移到高模每个 LOD ----------------
Pu = (P @ MX.T); Ph = (s * (RS @ Pu.T)).T + ts
Wd = np.zeros((len(P), nJ))
for c in range(4): np.add.at(Wd, (np.arange(len(P)), JI[:, c]), W[:, c])
side = np.sign(Ph[:, 0])
for l in range(4):
    bb = open(os.path.join(GAME, 'LOD%d' % l, 'body.bytes'), 'rb').read()
    nV, nI = struct.unpack('<ii', bb[4:12]); V = np.frombuffer(bb, np.float32, count=nV * 3, offset=12).reshape(-1, 3).astype(np.float64)
    out_i = np.zeros((nV, 4), np.uint8); out_w = np.zeros((nV, 4), np.float32); dmax = 0
    for a in range(0, nV, 2048):
        v = V[a:a + 2048]
        d2 = ((v[:, None, :] - Ph[None, :, :]) ** 2).sum(-1)
        k = np.argpartition(d2, 6, axis=1)[:, :6]; dk = np.take_along_axis(d2, k, 1)
        wk = 1.0 / (dk + 1e-6); wk /= wk.sum(1, keepdims=True)
        acc_w = (Wd[k] * wk[..., None]).sum(1)
        dmax = max(dmax, float(np.sqrt(dk.min(1)).max()))
        top = np.argsort(-acc_w, 1)[:, :4]; tw = np.take_along_axis(acc_w, top, 1); tw /= tw.sum(1, keepdims=True) + 1e-9
        out_i[a:a + 2048] = top; out_w[a:a + 2048] = tw
    with open(os.path.join(OUT, 'LOD%d_skin.bytes' % l), 'wb') as f:
        f.write(b'RSK1'); f.write(struct.pack('<i', nV)); f.write(out_i.tobytes()); f.write(out_w.tobytes())
    print('LOD%d 顶点 %d  最近点最远 %.3f m' % (l, nV, dmax))

# ---------------- 动作 ----------------
rest_local = {i: (np.array(n.get('translation', [0, 0, 0]), float), np.array(n.get('rotation', [0, 0, 0, 1]), float), np.array(n.get('scale', [1, 1, 1]), float)) for i, n in enumerate(nodes)}
order = []   # 根到叶
def visit(i):
    order.append(i)
    for c in nodes[i].get('children', []): visit(c)
for r in J['scenes'][0]['nodes']: visit(r)
LOOP = {'Running', 'Walking', 'Crouch_Walk_Left_with_Gun', 'Gesture_with_Hand_on_Gun', 'Rifle_Charge_inplace', 'Rifle_Charge', 'Walk_Backward_with_Gun_1_inplace',
        'Walk_Backward_with_Gun', 'Walk_Backward_with_Gun_1', 'run_fast_3', 'Spear_Walk', 'Crawl_Backward', 'Side_Shot', 'Male_Head_Down_Charge'}
FPS = 30.0
hipsK = jix['Hips']
clips = []
for an in J['animations']:
    ch = []
    for c in an['channels']:
        sm = an['samplers'][c['sampler']]; ch.append((c['target']['node'], c['target']['path'], acc(sm['input'])[:, 0], acc(sm['output'])))
    T = max(c[2][-1] for c in ch); nF = max(2, int(round(T * FPS)) + 1)
    frames = np.zeros((nF, 3 + 4 * nJ), np.float32)
    for f in range(nF):
        t = min(T, f / FPS); loc = {i: [v[0].copy(), v[1].copy(), v[2].copy()] for i, v in rest_local.items()}
        for node, path, ti, vo in ch:
            i1 = int(np.searchsorted(ti, t)); i1 = min(max(i1, 1), len(ti) - 1); i0 = i1 - 1
            u = 0 if ti[i1] <= ti[i0] else float(np.clip((t - ti[i0]) / (ti[i1] - ti[i0]), 0, 1))
            if path == 'rotation': loc[node][1] = slerp(vo[i0].astype(float), vo[i1].astype(float), u)
            elif path == 'translation': loc[node][0] = vo[i0] * (1 - u) + vo[i1] * u
            elif path == 'scale': loc[node][2] = vo[i0] * (1 - u) + vo[i1] * u
        Wm = {}
        for i in order:
            M = trs(*loc[i]); Wm[i] = Wm[par[i]] @ M if i in par else M
        R_hd, t_hd = [], []
        for k, j in enumerate(joints):
            R, t = to_unity(Wm[j]); R, t = to_hd(ortho(R), t); R_hd.append(R); t_hd.append(t)
        frames[f, 0:3] = t_hd[hipsK]
        for k in range(nJ):
            p = jpar[k]; Rl = R_hd[k] if p < 0 else R_hd[p].T @ R_hd[k]
            q = m2q(Rl); q /= np.linalg.norm(q); frames[f, 3 + 4 * k: 7 + 4 * k] = q
    # 四元数半球连续（插值不绕远路）
    for k in range(nJ):
        sl = slice(3 + 4 * k, 7 + 4 * k)
        for f in range(1, nF):
            if np.dot(frames[f, sl], frames[f - 1, sl]) < 0: frames[f, sl] *= -1
    # 去根运动：髋部水平位移去掉线性趋势，再平移到绑定姿势的髋部位置
    hp = frames[:, 0:3].copy(); tt = np.linspace(0, 1, nF)
    for ax in (0, 2):
        trend = hp[0, ax] + (hp[-1, ax] - hp[0, ax]) * tt
        hp[:, ax] = hp[:, ax] - trend + bindT[hipsK][ax]
    frames[:, 0:3] = hp
    drift = float(np.hypot(frames[-1, 0] - frames[0, 0], frames[-1, 2] - frames[0, 2]))
    clips.append((an['name'], nF, an['name'] in LOOP, frames))
    print('%-36s %3d 帧 %s  髋高 %.2f→%.2f' % (an['name'], nF, '循环' if an['name'] in LOOP else '单次', frames[:, 1].min(), frames[:, 1].max()))
with open(os.path.join(OUT, 'anim.bytes'), 'wb') as f:
    f.write(b'RSA2'); f.write(struct.pack('<ii', len(clips), nJ))
    for nm, nF, lp, fr in clips:
        e = nm.encode('utf-8'); f.write(struct.pack('<B', len(e))); f.write(e); f.write(struct.pack('<ifB', nF, FPS, 1 if lp else 0)); f.write(fr.astype(np.float32).tobytes())
print('输出', OUT)
