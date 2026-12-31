"""Quick look at baked models without the game. Usage: view.py MODELS_DIR OUT.png NAME[:yaw[:pitch]]...

A plain software renderer: one sun, soft sky, no shadows. The thermostat's screen stays dark, because the game draws it. Good for checking colour and wear, not for judging the final light.
"""
import sys, os, json, struct
import numpy as np
from PIL import Image

def read(path):
    b = open(path, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; j = json.loads(b[20:20+n]); d = b[28+n:]
    def acc(i):
        a = j['accessors'][i]; k = {'VEC3': 3, 'VEC2': 2, 'SCALAR': 1}[a['type']]
        return np.frombuffer(d, '<f4' if a['componentType'] == 5126 else '<u4', a['count']*k, j['bufferViews'][a['bufferView']]['byteOffset']).reshape(-1, 3 if k == 1 else k)
    for nd in j['nodes']:
        p = j['meshes'][nd['mesh']]['primitives'][0]; at = p['attributes']; m = j['materials'][p['material']]
        yield nd['name'], m, acc(at['POSITION'])+np.array(nd.get('translation', (0, 0, 0))), acc(at['NORMAL']), acc(at['TEXCOORD_0']) if 'TEXCOORD_0' in at else None, acc(p['indices']).astype(int)

def draw(folder, name, yaw, pitch, size=700):
    y, p = np.radians((yaw, pitch)); R = np.array([[1, 0, 0], [0, np.cos(p), -np.sin(p)], [0, np.sin(p), np.cos(p)]])@np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    parts = [q for q in read(os.path.join(folder, name+'.glb')) if q[1]['name'] not in ('Glass', 'Flame')]
    pts = np.concatenate([q[2] for q in parts])@R.T; lo, hi = pts.min(0), pts.max(0); k = size*.94/max(hi[0]-lo[0], hi[1]-lo[1]); mid = (lo+hi)/2; S = size*2; k *= 2
    img = np.tile(np.array([.43, .47, .52]), (S, S, 1)); zb = np.full((S, S), -1e9); sheets = {}
    def sheet(f):
        if f not in sheets: sheets[f] = np.asarray(Image.open(os.path.join(folder, f)).convert('RGB')).astype(float)/255
        return sheets[f]
    sun = np.array([-.45, .62, .64]); sun /= np.linalg.norm(sun)
    for node, m, P, N, UV, F in parts:
        V = P@R.T; X = (V[:, 0]-mid[0])*k+S/2; Y = S/2-(V[:, 1]-mid[1])*k; Z = V[:, 2]; n = m['name']
        tex = sheet({'Baked': name+'_albedo.jpg', 'Dial': 'dials.jpg', 'DialT': 'climate.jpg'}[n]) if n in ('Baked', 'Dial', 'DialT') else None; rm = sheet(name+'_surface.jpg') if n == 'Baked' else None
        flat = np.clip(np.array(m['pbrMetallicRoughness'].get('baseColorFactor', (1, 1, 1, 1))[:3])+np.array(m.get('emissiveFactor', (0, 0, 0)))*.5, 0, 1)**(1/2.2)
        for t in F:
            a, b, c = t; den = (X[b]-X[a])*(Y[c]-Y[a])-(X[c]-X[a])*(Y[b]-Y[a])
            if den >= -1e-9: continue
            x0, x1 = int(max(0, min(X[t]))), int(min(S-1, max(X[t])+1)); y0, y1 = int(max(0, min(Y[t]))), int(min(S-1, max(Y[t])+1))
            if x1 < x0 or y1 < y0: continue
            gx, gy = np.meshgrid(np.arange(x0, x1+1)+.5, np.arange(y0, y1+1)+.5)
            u = ((gx-X[a])*(Y[c]-Y[a])-(X[c]-X[a])*(gy-Y[a]))/den; v = ((X[b]-X[a])*(gy-Y[a])-(gx-X[a])*(Y[b]-Y[a]))/den; w = 1-u-v; z = w*Z[a]+u*Z[b]+v*Z[c]
            q = zb[y0:y1+1, x0:x1+1]; ok = (u >= -1e-6) & (v >= -1e-6) & (w >= -1e-6) & (z > q)
            if not ok.any(): continue
            q[ok] = z[ok]; L = np.stack([w[ok], u[ok], v[ok]], 1); nn = L@N[t]; nn /= np.linalg.norm(nn, axis=1)[:, None]+1e-9; ao = 1.
            if tex is not None:
                st = L@UV[t]; h, wd = tex.shape[:2]; col = tex[np.clip(((1-st[:, 1])*h).astype(int), 0, h-1), np.clip((st[:, 0]*wd).astype(int), 0, wd-1)]
                if rm is not None: h, wd = rm.shape[:2]; ao = rm[np.clip(((1-st[:, 1])*h).astype(int), 0, h-1), np.clip((st[:, 0]*wd).astype(int), 0, wd-1), 2][:, None]
            else: col = np.tile(flat, (len(L), 1))
            nn = nn@R.T; lit = np.clip(nn@sun, 0, 1)[:, None]*.95+(.42+.16*nn[:, 1:2])*ao; half = sun+np.array([0, 0, 1]); half /= np.linalg.norm(half)
            img[y0:y1+1, x0:x1+1][ok] = np.clip(col**2.2*lit*1.05+np.clip(nn@half, 0, 1)[:, None]**40*.06, 0, 1)**(1/2.2)
    return Image.fromarray((img*255).astype(np.uint8)).resize((size, size), Image.LANCZOS)

if __name__ == '__main__':
    folder, out, *want = sys.argv[1:]; ims = []
    for w in want: n, *a = w.split(':'); ims.append(draw(folder, n, *[float(x) for x in (a+['-32', '18'][len(a):])[:2]]))
    c = min(3, len(ims)); sheet = Image.new('RGB', (c*700, -(-len(ims)//c)*700))
    for i, im in enumerate(ims): sheet.paste(im, (i % c*700, i//c*700))
    sheet.save(out)
