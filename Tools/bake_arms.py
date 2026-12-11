# 裂隙小队 · 第一人称手臂：从带骨架的凯恩模型（Art/Kane/src/凯恩骨架动作.glb）切出左右前臂 + 手 + 手指
# 用法: python Tools/bake_arms.py Art/Kane
# 输出: Assets/RiftSquad/Resources/Kane/Arms/
#   armR.bytes / armL.bytes   'RSA1', nV, nI, nB, pos[nV*3], nrm[nV*3], uv[nV*2], idx[nI], bi[nV*4](uint8), bw[nV*4](float)
#   arms.json                 每侧的骨骼名 + 绑定姿势下的关节位置（Unity 左手坐标：x 取反）
#   arm_baseColor / arm_metalSmooth / arm_normal.png（原贴图，按 Unity 约定上下翻转）
# 原始文件只读不改；输入文件的 SHA256 先和 manifest.json 核对。
import sys, os, json, struct, hashlib, io
import numpy as np
from PIL import Image

root = sys.argv[1] if len(sys.argv) > 1 else 'Art/Kane'
SRC = os.path.join(root, 'src', '凯恩骨架动作.glb')
OUT = os.path.join('Assets', 'RiftSquad', 'Resources', 'Kane', 'Arms')

man = json.load(open(os.path.join(root, 'manifest.json'), encoding='utf-8'))
want = None
for f in man.get('sources', man.get('files', [])):
    if isinstance(f, dict) and f.get('file', f.get('name', '')).endswith('凯恩骨架动作.glb'): want = f.get('sha256')
h = hashlib.sha256(open(SRC, 'rb').read()).hexdigest().upper()
if want and want.upper() != h: sys.exit('SHA256 不匹配，停止：' + SRC)

b = open(SRC, 'rb').read()
jl = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + jl])
bo = 20 + jl; bl = struct.unpack('<I', b[bo:bo + 4])[0]; BIN = b[bo + 8: bo + 8 + bl]
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def acc(i):
    a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]
    off = v.get('byteOffset', 0) + a.get('byteOffset', 0); n = NC[a['type']]; dt = np.dtype(CT[a['componentType']])
    stride = v.get('byteStride', 0)
    if stride and stride != dt.itemsize * n:
        raw = np.frombuffer(BIN, np.uint8, count=stride * (a['count'] - 1) + dt.itemsize * n, offset=off)
        out = np.stack([np.frombuffer(raw[k * stride:k * stride + dt.itemsize * n].tobytes(), dt) for k in range(a['count'])])
    else:
        out = np.frombuffer(BIN, dt, count=a['count'] * n, offset=off).reshape(a['count'], n)
    if a.get('normalized'): out = out.astype(np.float32) / np.iinfo(dt).max
    return out.astype(np.float32) if dt == np.float32 or a.get('normalized') else out

prim = J['meshes'][0]['primitives'][0]; A = prim['attributes']
P = acc(A['POSITION']); N = acc(A['NORMAL']); UV = acc(A['TEXCOORD_0']); JI = acc(A['JOINTS_0']).astype(int); W = acc(A['WEIGHTS_0']).astype(np.float32)
I = acc(prim['indices']).reshape(-1, 3).astype(int)
skin = J['skins'][0]; joints = skin['joints']; IBM = acc(skin['inverseBindMatrices']).reshape(-1, 4, 4)
names = [J['nodes'][j].get('name') for j in joints]
# 网格节点自身的世界变换（绑定姿势下顶点 = 网格空间；关节世界位置 = inv(IBM) 的平移，也在同一空间）
jpos = {names[k]: np.linalg.inv(IBM[k].T)[:3, 3] for k in range(len(joints))}
W = W / (W.sum(1, keepdims=True) + 1e-9)

FING = ['Thumb', 'Index', 'Middle', 'Ring', 'Little']; SEG = ['Proximal', 'Intermediate', 'Distal']
out = {'height': float(P[:, 1].max() - P[:, 1].min()), 'sides': {}}
os.makedirs(OUT, exist_ok=True)
for side, S in (('R', 'Right'), ('L', 'Left')):
    bones = [S + 'UpperArm', S + 'LowerArm', S + 'Hand'] + [S + f + s for f in FING for s in SEG]
    bidx = {names.index(n): k for k, n in enumerate(bones)}
    # 每个顶点在这只手臂骨骼上的权重和
    armw = np.zeros(len(P))
    for c in range(4):
        armw += np.where(np.isin(JI[:, c], list(bidx.keys())), W[:, c], 0)
    keepV = armw > 0.5
    # 再去掉上臂靠肩的部分：只保留离肘 12 cm 以内的上臂顶点（再往上会带进风衣肩部的碎片）（第一人称里看不到更远的地方）
    el = jpos[S + 'LowerArm']; sh = jpos[S + 'UpperArm']
    d_up = (P - el) @ ((sh - el) / np.linalg.norm(sh - el))
    keepV &= d_up < 0.12
    tri = I[keepV[I].all(1)]
    used = np.unique(tri); remap = -np.ones(len(P), int); remap[used] = np.arange(len(used))
    tri = remap[tri]
    Pk, Nk, Uk = P[used], N[used], UV[used]
    bi = np.zeros((len(used), 4), np.uint8); bw = np.zeros((len(used), 4), np.float32)
    for r, v in enumerate(used):
        pairs = {}
        for c in range(4):
            j = JI[v, c]; w = W[v, c]
            if w <= 0: continue
            k = bidx.get(j, 0)   # 肩 / 胸上的权重归到上臂
            pairs[k] = pairs.get(k, 0) + w
        s = sorted(pairs.items(), key=lambda x: -x[1])[:4]; tot = sum(x[1] for x in s) or 1
        for c, (k, w) in enumerate(s): bi[r, c] = k; bw[r, c] = w / tot
    Pu = Pk * [-1, 1, 1]; Nu = Nk * [-1, 1, 1]; Iu = tri[:, [0, 2, 1]].astype(np.int32).ravel()
    with open(os.path.join(OUT, 'arm' + side + '.bytes'), 'wb') as f:
        f.write(b'RSA1'); f.write(np.array([len(Pu), len(Iu), len(bones)], np.int32).tobytes())
        f.write(Pu.astype(np.float32).tobytes()); f.write(Nu.astype(np.float32).tobytes()); f.write(Uk.astype(np.float32).tobytes())
        f.write(Iu.tobytes()); f.write(bi.tobytes()); f.write(bw.tobytes())
    out['sides'][side] = {'bones': bones, 'joints': {n: [float(-jpos[n][0]), float(jpos[n][1]), float(jpos[n][2])] for n in bones}}
    # 指尖：远节指骨方向上最远的顶点
    tips = {}
    for f_ in FING:
        dn = S + f_ + 'Distal'; inn = S + f_ + 'Intermediate'
        k = bones.index(dn); m = (bi[:, 0] == k) & (bw[:, 0] > 0.5)
        dv = jpos[dn] - jpos[inn]; dv /= np.linalg.norm(dv)
        if m.any():
            proj = (Pk[m] - jpos[dn]) @ dv; tp = jpos[dn] + dv * max(0.01, float(proj.max()))
        else: tp = jpos[dn] + dv * 0.02
        tips[f_] = [float(-tp[0]), float(tp[1]), float(tp[2])]
    out['sides'][side]['tips'] = tips
    print(side, 'verts', len(Pu), 'tris', len(Iu) // 3)

json.dump(out, open(os.path.join(OUT, 'arms.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
# 贴图
mat = J['materials'][0]; pbr = mat.get('pbrMetallicRoughness', {})
def img(ti):
    src = J['textures'][ti]['source']; im = J['images'][src]; v = J['bufferViews'][im['bufferView']]
    return Image.open(io.BytesIO(BIN[v.get('byteOffset', 0): v.get('byteOffset', 0) + v['byteLength']]))
img(pbr['baseColorTexture']['index']).convert('RGB').transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(OUT, 'arm_baseColor.png'))
mr = np.asarray(img(pbr['metallicRoughnessTexture']['index']).convert('RGB')).astype(np.float32) / 255
ms = np.zeros(mr.shape[:2] + (4,)); ms[..., 0] = mr[..., 2] * pbr.get('metallicFactor', 1); ms[..., 3] = (1 - mr[..., 1] * pbr.get('roughnessFactor', 1)) * 0.7   # 第一人称离镜头很近，原光滑度看起来像锡纸，压到 70%
Image.fromarray((ms * 255).astype(np.uint8)[::-1], 'RGBA').save(os.path.join(OUT, 'arm_metalSmooth.png'))
if 'normalTexture' in mat: img(mat['normalTexture']['index']).convert('RGB').transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(OUT, 'arm_normal.png'))
print('textures ok; normal', 'normalTexture' in mat)
