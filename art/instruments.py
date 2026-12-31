"""Real instrument hardware for each machine: recessed bezels, printed faces, glass, needles and lamps.

Positions are Sculta millimetres (x right, y toward the back, z up). Meshes come out in glTF metres.
build(name) returns (baked, plain). Baked parts join the weathering pass. Plain meshes keep their own
material and pivot: Dial, Glass, Move_* turn about their pivot, Lit_* are lamps switched one by one.
"""
import numpy as np

def lathe(profile, segs=48, square=False):
    """Turn a (radius, height) profile about Z. A square bezel is a four sided lathe."""
    V = []; N = []; F = []; n = 4 if square else segs; k = 2**.5 if square else 1.
    for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
        nr, nz = z1-z0, r0-r1; L = np.hypot(nr, nz)
        if L < 1e-9: continue
        nr, nz = nr/L, nz/L
        for i in range(n):
            a, b = [(j+(.5 if square else 0))*2*np.pi/n for j in (i, i+1)]; m = (a+b)/2; o = len(V)
            for r, z, t in ((r0, z0, a), (r0, z0, b), (r1, z1, b), (r1, z1, a)):
                V.append((np.cos(t)*r*k, np.sin(t)*r*k, z)); t = m if square else t; N.append((np.cos(t)*nr, np.sin(t)*nr, nz))
            if r0 > 1e-6: F.append((o, o+1, o+2))
            if r1 > 1e-6: F.append((o, o+2, o+3))
    return np.array(V, float), np.array(N, float), np.array(F)

def prism(outline, z0, z1):
    q = np.array(outline, float); n = len(q); V = [(x, y, z1) for x, y in q]; N = [(0, 0, 1)]*n; F = [(0, i, i+1) for i in range(1, n-1)]
    for i in range(n):
        a, b = q[i], q[(i+1) % n]; d = b-a; m = np.array([d[1], -d[0]])/np.hypot(*d); o = len(V)
        V += [(*a, z0), (*b, z0), (*b, z1), (*a, z1)]; N += [(*m, 0)]*4; F += [(o, o+1, o+2), (o, o+2, o+3)]
    return np.array(V, float), np.array(N, float), np.array(F)

def join(*parts):
    k = 0; V = []; N = []; F = []
    for v, n, f in parts: V.append(v); N.append(n); F.append(f+k); k += len(v)
    return np.concatenate(V), np.concatenate(N), np.concatenate(F)

def place(m, x, y, z): return m[0]/1000+np.array([x, z, -y])/1000, m[1], m[2]

def card(w, h, region, disc=False):
    """Printed face. region = left, top, width, height in sheet cells (4 x 2)."""
    if disc:
        t = np.arange(64)*2*np.pi/64; q = np.stack([np.cos(t)*w/2, np.sin(t)*h/2], 1)
    else: q = np.array([(-w, -h), (w, -h), (w, h), (-w, h)])/2.
    V, N, F = np.c_[q, np.zeros(len(q))], np.tile([0., 0, 1], (len(q), 1)), np.array([(0, i, i+1) for i in range(1, len(q)-1)])
    u = q/np.array([w, h])+.5; l, t, a, b = region
    return V, N, F, np.c_[(l+u[:, 0]*a)/4, 1-(t+(1-u[:, 1])*b)/2]

def cushion(w, h, r, layers):
    """Rounded rectangle built up in layers of (inset, height), with a flat top."""
    t = np.arange(48)*2*np.pi/48+np.pi/48; c = np.stack([np.cos(t), np.sin(t)], 1); rows = []
    for inset, z in layers: q = max(2., r-inset*.4); rows.append(np.c_[np.sign(c)*(np.array([w, h])/2-inset-q)+c*q, np.full(48, float(z))])
    P = np.stack(rows); V, N, F = grid(P, True)
    if (V*N)[:, :2].sum() < 0: N = -N; F = F[:, ::-1]
    top = P[-1]; return join((V, N, F), (top, np.tile([0., 0, 1], (48, 1)), np.array([(0, i, i+1) for i in range(1, 47)])))

def grid(P, close=False):
    """Smooth surface through an (n, m, 3) lattice, two sided if closed around the second axis."""
    n, m, _ = P.shape; idx = lambda i, j: i*m+(j % m); F = []
    for i in range(n-1):
        for j in range(m if close else m-1): F += [(idx(i, j), idx(i+1, j), idx(i+1, j+1)), (idx(i, j), idx(i+1, j+1), idx(i, j+1))]
    V = P.reshape(-1, 3); F = np.array(F); N = np.zeros_like(V); fn = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])
    for k in range(3): np.add.at(N, F[:, k], fn)
    return V, N/(np.linalg.norm(N, axis=1)[:, None]+1e-12), F
def blade(r0, r1, c0, c1, p0, p1, sweep, thick, a, camber=.09):
    """One fan blade about local Z: twisted, cambered, swept back, with a rounded tip."""
    n, m = 15, 9; out = []
    for i in range(n):
        t = i/(n-1); r = r0+(r1-r0)*t; ch = (c0+(c1-c0)*t**.8)*(1 if t < .86 else (1-((t-.86)/.14)**2*.62)); p = np.radians(p0+(p1-p0)*t); s = sweep*t*t
        u = np.linspace(-1, 1, m); ring = [(q*ch/2, camber*ch*(1-q*q)+thick/2*np.sqrt(max(0, 1-q*q))) for q in u]+[(q*ch/2, camber*ch*(1-q*q)-thick/2*np.sqrt(max(0, 1-q*q))) for q in u[::-1][1:-1]]
        for c, h in ring:
            y = c*np.cos(p)-h*np.sin(p)-s; z = c*np.sin(p)+h*np.cos(p); g = y/r+np.radians(a); out.append((r*np.cos(g), r*np.sin(g), z))
    P = np.array(out).reshape(n, -1, 3); V, N, F = grid(P, True); c = P.reshape(-1, 3).mean(0)
    if ((V-c)*N).sum() < 0: F = F[:, ::-1]; N = -N
    k = P.shape[1]; o = len(V); cap = P[-1]; V = np.r_[V, cap]; nn = cap.mean(0)*np.array([1, 1, 0]); N = np.r_[N, np.tile(nn/np.linalg.norm(nn), (k, 1))]
    G = [(o, o+i, o+i+1) for i in range(1, k-1)]; w = np.cross(V[G[2][1]]-V[o], V[G[2][2]]-V[o])@nn
    return V, N, np.r_[F, np.array(G)[:, ::1 if w > 0 else -1]]
def holed(a, r, h, segs=72, lip=9):
    """Square sheet, half width a, with a rolled round opening of radius r. Local Z is up, top at zero."""
    t = np.arange(segs)*2*np.pi/segs; e = np.stack([np.cos(t), np.sin(t)], 1); sq = e*a/np.abs(e).max(1)[:, None]
    rows = [(sq, 0*t-0.)]+[(e*(r+lip*(1-np.sin(q))), 0*t-lip*(1-np.cos(q))) for q in np.linspace(0, np.pi/2, 5)]+[(e*r, 0*t-h)]
    P = np.stack([np.c_[xy, z] for xy, z in rows]); flat = grid(P[:2], True); roll = grid(P[1:], True); V, N, F = join(flat, roll)
    return (V, N, F) if flat[1][:, 2].mean() > 0 else (V, -N, F[:, ::-1])
def upright(m):
    """Turn a shape built about local Z so that its axis points up."""
    return (np.c_[m[0][:, 0], m[0][:, 2], -m[0][:, 1]], np.c_[m[1][:, 0], m[1][:, 2], -m[1][:, 1]], *m[2:])

def card2(w, h, region, disc=False):
    """The same card, printed from the climate sheet: thermostat face on the left, legends on the right."""
    V, N, F, _ = card(w, h, (0, 0, 1, 1), disc); u = V[:, :2]/np.array([w, h])+.5; l, t, a, b = region
    return V, N, F, np.c_[(l+u[:, 0]*a)/2, 1-(t+(1-u[:, 1])*b)]

NEEDLE = [.09, .085, .012]
def needle(length, tail, width):
    return join(prism([(-width*.5, -tail), (width*.5, -tail), (width*.5, 0), (width*.14, length), (-width*.14, length), (-width*.5, 0)], 0, 1.2),
                lathe([(width*1.7, 0), (width*1.7, 3), (width*1.3, 4), (0, 4)], 20))

# Breaker positions (x, z), in wiring order. They match the Seats and Bodies in the models.
BOARD = [(-1130, 1380), (-1130, 1030), (-1130, 680), (-800, 1205), (-800, 855), (800, 1205), (800, 855), (1130, 1205), (1130, 855)]
PANEL = [(-105, 130), (-105, 45), (-105, -40), (-105, -125), (-105, -210), (105, 130), (105, 45), (105, -40), (105, -125)]

class Kit:
    def __init__(s): s.baked = []; s.plain = {}
    def bake(s, node, mat, m, x, y, z): V, N, F = place(m, x, y, z); s.baked.append((node, mat, V, N, F))
    def turn(s, node, mat, m, x, y, z, up=False):
        """Baked shape with its axis toward the viewer, or upright."""
        V, N, F = (upright(m) if up else m)[:3]; s.baked.append((node, mat, V/1000+np.array([x, z, -y])/1000, N, F))
    def add(s, node, mat, m, x, y, z, pivot=False):
        at = np.array([x, z, -y])/1000; V = m[0]/1000+(0 if pivot else at); uv = m[3] if len(m) > 3 else None
        s.plain.setdefault((node, mat), []).append((V, m[1], m[2], uv, at if pivot else np.zeros(3)))
    def gauge(s, key, cell, x, y, z, R, h, square=False, lip=None, metal='Steel', col='Needle'):
        """One panel instrument standing h mm proud of the plate at y."""
        lip = lip or R*.085; r = R-lip
        s.bake('Bezel', metal, lathe([(R, -2), (R, h*.72), (R-lip*.3, h), (R-lip*.7, h), (r, h*.70), (r, 3)], 56, square), x, y, z)
        c = ((cell % 4)+(0 if square else .03), cell//4+(0 if square else .03), 1 if square else .94, 1 if square else .94)
        s.add('Dial', 'Dial', card(2*r, 2*r, c, not square), x, y-4, z)
        if square: s.add('Glass', 'Glass', card(2*r, 2*r, (0, 0, 1, 1)), x, y-h*.70, z)
        else: s.add('Glass', 'Glass', lathe([(r, h*.66), (r*.75, h*.74), (r*.4, h*.79), (0, h*.80)], 48), x, y, z)
        if square:   # Pivot sits in the lower right corner, as on a real quadrant meter.
            d = 2*r*(850/1024-.5); s.add('Move_'+key, col, needle(2*r*.655, r*.10, r*.05), x+d, y-6, z-d, True)
        else: s.add('Move_'+key, col, needle(r*.80, r*.22, r*.052), x, y-6, z, True)
    def lamp(s, i, colour, x, y, z, r):
        s.add('Lit_%d' % i, 'Lit'+colour, lathe([(r, 0), (r, 3), (r*.86, r*.45+3), (r*.5, r*.72+3), (0, r*.82+3)], 20), x, y, z)

def build(name):
    k = Kit()
    if name == 'HX9':
        k.gauge('Load', 0, 0, -390, 1276, 172, 36); k.gauge('Battery', 1, -275, -390, 1336, 86, 26, True, 9, 'Iron'); k.gauge('Fuel', 2, 275, -390, 1336, 86, 26, True, 9, 'Iron')
        for i, c in enumerate(['White', 'White', 'White', 'Green', 'Amber', 'Red']): k.lamp(i, c, -240+i*96, -396, 1045, 17)
        k.add('Dial', 'Dial', card(576, 62, (3, 1, 1, .125)), 0, -391.5, 982)
        for i, (x, z) in enumerate(BOARD): k.lamp(6+i, 'Green', x+82, -393, z+92, 14)
        k.add('Dial', 'Dial', card(380, 95, (3, 1.25, 1, .25)), 955, -379.5, 560)
    if name == 'HG30':
        for i, (key, cell) in enumerate([('Output', 4), ('Rpm', 5), ('Tank', 6)]): k.gauge(key, cell, 938+i*152, -381, 1352, 71, 24, metal='Steel', col='NeedleLight')
        for i, c in enumerate(['Green', 'White', 'White', 'Amber', 'Red']): k.lamp(i, c, 950+i*70, -386, 1222, 15)
        k.add('Dial', 'Dial', card(350, 44, (3, 1.125, 1, .125)), 1090, -382.5, 1172)
        k.add('Dial', 'Dial', card(300, 75, (3, 1.5, 1, .25)), 1090, -371.5, 505)
    if name == 'HB6':
        k.gauge('Battery', 1, -240, -422, 1650, 98, 26, True, 10, 'Steel')
        for i, c in enumerate(['Red', 'Amber', 'Green', 'Green', 'Green']): k.add('Lit_%d' % i, 'Lit'+c, prism([(-19, -54), (19, -54), (19, 54), (-19, 54)], 0, 8), -60+i*66, -426, 1680)
    if name == 'HP9':
        k.gauge('Output', 4, 0, -132, 272, 74, 24, metal='Steel', col='NeedleLight')
        for i, (x, z) in enumerate(PANEL): k.lamp(i, 'Green', x+(-1 if x < 0 else 1)*84, -137, z, 10)
        k.lamp(9, 'Green', -160, -132, 272, 17); k.lamp(10, 'Red', 160, -132, 272, 17)
        for x, l in ((-160, 3), (160, 3.25)): k.add('Dial', 'Dial', card(60, 30, (l, 1.75, .25, .125)), x, -133, 226)
        k.add('Dial', 'Dial', card(152, 38, (3.5, 1.75, .5, .125)), -124, -133, -322)
        for i, (x, z) in enumerate(PANEL): k.add('Dial', 'Dial', card(24, 27, (3+i/9, 1.875, 1/9, .125)), -18 if x < 0 else 18, -138, z)
    if name == 'HP2':
        k.gauge('Output', 4, -60, -152, 256, 78, 24, metal='Steel', col='NeedleLight')
        # A lamp and a name beside each end of the lever's travel, then faults at the selector.
        strip = lambda x0, w: (1+x0/1024, 2/8, w/1024, 1/8)
        for i, (c, z, x0) in enumerate((('Green', 66, 0), ('White', -206, 256))):
            k.lamp(i, c, 110, -153, z, 19); k.add('Dial', 'DialT', card2(84, 42, strip(x0, 256)), 182, -153, z)
        k.lamp(2, 'Amber', 148, -153, 6, 11)
        k.add('Dial', 'DialT', card2(168, 42, strip(512, 512)), 136, -153, 300)
        k.add('Dial', 'Dial', card(150, 75, (3, 1.25, 1, .25)), 140, -153, 200)
    if name == 'HM07':
        z = 48; y = -125
        k.bake('Ring', 'Steel', lathe([(128, -4), (128, 16), (124, 22), (114, 22), (111, 18), (111, 2)], 64), 0, y, z)
        k.bake('Tub', 'Iron', lathe([(110, 24), (107, 24), (107, 2)], 56), 0, y, z)
        k.add('Dial', 'Dial', card(214, 214, (3.01, .01, .98, .98), True), 0, y-26, z)
        # Aluminium disc on a vertical shaft. Its front half shows through the slot.
        disc = z+(512-549)/1024*214; r = 61
        V, N, F = lathe([(0, -1.1), (r, -1.1), (r, 1.1), (0, 1.1)], 60); lay = lambda m: (np.c_[m[0][:, 0], m[0][:, 2], -m[0][:, 1]], np.c_[m[1][:, 0], m[1][:, 2], -m[1][:, 1]], m[2])
        k.add('Move_Disc', 'Disc', lay((V, N, F)), 0, y-10, disc, True)
        t = np.radians(np.linspace(-9, 9, 7)); mark = prism([(np.sin(a)*(r+.4), np.cos(a)*(r+.4)) for a in t[::-1]]+[(np.sin(a)*r*.72, np.cos(a)*r*.72) for a in t], -1.35, 1.35)
        k.add('Move_Disc', 'Needle', lay(mark), 0, y-10, disc, True)
        for i in range(5): k.add('Move_Register%d' % i, 'Needle', needle(9.5, 3, 2.2), (i-2)*158/1024*214, y-27, z+(512-300)/1024*214, True)
        k.add('Glass', 'Glass', lathe([(109, 18), (109, 88), (106, 97), (98, 103), (60, 107), (0, 108)], 56), 0, y, z)
        k.lamp(0, 'Green', 88, -133, -138, 10)
    side = lambda m: (np.c_[m[0][:, 2], m[0][:, 1], -m[0][:, 0]], np.c_[m[1][:, 2], m[1][:, 1], -m[1][:, 0]], *m[2:])
    legend = lambda row, w, h, x, y, z: k.add('Dial', 'DialT', card2(w, h, (1, row/8, 1, 1/8)), x, y, z)
    if name == 'HC5':
        for i, c in enumerate(['Green', 'White', 'Red']): k.lamp(i, c, 190+i*66, -441, 752, 14)
        legend(0, 198, 25, 256, -439, 716)
        for i in range(4): k.turn('FanBlades', 'Plastic', blade(58, 336, 150, 250, 34, 19, 60, 7, i*90), 0, 0, 762, True)
        k.turn('Top', 'Almond', holed(434, 356, 74), 0, 0, 858, True)
        k.add('Dial', 'DialT', card2(200, 100, (1, .5, .5, .25)), -262, -441, 745); k.add('Dial', 'DialT', side(card2(170, 85, (1.5, .75, .5, .25))), 425.5, -190, 300)
    if name == 'HH7':
        for i, c in enumerate(['Green', 'White', 'Red']): k.lamp(i, c, 385, -194, 1500-i*62, 15)
        legend(3, 104, 13, 385, -190.5, 1560)
        for g, z in (('FanBladesA', 520), ('FanBladesB', 1250)):
            for i in range(3): k.turn(g, 'Plastic', blade(54, 312, 170, 290, 32, 17, 90, 6, i*120+z*.1), -70, -228, z)
        k.add('Dial', 'DialT', card2(112, 56, (1.5, .5, .5, .25)), 385, -190.5, 1205); k.add('Dial', 'DialT', side(card2(190, 95, (1.5, .75, .5, .25))), 461.5, 30, 1330)
    if name == 'HF4':
        k.gauge('Tank', 6, -170, -368, 1220, 88, 24, metal='Steel', col='NeedleLight')
        for i, c in enumerate(['Green', 'White', 'Red']): k.lamp(i, c, 80+i*70, -374, 1180, 15)
        legend(0, 210, 26, 150, -370, 1132)
        k.add('Dial', 'DialT', card2(190, 95, (1, .75, .5, .25)), 150, -370, 1272); k.add('Dial', 'DialT', side(card2(190, 95, (1.5, .75, .5, .25))), 391.5, -160, 1180)
        rng = np.random.default_rng(4)
        for i in range(13):
            hh = 142+rng.integers(-18, 19)
            for w, tilt in ((58, 0), (44, 62)):       # Crossed sheets keep a tongue full from any side.
                V, N, F, _ = card2(w, hh, (0, 0, 1, 1)); UV = np.c_[V[:, 0]/w+.5, V[:, 1]/hh+.5]; V[:, 1] += hh/2; a = np.radians(tilt)
                k.add('Move_Flame%d' % i, 'Flame', (np.c_[V[:, 0]*np.cos(a), V[:, 1], V[:, 0]*np.sin(a)], N, F, UV), -198+i*33, -379, 632, True)
        k.add('Glass', 'Glass', card(460, 172, (0, 0, 1, 1)), 0, -396, 690)
    if name == 'TH1':
        # A cream wall plate with a thick steel ring. The screen inside it is drawn by src/ThermostatFace.cs.
        k.bake('Plate', 'Ivory', cushion(300, 300, 16, [(0, 0), (0, 16), (5, 27), (13, 33), (26, 36)]), 0, -24, 0)
        k.bake('Ring', 'Steel', lathe([(139, -2), (139, 20), (135, 28), (128, 31), (122, 29), (118, 22), (118, 4)], 144), 0, -58, 0)
        k.bake('Tub', 'Iron', lathe([(119, 5), (0, 5)], 72), 0, -58, 0)
        V, N, F, UV = card(236, 236, (0, 0, 1, 1), True); UV = np.c_[V[:, 0]/236+.5, V[:, 1]/236+.5]
        k.add('Screen', 'Screen', (V, N, F, UV), 0, -70, 0)
        k.add('Glass', 'Glass', lathe([(118, 14), (80, 16), (40, 17), (0, 17)], 72), 0, -58, 0)
    return k.baked, k.plain

# Parts that move as one, with the pivot in Sculta millimetres.
ENGINE = 'Block Sump Heads Covers CoverNuts Injectors FuelRail Doors DoorBolts Ports Manifold Riser Muffler Stack AirPipe AirBox AirBands AirFeet OilFilters Bell Stator Ribs JBox Eye'.split()
MOVING = {'HG30': {'Move_Fan': (['FanHub', 'FanBlades', 'Pulley2'], (-1262, 0, 940)), 'Move_Crank': (['Pulley'], (-1215, 0, 720)),
                   'Move_Engine': (ENGINE, (-560, 0, 450)), 'Move_Cap': (['RainCap'], (100, 372, 1924))},
          'HX9': {'Move_Switch%d' % i: (['Handle%d' % i], (x, -385, z)) for i, (x, z) in enumerate(BOARD)},
          'HC5': {'Move_FanY': (['FanHub', 'FanBlades'], (0, 0, 760))},
          'HH7': {'Move_FanZ0': (['FanHubA', 'FanBladesA'], (-70, -226, 520)), 'Move_FanZ1': (['FanHubB', 'FanBladesB'], (-70, -226, 1250))},
          'HP2': {'Move_Switch0': (['Arm', 'Hub', 'Grip', 'GripCaps', 'Shaft', 'Nuts'], (-60, -168, -70))},
          'HP9': {'Move_Switch%d' % i: (['Handle%d' % i], (x, -165, z)) for i, (x, z) in enumerate(PANEL)}}
def group(model, node):
    for g, (names, pivot) in MOVING.get(model, {}).items():
        if node.split('.')[0].rstrip('0123456789_') in names or node in names: return g, np.array([pivot[0], pivot[2], -pivot[1]])/1000
    return 'Body', np.zeros(3)
