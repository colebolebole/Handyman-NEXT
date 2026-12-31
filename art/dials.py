"""Draws the printed instrument faces. Original artwork, one sheet for the models and separate sprites for the screens.

Usage: dials.py MODELS_DIR SPRITES_DIR
Sheet: 4 x 2 cells. Angles are degrees clockwise from 12 o'clock.
"""
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

CELL = 1024; K = 2; S = CELL*K
CARD, INK, RED, GREEN = (229, 219, 190), (30, 28, 26), (176, 34, 20), (52, 116, 62)
BLACK, CHALK = (24, 25, 26), (226, 222, 208)

def font(px, weight='SemiBold Condensed'):
    f = ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf', int(px*K))
    f.set_variation_by_name(weight); return f

class Face:
    def __init__(s, paper, ink, square=False):
        s.im = Image.new('RGB', (S, S), paper); s.d = ImageDraw.Draw(s.im); s.paper, s.ink, s.square = paper, ink, square
        s.c = (S/2, S/2)
    def at(s, a, r):
        t = np.radians(a); return (s.c[0]+np.sin(t)*r*K, s.c[1]-np.cos(t)*r*K)
    def arc(s, r, a0, a1, w, col=None):
        x, y = s.c; R = r*K; s.d.arc([x-R, y-R, x+R, y+R], a0-90, a1-90, fill=col or s.ink, width=int(w*K))
    def tick(s, a, r0, r1, w, col=None):
        p, q = np.array(s.at(a, r0)), np.array(s.at(a, r1)); n = q-p; n /= np.linalg.norm(n); m = np.array([-n[1], n[0]])*w*K/2
        s.d.polygon([tuple(p+m), tuple(q+m), tuple(q-m), tuple(p-m)], fill=col or s.ink)
    def text(s, x, y, t, px, col=None, weight='SemiBold Condensed', anchor='mm'):
        s.d.text((x*K, y*K), t, font=font(px, weight), fill=col or s.ink, anchor=anchor)
    def label(s, a, r, t, px, col=None):
        x, y = s.at(a, r); s.d.text((x, y), t, font=font(px), fill=col or s.ink, anchor='mm')
    def scale(s, r, a0, a1, majors, minor, names, px=76, red=None, long=62, short=34, inset=66, band=None):
        n = majors*minor
        if band: s.arc(r+16, a0+(a1-a0)*band[0], a0+(a1-a0)*band[1], 16, GREEN)
        if red: s.arc(r+16, a0+(a1-a0)*red[0], a0+(a1-a0)*red[1], 16, RED)
        s.arc(r, a0-.25, a1+.25, 4)
        for i in range(n+1):
            a = a0+(a1-a0)*i/n; big = i % minor == 0; mid = minor % 2 == 0 and i % (minor//2) == 0
            s.tick(a, r-(long if big else short*1.35 if mid else short), r, 10 if big else 6 if mid else 4)
        for i, t in enumerate(names): s.label(a0+(a1-a0)*i/(len(names)-1), r-long-inset, t, px)
    def symbols(s, x, y, px=30):
        """Class 1.5, moving coil, vertical mounting: the small print every panel meter carries."""
        s.text(x, y, '1.5', px); d = s.d; k = K; X = (x+58)*k; Y = y*k
        d.arc([X-14*k, Y-15*k, X+14*k, Y+13*k], 180, 360, fill=s.ink, width=3*k); d.line([X-14*k, Y-1*k, X-14*k, Y+13*k], fill=s.ink, width=3*k); d.line([X+14*k, Y-1*k, X+14*k, Y+13*k], fill=s.ink, width=3*k)
        X = (x+112)*k; d.line([X, Y-14*k, X, Y+12*k], fill=s.ink, width=3*k); d.line([X-14*k, Y+12*k, X+14*k, Y+12*k], fill=s.ink, width=3*k)
    def screw(s, x, y, r=20):
        x *= K; y *= K; r *= K; s.d.ellipse([x-r, y-r, x+r, y+r], fill=(122, 118, 108), outline=(58, 54, 48), width=2*K)
        s.d.line([x-r*.62, y-r*.45, x+r*.62, y+r*.45], fill=(48, 45, 40), width=4*K)
    def done(s, seed, age=1.):
        im = np.asarray(s.im.resize((CELL, CELL), Image.LANCZOS)).astype(float)/255; r = np.random.default_rng(seed)
        def cloud(n):
            a = Image.fromarray((r.random((n, n))*255).astype(np.uint8)).resize((CELL, CELL), Image.BICUBIC); return np.asarray(a).astype(float)/255
        big = cloud(5)*.6+cloud(13)*.4; fine = cloud(180); yy, xx = np.mgrid[0:CELL, 0:CELL]/CELL-.5
        edge = np.clip(((np.maximum(abs(xx), abs(yy)) if s.square else np.hypot(xx, yy))-.33)/.17, 0, 1)**2
        im *= (1-age*(.10*big+.05*fine))[..., None]
        im = im*(1-age*edge[..., None]*np.array([.20, .27, .38])*(.45+.55*big)[..., None])      # Card yellows from the rim inward.
        spots = np.clip((cloud(46)*.5+cloud(90)*.5-.72)*5, 0, 1)*(.1+.6*edge)*age; im = im*(1-spots[..., None]*np.array([.16, .25, .36]))
        return Image.fromarray((np.clip(im, 0, 1)*255+.5).astype(np.uint8))

def load():
    f = Face(CARD, INK); f.scale(430, -120, 120, 10, 5, ['0', '', '20', '', '40', '', '60', '', '80', '', '100'], 82, red=(.9, 1), inset=60)
    f.text(512, 690, '% LOAD', 92, weight='Bold Condensed'); f.text(512, 368, 'HANDYMAN-NEXT', 34); f.text(512, 402, 'GRID INSTRUMENTS', 23, weight='Regular')
    f.symbols(456, 772); f.text(512, 838, 'PLANT OUTPUT', 32, weight='Regular'); f.screw(330, 800, 17); f.screw(694, 800, 17); return f.done(1)
def quadrant(name, names, red, unit, seed):
    f = Face(CARD, INK, True); f.c = (850*K, 850*K); f.scale(690, -90, 0, 10, 5, names, 74, red=red, long=70, short=38, inset=58)
    f.text(560, 610, unit, 120, weight='Bold Condensed'); f.text(560, 700, name, 42, weight='Regular'); f.symbols(130, 930); f.text(300, 90, 'HANDYMAN-NEXT', 32)
    f.screw(74, 74, 17); f.screw(950, 950, 17); return f.done(seed)
def dark(name, sub, majors, minor, names, seed, red=None, band=None):
    f = Face(BLACK, CHALK); f.scale(436, -125, 125, majors, minor, names, 88, red=red, band=band, long=70, short=38, inset=62)
    f.text(512, 720, name, 84, weight='Bold Condensed'); f.text(512, 790, sub, 36, weight='Regular'); f.text(512, 372, 'HANDYMAN-NEXT', 28, col=(150, 148, 140)); return f.done(seed, .5)
def meter():
    f = Face((224, 220, 206), INK)
    f.text(512, 118, 'KILOWATT HOURS', 44, weight='Bold Condensed')
    # Neighbouring registers are geared together, so they really do turn opposite ways.
    for i, t in enumerate(['1000', '100', '10', '1', '1/10']):
        x = 512+(i-2)*158; y = 300; f.c = (x*K, y*K); f.arc(66, 0, 360, 3)
        for n in range(10):
            a = n*36*(-1 if i % 2 == 0 else 1); f.tick(a, 54, 66, 4); f.label(a, 38, str(n), 25)
        f.text(x, 206, t, 27, weight='Regular')
    d = f.d; d.rounded_rectangle([180*K, 512*K, 844*K, 586*K], 10*K, fill=(20, 19, 18), outline=(90, 86, 78), width=5*K)
    d.polygon([(512*K, 494*K), (496*K, 466*K), (528*K, 466*K)], fill=RED)
    f.text(300, 460, 'TYPE HM-07', 34, weight='Bold Condensed'); f.text(724, 460, 'SINGLE STATOR', 28, weight='Regular')
    f.text(512, 652, 'HANDYMAN-NEXT GRID INSTRUMENTS', 42, weight='Bold Condensed')
    f.text(512, 704, '240 V    60 Hz    CL 1.0    3 kW MAX', 33, weight='Regular')
    r = np.random.default_rng(7); x = 372
    while x < 650:
        w = int(r.integers(2, 7)); d.rectangle([x*K, 742*K, (x+w)*K, 796*K], fill=INK); x += w+int(r.integers(3, 8))
    f.text(512, 822, 'NAV 0 417 906', 30, weight='Regular'); f.text(512, 880, 'PROPERTY OF THE SUPPLIER', 24, weight='Regular')
    f.screw(120, 560, 17); f.screw(904, 560, 17); return f.done(8, .7)
def strip():
    """Lamp legends: top row switchboard, bottom row generator, then warning plates."""
    f = Face(BLACK, CHALK, True)
    def row(y, names, h=128):
        w = 1024/len(names)
        for i, t in enumerate(names): f.text(w*(i+.5), y+h/2, t, 58 if len(names) > 5 else 64, weight='Bold Condensed')
        f.d.line([0, (y+h)*K, S, (y+h)*K], fill=(70, 70, 68), width=3*K)
    row(0, ['SUN', 'BATT', 'GEN', 'LIVE', 'LOW', 'TRIP']); row(128, ['RUN', 'GRID', 'LOAD', 'LOW', 'EMPTY'])
    f.d.rectangle([0, 256*K, S, 512*K], fill=(214, 164, 32)); f.d.polygon([(120*K, 286*K), (30*K, 476*K), (210*K, 476*K)], outline=INK, fill=(214, 164, 32), width=12*K)
    f.d.polygon([(128*K, 330*K), (92*K, 402*K), (118*K, 402*K), (104*K, 456*K), (150*K, 384*K), (124*K, 384*K)], fill=INK)
    f.text(620, 340, 'DANGER', 118, INK, 'Bold Condensed'); f.text(620, 446, 'LIVE BUS INSIDE', 62, INK)
    f.d.rectangle([0, 512*K, S, 768*K], fill=(196, 190, 170)); f.text(512, 566, 'HANDYMAN-NEXT GRID INSTRUMENTS', 62, INK, 'Bold Condensed')
    f.text(512, 640, 'RATED 3.0 kW   240 V   1500 RPM', 50, INK, 'Regular'); f.text(512, 710, 'SERVICE BEFORE THE HORDE, NOT DURING', 44, INK, 'Regular')
    # Breaker panel legends: lamps and type plate, then one number for each line.
    f.d.line([0, 768*K, S, 768*K], fill=(70, 70, 68), width=3*K)
    for x, t, px in ((128, 'LIVE', 78), (384, 'TRIP', 78), (768, 'HP-9  LINES', 82)): f.text(x, 832, t, px, weight='Bold Condensed')
    for i in range(9): f.text((i+.5)*1024/9, 960, str(i+1), 104, weight='Bold Condensed')
    return f.done(9, .8)

def flame(path):
    """One tongue of burning gas on black. The game adds it to the picture, so black is empty air."""
    W, H = 128, 256; y, x = np.mgrid[0:H, 0:W]; t = 1-(y+.5)/H; r = np.random.default_rng(9)
    def soft(n, m):
        a = Image.fromarray((r.random((n, m))*255).astype(np.uint8)).resize((W, H), Image.BICUBIC); return np.asarray(a, float)/255-.5
    cx = (x+.5)/W-.5+(soft(7, 2)*.16+soft(16, 4)*.05)*t**1.3
    half = .43*np.clip(t/.10, 0, 1)**.5*np.clip(1-t, 0, 1)**.72*(1-.25*t)+1e-4; d = np.abs(cx)/half
    body = np.clip(1.12-d, 0, 1)**1.25*np.clip((1-t)/.32, 0, 1)*(1+soft(26, 9)*.55*t); rim = np.exp(-((d-.80)/.20)**2)
    k = lambda a, b: np.clip((t-a)/(b-a), 0, 1)[..., None]
    col = np.array([.16, .42, 1.35])*(1-k(.10, .34))*(.35+.9*rim[..., None])+np.array([1., .52, .12])*k(.14, .42)*(1-.45*k(.55, 1))
    img = body[..., None]*col*1.25+np.array([1., .80, .38])*(np.clip(.62-d, 0, 1)*np.clip((t-.20)/.2, 0, 1)*np.clip((.74-t)/.3, 0, 1))[..., None]*.9
    img *= np.clip(np.minimum(x, W-1-x)/6, 0, 1)[..., None]*np.clip(np.minimum(y, H-1-y)/5, 0, 1)[..., None]
    Image.fromarray((np.clip(img, 0, 1)*255).astype(np.uint8)).save(path, quality=94, subsampling=0)

def climate():
    """The thermostat's face, and beside it eight legend strips."""
    f = Face(CARD, INK); f.scale(430, -120, 120, 8, 5, [str(t) for t in range(30, 111, 10)], 84, band=(.4375, .5625), inset=62)
    f.text(512, 690, '\u00b0F', 118, weight='Bold Condensed'); f.text(512, 366, 'HANDYMAN-NEXT', 34); f.text(512, 402, 'CLIMATE CONTROL', 23, weight='Regular')
    f.text(512, 800, 'TYPE TH-1', 34, weight='Regular'); f.text(512, 846, 'RED MARKER SHOWS TARGET', 24, weight='Regular'); f.screw(330, 800, 17); f.screw(694, 800, 17)
    g = Face(BLACK, CHALK, True)
    for i, t in enumerate(['POWER', 'RUN', 'FAULT']): g.text(171+i*341, 64, t, 92, weight='Bold Condensed')
    g.text(512, 192, 'HEAT      COOL', 96, weight='Bold Condensed'); g.text(512, 448, 'POWER / RUN / FAULT', 96, weight='Bold Condensed')
    # Transfer switch legends share the one free strip.
    for x, t, px in ((128, 'HOME', 92), (384, 'GRID', 92), (768, 'HP-2 TRANSFER', 80)): g.text(x, 320, t, px, weight='Bold Condensed')
    # Rating plates and labels, two to a row in the lower half.
    def plate(i, name, what, lines, paper=(178, 176, 168)):
        x0, y0 = (i % 2)*512, 512+i//2*256; d = g.d; k = K
        d.rectangle([x0*k, y0*k, (x0+512)*k, (y0+256)*k], fill=paper); d.rounded_rectangle([(x0+9)*k, (y0+9)*k, (x0+503)*k, (y0+247)*k], 12*k, outline=INK, width=3*k)
        g.text(x0+30, y0+56, name, 74, INK, 'Bold Condensed', 'lm'); g.text(x0+482, y0+42, 'HANDYMAN-NEXT', 34, INK, 'Bold Condensed', 'rm'); g.text(x0+482, y0+74, what, 24, INK, 'Regular', 'rm')
        d.line([(x0+24)*k, (y0+98)*k, (x0+488)*k, (y0+98)*k], fill=INK, width=3*k)
        for j, (a, b) in enumerate(lines): g.text(x0+30, y0+126+j*33, a, 25, INK, 'Regular', 'lm'); g.text(x0+482, y0+126+j*33, b, 27, INK, anchor='rm')
    plate(0, 'HC-5', 'AIR CONDITIONER', [('COOLING', '60 UNITS'), ('MAX DRAW', '800 W'), ('VOLTS / PHASE', '240 / 1'), ('SERIAL', 'NAV 0 512 338')])
    plate(1, 'HH-7', 'HEAT PUMP', [('HEAT / COOL', '75 / 50 UNITS'), ('MAX DRAW', '700 W'), ('VOLTS / PHASE', '240 / 1'), ('SERIAL', 'NAV 0 731 904')])
    plate(2, 'HF-4', 'GASOLINE FURNACE', [('HEATING', '110 UNITS'), ('TANK', '1000'), ('FAN DRAW', '60 W'), ('SERIAL', 'NAV 0 446 127')])
    x0, y0 = 512, 768; d = g.d; d.rectangle([x0*K, y0*K, (x0+512)*K, (y0+256)*K], fill=(222, 168, 34)); d.rectangle([x0*K, y0*K, (x0+512)*K, (y0+70)*K], fill=INK)
    g.text(x0+256, y0+36, 'WARNING', 62, (222, 168, 34), 'Bold Condensed'); d.polygon([((x0+80)*K, (y0+92)*K), ((x0+20)*K, (y0+200)*K), ((x0+140)*K, (y0+200)*K)], outline=INK, fill=(222, 168, 34), width=9*K); g.text(x0+80, y0+160, '!', 78, INK, 'Bold Condensed')
    for j, t in enumerate(['STARTS WITHOUT NOTICE', 'KEEP HANDS CLEAR', 'CUT POWER BEFORE SERVICE']): g.text(x0+160, y0+110+j*42, t, 33, INK, anchor='lm')
    out = Image.new('RGB', (2048, 1024)); out.paste(f.done(11), (0, 0)); out.paste(g.done(12, .7), (1024, 0)); return out

def screen(path):
    """Parts for the thermostat's screen, which src/ThermostatFace.cs puts together. Red numbers the ring's ticks, green is coverage.

    Left half: 81 ticks, one for each degree from 30 to 110. Right half: big digits, small digits, then words, on fixed rows.
    """
    q = 4; n = 512; ring = Image.new('L', (n*q, n*q)); ids = np.zeros((n, n), np.uint8); d = ImageDraw.Draw(ring); c = n*q/2
    yy, xx = np.mgrid[0:n, 0:n]; a = np.degrees(np.arctan2(xx+.5-n/2, n/2-yy-.5)); ids[:] = np.clip(np.round((a+135)/270*80), 0, 80)+1
    for i in range(81):
        t = np.radians(-135+i*270/80); u = np.array([np.sin(t), -np.cos(t)]); m = np.array([-u[1], u[0]])*1.75*q
        d.polygon([tuple(c+u*r*q+s*m) for r, s in ((198, 1), (236, 1), (236, -1), (198, -1))], fill=255)
    cover = np.zeros((n, 2*n), np.uint8); cover[:, :n] = np.asarray(ring.resize((n, n), Image.LANCZOS))
    def put(text, x, y, w, h, px, weight):
        im = Image.new('L', (w*q, h*q)); f = ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf', px*q); f.set_variation_by_name(weight)
        ImageDraw.Draw(im).text((w*q/2, h*q/2), text, font=f, fill=255, anchor='mm'); cover[y:y+h, n+x:n+x+w] = np.asarray(im.resize((w, h), Image.LANCZOS))
    for i in range(10): put(str(i), i % 5*100, i//5*150, 100, 150, 194, 'Light'); put(str(i), i*36, 300, 36, 60, 56, 'SemiBold')
    for i, t in enumerate(('HEATING', 'COOLING', 'IDLE', 'OFF')): put(t, i % 2*250, 366+i//2*60, 250, 56, 40, 'SemiBold')
    red = np.zeros_like(cover); red[:, :n] = ids; Image.fromarray(np.dstack([red, cover, np.zeros_like(cover)])).save(path)

if __name__ == '__main__':
    models, sprites = sys.argv[1:3]; os.makedirs(sprites, exist_ok=True)
    screen(os.path.join(models, 'thermostat.png'))
    tenths = ['0', '', '20', '', '40', '', '60', '', '80', '', '100']; fuel = ['E', '', '\u00bd', '', 'F']
    faces = [load(), quadrant('BATTERY CHARGE', tenths, (0, .2), '%', 2), quadrant('RESERVE', fuel, (0, .15), 'FUEL', 3), meter(),
             dark('kW', 'OUTPUT', 6, 5, ['0', '.5', '1', '1.5', '2', '2.5', '3'], 4, red=(.92, 1)), dark('RPM', 'x100', 6, 5, ['0', '5', '10', '15', '20', '25', '30'], 5, red=(.8, 1), band=(.46, .56)),
             dark('FUEL', 'RESERVE', 4, 4, fuel, 6, red=(0, .15)), strip()]
    sheet = Image.new('RGB', (2048, 1024))
    for i, im in enumerate(faces): sheet.paste(im.resize((512, 512), Image.LANCZOS), (i % 4*512, i//4*512))
    sheet.save(os.path.join(models, 'dials.jpg'), quality=93, subsampling=0)
    flame(os.path.join(models, 'flame.jpg'))
    warm = climate(); warm.save(os.path.join(models, 'climate.jpg'), quality=93, subsampling=0)
    # Screens show the same instruments, already behind their bezel.
    def bezel(im, square):
        n = 1024; out = Image.new('RGBA', (n, n)); yy, xx = np.mgrid[0:n, 0:n]; u, v = (xx-511.5)/512, (yy-511.5)/512
        r = np.maximum(abs(u), abs(v)) if square else np.hypot(u, v); inner = .885
        face = np.asarray(im.resize((int(n*inner), int(n*inner)), Image.LANCZOS)).astype(float); pad = (n-face.shape[0])//2
        rgb = np.zeros((n, n, 3)); rgb[pad:pad+face.shape[0], pad:pad+face.shape[1]] = face
        t = np.clip((r-inner)/(1-inner), 0, 1); lit = np.where(square, np.where(abs(u) > abs(v), -np.sign(u)*.5, -np.sign(v)), (-u*.5-v)/np.maximum(r, .01))
        ring = 46+34*np.sin(t*np.pi)+38*lit*np.cos(t*np.pi); shade = np.clip((r-(inner-.09))/.09, 0, 1)*(r < inner)
        rgb *= (1-.55*shade*np.clip(.5+.5*lit, .15, 1))[..., None]; rgb = np.where((r >= inner)[..., None], ring[..., None]*np.array([1, .98, .93]), rgb)
        a = np.clip((.995-r)*512, 0, 1)*255; return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), a]).astype(np.uint8))
    for name, i, sq, px in (('hm_dial_load', 0, False, 420), ('hm_dial_battery', 1, True, 220), ('hm_dial_fuel', 2, True, 220), ('hm_dial_output', 4, False, 300)):
        bezel(faces[i], sq).resize((px, px), Image.LANCZOS).save(os.path.join(sprites, name+'.png'))
    bezel(warm.crop((0, 0, 1024, 1024)), False).resize((420, 420), Image.LANCZOS).save(os.path.join(sprites, 'hm_dial_temp.png'))
    # Needles point up with their pivot at the sprite centre.
    for name, col in (('hm_needle', (24, 22, 20)), ('hm_needle_red', (178, 30, 18))):
        n = 840; im = Image.new('RGBA', (n, n)); d = ImageDraw.Draw(im); c = n/2
        d.polygon([(c-9, c+70), (c+9, c+70), (c+3, c-330), (c-3, c-330)], fill=col+(255,)); d.ellipse([c-34, c-34, c+34, c+34], fill=(40, 38, 35, 255), outline=(96, 92, 84, 255), width=5)
        im.resize((420, 420), Image.LANCZOS).save(os.path.join(sprites, name+'.png'))
    n = 840; im = Image.new('RGBA', (n, n)); c = n/2; ImageDraw.Draw(im).polygon([(c-20, c-236), (c+20, c-236), (c+5, c-330), (c-5, c-330)], fill=(178, 30, 18, 255))
    im.resize((420, 420), Image.LANCZOS).save(os.path.join(sprites, 'hm_needle_set.png'))
