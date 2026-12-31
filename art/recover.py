"""Rebuild the raw, unpainted model from a shipped one, for machines without Sculta.

Usage: recover.py SHIPPED_MODELS_DIR SOURCE_DIR OUT_DIR NAME...
bake.py writes its charts part by part, sorted by name as Sculta exports them, so each chart can be matched to its part by
walking both lists together and comparing place and paint. The result is what `sculta eval` would hand to bake.py,
apart from faces that rest on the floor or the wall, which bake.py drops anyway.
Pass the models from before a repaint. The colours below are the ones those were baked with.
"""
import sys, os, re, json, struct
import numpy as np
from PIL import Image
import instruments

OLD = {'Enamel': (.440,.475,.385), 'Safety': (.800,.560,.130), 'Vermilion': (.600,.120,.085), 'Toggle': (.620,.095,.070), 'Iron': (.235,.232,.225),
       'Steel': (.720,.715,.695), 'Pewter': (.640,.620,.570), 'Almond': (.640,.625,.565), 'Slate': (.285,.335,.365), 'Galv': (.690,.700,.705), 'Foam': (.090,.088,.085),
       'Plastic': (.200,.205,.210), 'Copper': (.800,.500,.350), 'Oxide': (.400,.250,.170), 'Ivory': (.800,.755,.620), 'Rubber': (.125,.123,.120), 'Concrete': (.470,.455,.425),
       'CellGlass': (.020,.030,.060), 'Cell': (.045,.085,.200)}

def macros(folder):
    return dict(re.findall(r'^(\w+) = mat\("(\w+)"', open(os.path.join(folder, 'materials.txt')).read(), re.M))

class Shape:
    """Signed distance to the shapes a .sculta file describes, in millimetres. Bevels are ignored: they only cut a few off."""
    def __init__(s, items, mat=None): s.items = items; s.mat = mat       # items: (distance function, inverse rotation, offset)
    def __or__(s, f): return f(s)
    def far(s, p):
        return np.min([d((p-t)@R) for d, R, t in s.items], axis=0)
class Step:
    def __init__(s, f): s.f = f
    def __call__(s, x): return s.f(x)
    def __or__(s, g): return Step(lambda x: g(s.f(x)))
    def __ror__(s, x): return s.f(flat(x))
def flat(x):
    if isinstance(x, Shape): return x
    q = [flat(i) for i in x]; return Shape([i for p in q for i in p.items], next((p.mat for p in q if p.mat), None))
def boxed(w, d, h):
    k = np.array([w, d, h])/2
    def f(p): q = np.abs(p)-k; return np.linalg.norm(np.maximum(q, 0), axis=1)+np.minimum(q.max(1), 0)
    return f
def round_(r0, r1, h):
    def f(p):
        r = r0+(r1-r0)*np.clip(p[:, 2]/h+.5, 0, 1); q = np.stack([np.hypot(p[:, 0], p[:, 1])-r, np.abs(p[:, 2])-h/2], 1)
        return np.linalg.norm(np.maximum(q, 0), axis=1)+np.minimum(q.max(1), 0)
    return f
def one(f, at=(0, 0, 0), R=np.eye(3)): return Shape([(f, R, np.array(at, float))])
AXIS = {'z': np.eye(3), 'x': np.array([[0, 0, 1.], [1, 0, 0], [0, 1, 0]]), 'y': np.array([[1., 0, 0], [0, 0, 1], [0, 1, 0]])}
def pipe(points, r, segs=0):
    P = np.array(points, float)
    def f(p):
        best = np.full(len(p), 1e9)
        for a, b in zip(P, P[1:]): d = b-a; t = np.clip((p-a)@d/(d@d), 0, 1); best = np.minimum(best, np.linalg.norm(p-a-t[:, None]*d, axis=1))
        return best-r
    return one(f)
def slab(points, z0, z1):
    q = np.array(points, float); lo, hi = q.min(0), q.max(0); return one(boxed(*(hi-lo), z1-z0), ((lo[0]+hi[0])/2, (lo[1]+hi[1])/2, (z0+z1)/2))
def turn(a, b, c):
    a, b, c = np.radians((a, b, c)); s, k = np.sin, np.cos
    M = np.array([[k(c), -s(c), 0], [s(c), k(c), 0], [0, 0, 1]])@np.array([[k(b), 0, s(b)], [0, 1, 0], [-s(b), 0, k(b)]])@np.array([[1, 0, 0], [0, k(a), -s(a)], [0, s(a), k(a)]])
    return Step(lambda x: Shape([(d, M@R, M@t) for d, R, t in x.items], x.mat))
def without(x, y):
    return Shape([(lambda p, d=d, R=R, t=t: np.maximum(d((p-t)@R), -y.far(p)), np.eye(3), np.zeros(3)) for d, R, t in x.items], x.mat)
def paint(name, **_): return Step(lambda x: Shape(x.items, name))
WORDS = dict(box=lambda w, d, h, at=(0, 0, 0): one(boxed(w, d, h), at), cyl=lambda r, h, segs=16, axis='z', at=(0, 0, 0): one(round_(r, r, h), at, AXIS[axis]),
             cone=lambda a, b, h, segs=16: one(round_(a, b, h)), tube=pipe, extrude2d=slab, rot=turn, mat=paint, all=0, center=0, sharp=0, units=lambda u: None,
             torus=lambda R, r, segs=0, rings=0: one(lambda p: np.hypot(np.hypot(p[:, 0], p[:, 1])-R, p[:, 2])-r), bevel=lambda *a: Step(lambda x: x),
             move=lambda *v: Step(lambda x: Shape([(d, R, t+np.array(v, float)) for d, R, t in x.items], x.mat)), range=range,
             cut=lambda *y: Step(lambda x: without(x, flat(y))), align_z0=lambda z: Step(lambda x: Shape([(d, R, t+np.array([0, 0, z+1710.])) for d, R, t in x.items], x.mat)),
             words=lambda s, h, x, y, z: one(boxed(len(s)*h*.95, 6, h*1.4), (x, y, z)))

def parts_of(folder, name, known):
    text = {k: v for k, v in re.findall(r'^(\w+) = (.+)$', open(os.path.join(folder, 'materials.txt')).read(), re.M)}; space = dict(WORDS); out = []
    for line in open(os.path.join(folder, name+'.sculta')):
        if line.startswith(('def ', '#')) or '=' not in line.split('#')[0]: continue
        for k, v in text.items(): line = line.replace('| %s()' % k, '| '+v)
        part, code = line.split('=', 1); part = part.strip(); x = flat(eval(code.strip(), space)); space[part] = x
        if x.mat: out.append((part, x.mat, x))
    return out

def read(path):
    b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; j = json.loads(b[20:20+n]); d = b[28+n:]
    def acc(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = {'VEC3': 3, 'VEC2': 2, 'SCALAR': 1}[a['type']]
        r = np.frombuffer(d, '<f4' if a['componentType'] == 5126 else '<u4', a['count']*k, v['byteOffset']); return r.reshape(-1, 3 if k == 1 else k)
    for nd in j['nodes']:
        p = j['meshes'][nd['mesh']]['primitives'][0]; at = p['attributes']; mat = j['materials'][p['material']]['name']
        P = acc(at['POSITION']).astype(float)+np.array(nd.get('translation', (0, 0, 0)))
        yield nd['name'], mat, P, acc(at['NORMAL']).astype(float), acc(at['TEXCOORD_0']) if 'TEXCOORD_0' in at else None, acc(p['indices']).astype(int)

def charts(F, n):
    """Vertices are never shared between charts and each chart's block is contiguous, so split where no triangle spans."""
    reach = np.arange(n); np.maximum.at(reach, F.min(1), F.max(1)); far = np.maximum.accumulate(reach)
    start = np.r_[0, np.nonzero(far[:-1] == np.arange(n-1))[0]+1]
    own = np.searchsorted(start, F[:, 0], 'right')-1
    return [np.nonzero(own == i)[0] for i in range(len(start)) if (own == i).any()]

def look(img, UV, F):
    """How far each paint is from this chart: the best-kept fifth of its texels speaks for the coat."""
    s = img.shape[0]; w = np.array([(1/3, 1/3, 1/3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6), (.8, .1, .1), (.1, .8, .1), (.1, .1, .8)]); t = UV[F]
    q = np.einsum('kw,fwc->fkc', w, t).reshape(-1, 2)
    if len(q) > 4000: q = q[::len(q)//4000]
    c = img[np.clip(((1-q[:, 1])*s).astype(int), 0, s-1) if FLIP else np.clip((q[:, 1]*s).astype(int), 0, s-1), np.clip((q[:, 0]*s).astype(int), 0, s-1)]
    def cost(m):
        base = np.array(OLD[m]); k = np.clip((c@base)/(base@base), .72, 1.25)[:, None]      # Fading changes brightness, hue less.
        e = np.linalg.norm(c-base*k, axis=1)+.25*np.abs(k[:, 0]-1); return float(np.sort(e)[:max(1, len(e)//5)].mean())
    return {m: cost(m) for m in OLD}
FLIP = True

def cloud(V):
    from scipy import spatial
    t = spatial.cKDTree(np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1)*1000); return one(lambda p: t.query(p)[0])
def gap(shape, mm, F, cs):
    """Mean distance from each chart's corners to the part's surface: 0 on it, 1 from 25 mm away."""
    d = np.clip(np.abs(shape.far(mm))/25, 0, 1)
    return np.array([d[np.unique(F[c])].mean() for c in cs])

def match(cost, names):
    """Cheapest walk through the parts in order. A part may own any number of charts, or none that survived."""
    n, m = len(cost), len(names); D = np.full((n+1, m), np.inf); B = np.zeros((n+1, m), int); D[0] = np.arange(m)*.02
    for i in range(1, n+1):
        c = np.array(cost[i-1])
        best = 0
        for j in range(m):
            # From the same part, or from an earlier one, with a small price for each part skipped on the way.
            opts = D[i-1, :j+1]+np.where(np.arange(j+1) == j, 0, (j-np.arange(j+1)-1)*.02+.002); k = int(np.argmin(opts)); D[i, j] = opts[k]+c[j]; B[i, j] = k
    j = int(np.argmin(D[n])); way = []
    for i in range(n, 0, -1): way.append(j); j = B[i, j]
    return way[::-1], D[n].min()/n

def recover(shipped, source, out, name):
    names = [p for p in parts_of(source, name, macros(source)) if p[1] not in ('Signal', 'Lamp')]; names.sort(key=lambda p: p[0]); img = np.asarray(Image.open(os.path.join(shipped, name+'_albedo.jpg')).convert('RGB')).astype(float)/255
    extra = [(n, m, None if n not in ('Bezel', 'Ring', 'Tub', 'Top') and 'Fan' not in n else cloud(V)) for n, m, V, *_ in instruments.build(name)[0]]; made = {}; report = []; glow = []
    for node, mat, P, N, UV, F in read(os.path.join(shipped, name+'.glb')):
        if mat in ('Signal', 'Lamp'): glow.append((node, mat, P, N, F)); continue
        if mat != 'Baked': continue
        here = [p for p in names+extra if instruments.group(name, p[0])[0] == node]; mine = sum(instruments.group(name, p[0])[0] == node for p in names)
        mm = np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)*1000
        cs = charts(F, len(P)); tone = [look(img, UV, F[c]) for c in cs]; near = np.array([gap(p[2], mm, F, cs) for p in here]).T
        way, mean = match([[near[i, k]+.5*tone[i][p[1]] for k, p in enumerate(here)] for i in range(len(cs))], here); report.append((node, len(cs), round(float(mean), 3)))
        for c, j in zip(cs, way):
            if j >= mine: continue      # instruments.py builds these again.
            made.setdefault(here[j][:2], []).append((P, N, F[c]))
    used = {a for a, _ in made}; lost = [a for a, *_ in names if a not in used]
    print(name, report, 'parts', len(used), 'missing', lost, flush=True)
    j = dict(asset=dict(version='2.0'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], materials=[], accessors=[], bufferViews=[], buffers=[]); blob = b''
    def add(a, kind, comp):
        nonlocal blob
        j['bufferViews'].append(dict(buffer=0, byteOffset=len(blob), byteLength=a.nbytes)); blob += a.tobytes(); j['accessors'].append(dict(bufferView=len(j['bufferViews'])-1, componentType=comp, count=a.shape[0] if a.ndim > 1 else a.size, type=kind)); return len(j['accessors'])-1
    def put(node, mat, V, Q, T):
        ids = [m['name'] for m in j['materials']]
        if mat not in ids: j['materials'].append(dict(name=mat)); ids.append(mat)
        j['meshes'].append(dict(primitives=[dict(attributes=dict(POSITION=add(V.astype('<f4'), 'VEC3', 5126), NORMAL=add(Q.astype('<f4'), 'VEC3', 5126)), indices=add(T.astype('<u4').ravel(), 'SCALAR', 5125), material=ids.index(mat))]))
        j['nodes'].append(dict(name=node, mesh=len(j['meshes'])-1)); j['scenes'][0]['nodes'].append(len(j['nodes'])-1)
    for a, m, _ in names:
        if (a, m) not in made: continue
        V = []; Q = []; T = []; k = 0
        for P, N, F in made[a, m]: ids, inv = np.unique(F, return_inverse=True); V.append(P[ids]); Q.append(N[ids]); T.append(inv.reshape(-1, 3)+k); k += len(ids)
        put(a, m, np.concatenate(V), np.concatenate(Q), np.concatenate(T))
    for node, mat, P, N, F in glow: put(node, mat, P, N, F)
    j['buffers'].append(dict(byteLength=len(blob))); t = json.dumps(j, separators=(',', ':')).encode(); t += b' '*(-len(t) % 4)
    open(os.path.join(out, name+'.glb'), 'wb').write(struct.pack('<III', 0x46546C67, 2, 28+len(t)+len(blob))+struct.pack('<II', len(t), 0x4E4F534A)+t+struct.pack('<II', len(blob), 0x004E4942)+blob)

if __name__ == '__main__':
    os.makedirs(sys.argv[3], exist_ok=True)
    for n in sys.argv[4:]: recover(*sys.argv[1:4], n)
