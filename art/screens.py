"""Writes the screen layout and its small icons. Usage: python art/screens.py <Config/XUi_InGame> <UIAtlas folder>

One window holds eight pages. Names starting with hm_ are values the server sends (src/Panel.cs)
or that src/Console.cs works out. Coordinates run right and down from the window's top left.
"""
import sys, math
from pathlib import Path
from PIL import Image, ImageDraw

W, H = 1040, 604
TEAL, AMBER, CREAM, DIM = '80,220,204', '248,185,73', '235,226,200', '168,164,150'
out = []


def add(s): out.append(s)
def rect(name, x, y, w, h, vis=None):
    add(f'<rect name="{name}" pos="{x},{-y}" width="{w}" height="{h}" depth="2"' + (f' visible="{{hm_{vis}}}"' if vis else '') + '>')
def end(): add('</rect>')
def box(x, y, w, h, color='[darkGrey]', depth=1):
    add(f'<sprite depth="{depth}" pos="{x},{-y}" width="{w}" height="{h}" sprite="menu_empty" color="{color}" type="sliced"/>')
    add(f'<sprite depth="{depth+1}" pos="{x},{-y}" width="{w}" height="{h}" sprite="menu_empty2px" color="[black]" type="sliced" fillcenter="false"/>')
def text(x, y, w, h, t, size=22, color=CREAM, just='left', depth=6):
    t = t if t.startswith('=') else '{hm_' + t + '}'
    c = color if ',' in color or '[' in color else '{hm_' + color + '}'
    add(f'<label depth="{depth}" pos="{x},{-y}" width="{w}" height="{h}" text="{t.lstrip("=")}" font_size="{size}" color="{c}" justify="{just}" overflow="ShrinkContent"/>')
def wrap(x, y, w, h, t, size=20, color=CREAM, just='left'):
    add(f'<label depth="6" pos="{x},{-y}" width="{w}" height="{h}" text="{{hm_{t}}}" font_size="{size}" color="{color}" justify="{just}" overflow="ClampContent"/>')
def pic(x, y, w, h, sprite, color='255,255,255', depth=5):
    s = sprite if not sprite.startswith('=') else '{hm_' + sprite[1:] + '}'
    c = color if ',' in color else '{hm_' + color + '}'
    add(f'<sprite depth="{depth}" pos="{x},{-y}" width="{w}" height="{h}" sprite="{s}" color="{c}"/>')
def button(name, x, y, w, h, cap, size=22, vis=None):
    cap = cap if cap.startswith('=') else '{hm_' + cap + '}'
    add(f'<simplebutton depth="7" name="{name}" pos="{x},{-y}" width="{w}" height="{h}" caption="{cap.lstrip("=")}" font_size="{size}"' + (f' visible="{{hm_{vis}}}"' if vis else '') + '/>')
def bar(x, y, w, h, fill, color):
    add(f'<sprite depth="4" pos="{x},{-y}" width="{w}" height="{h}" sprite="menu_empty" color="28,28,26" type="sliced"/>')
    add(f'<sprite depth="5" pos="{x},{-y}" width="{w}" height="{h}" sprite="menu_empty" color="{color}" type="filled" fill="{{hm_{fill}}}"/>')
def dial(x, y, size, sprite, needle, name, px=.5, py=.5):
    """The needle sprite turns about its centre, so its centre sits on the printed pivot."""
    pic(x, y, size, size, sprite, depth=4)
    n = size * (1 if px == .5 else 1.5)
    add(f'<sprite depth="6" name="{name}" pos="{x+px*size:.0f},{-(y+py*size):.0f}" width="{n:.0f}" height="{n:.0f}" sprite="{needle}" pivot="center"/>')
def step(y, label, back, value, nxt, note=None):
    text(18, y + 5, 120, 26, '=' + label, 20, DIM)
    button(back, 140, y, 36, 34, '=-', 26)
    text(184, y + 4, 236, 28, value, 24, CREAM, 'center')
    button(nxt, 428, y, 36, 34, '=+', 26)
    if note: text(140, y + 38, 324, 22, note, 18, DIM, 'center')
def pager(x, y):
    add('<rect name="pager" pos="0,0" depth="2" visible="{hm_sheets_on}">')
    button('sheetBack', x, y, 40, 30, '=&lt;', 22)
    text(x + 44, y + 4, 80, 24, 'sheets', 20, CREAM, 'center')
    button('sheetNext', x + 128, y, 40, 30, '=&gt;', 22)
    end()
def rows(x, y, w, key='r', n=6):
    for i in range(n):
        k = f'{key}{i}'
        rect(k + 'row', x, y + i * 66, w, 62, k + '_on')
        box(0, 0, w, 62, '[mediumGrey]')
        add(f'<sprite depth="4" pos="0,0" width="5" height="62" sprite="menu_empty" color="{{hm_{k}_rgb}}" type="sliced"/>')
        pic(14, 13, 36, 36, '=' + k + '_icon')
        text(60, 7, w - 168, 26, k, 22)
        text(60, 34, w - 168, 22, k + '_note', 18, k + '_rgb')
        button(k, w - 100, 14, 90, 34, k + '_btn', 20, k + '_can')
        end()


add(f'<window name="hmConsole" anchor="Center" pos="{-W//2},{H//2}" width="{W}" height="{H}" controller="Handyman.Console, Handyman" cursor_area="true">')
add(f'<sprite depth="0" pos="0,0" width="{W}" height="{H}" sprite="menu_empty" color="44,44,42" type="sliced" globalopacity="false"/>')
add(f'<sprite depth="9" pos="0,0" width="{W}" height="{H}" sprite="menu_empty3px" color="[black]" type="sliced" fillcenter="false"/>')
# Header: stock grey bar, with the hazard stripe from our machines as the mod's own mark.
add(f'<sprite depth="1" pos="0,0" width="{W}" height="46" sprite="ui_game_panel_header" color="[lightGrey]" type="sliced"/>')
pic(9, 7, 32, 32, 'ui_game_symbol_electric_power', TEAL)
text(50, 8, 380, 32, 'title', 30)
text(440, 13, 230, 24, 'credits', 22, AMBER, 'right')
text(676, 13, 110, 24, '=Dukes', 18, DIM)
button('tabDevice', 800, 7, 108, 32, 'device', 22, 'device_on')
button('tabCompany', 916, 7, 116, 32, '=COMPANY', 22)
pic(0, 46, W, 8, 'hm_hazard', depth=3)

# Plant
rect('plantPage', 0, 0, W, H, 'plant_on')
pic(12, 66, 318, 484, 'hm_plate', depth=2)
dial(41, 74, 260, 'hm_dial_load', 'hm_needle', 'needleLoad')
text(12, 334, 318, 32, 'watts', 30, CREAM, 'center')
text(12, 366, 318, 22, 'ready', 19, DIM, 'center')
dial(26, 394, 140, 'hm_dial_battery', 'hm_needle', 'needleBattery', .83, .83)
dial(176, 394, 140, 'hm_dial_fuel', 'hm_needle', 'needleFuel', .83, .83)
for i, (k, name, ico, col) in enumerate((('sun', 'SOLAR', 'hm_sun', AMBER), ('cell', 'BATTERY', 'hm_batt', '121,206,110'), ('gen', 'GENERATORS', 'hm_gen', '222,120,62'))):
    y = 66 + i * 130
    box(342, y, 300, 122)
    pic(354, y + 12, 44, 44, ico, col)
    text(408, y + 10, 130, 26, '=' + name, 22)
    text(516, y + 10, 114, 28, k, 26, CREAM, 'right')
    bar(408, y + 42, 222, 14, k + '_fill', col)
    text(354, y + 74, 278, 26, k + '_note', 20, DIM)
box(342, 456, 300, 94)
text(354, 464, 278, 24, 'lines', 20, 'lines_rgb', 'center')
button('main', 354, 494, 132, 44, 'main_btn', 22, 'mine_on')
button('breakers', 498, 494, 132, 44, '=BREAKERS', 22)
text(654, 66, 250, 26, 'list', 22, AMBER)
rows(654, 96, 374)
pager(860, 500)
end()

# Breakers: one row for every wire leaving a switchboard or wall panel
rect('linesPage', 0, 0, W, H, 'lines_on')
pic(12, 60, 1016, 494, 'hm_plate_wide', depth=2)
for x, w, t, j in ((66, 300, 'LINE', 'left'), (376, 270, 'LOAD', 'left'), (660, 190, 'TRIPS ABOVE', 'center')):
    text(x, 68, w, 22, '=' + t, 18, DIM, j)
text(836, 68, 160, 22, 'lines_total', 18, AMBER, 'right')
for i in range(9):
    k = f'l{i}'
    rect(k + 'row', 24, 94 + i * 50, 992, 46, k + '_on')
    box(0, 0, 992, 46, '[mediumGrey]')
    add(f'<sprite depth="4" pos="0,0" width="5" height="46" sprite="menu_empty" color="{{hm_{k}_rgb}}" type="sliced"/>')
    text(12, 11, 26, 26, f'={i+1}', 22, DIM, 'center')
    text(42, 3, 244, 24, k, 21)
    text(42, 25, 300, 20, k + '_note', 17, k + '_rgb')
    button(k + '_name', 290, 4, 50, 22, '=NAME', 14, k + '_can_on')
    text(352, 4, 120, 24, k + '_load', 21)
    rect(k + 'bar', 0, 0, 992, 46, k + '_wired_on')
    bar(352, 30, 264, 9, k + '_fill', '{hm_' + k + '_rgb}')
    end()
    button(k + '_less', 636, 7, 32, 32, '=-', 24, k + '_can_on')
    text(672, 11, 110, 26, k + '_max', 21, CREAM, 'center')
    button(k + '_more', 786, 7, 32, 32, '=+', 24, k + '_can_on')
    button(k, 850, 6, 130, 34, k + '_btn', 20, k + '_can_on')
    end()
end()

# Meter
rect('meterPage', 0, 0, W, H, 'meter_on')
pic(12, 66, 440, 484, 'hm_plate', depth=2)
dial(72, 78, 320, 'hm_dial_output', 'hm_needle_red', 'needleOutput')
text(12, 402, 440, 36, 'watts', 34, CREAM, 'center')
text(12, 440, 440, 24, 'ready', 20, DIM, 'center')
box(132, 474, 200, 40, '20,20,18', 4)
text(132, 482, 200, 28, 'total', 26, AMBER, 'center', 7)
text(12, 520, 440, 22, '=metered since installed', 18, DIM, 'center')
box(464, 66, 564, 384)
text(482, 78, 300, 30, 'deal', 26, 'deal_rgb')
text(700, 80, 310, 26, 'owner', 20, DIM, 'right')
rect('dealCard', 464, 116, 564, 330, 'deal_on')
for i, (k, name) in enumerate((('customer', 'Customer'), ('price', 'Price'), ('now', 'Now'), ('paid', 'Paid so far'), ('cap', 'Limit'))):
    text(18, 6 + i * 30, 130, 26, '=' + name, 20, DIM)
    text(150, 6 + i * 30, 396, 26, k, 22)
rect('acceptCard', 0, 160, 564, 50, 'accept_on')
step(0, 'My limit', 'capBack', 'limit', 'capNext')
end()
rect('payCard', 0, 214, 564, 44, 'pay_on')
text(18, 11, 130, 26, '=My Dukes', 20, DIM)
text(150, 9, 120, 28, 'credits', 24, AMBER)
button('pay100', 296, 4, 120, 36, '=ADD 100', 20)
button('pay500', 426, 4, 120, 36, '=ADD 500', 20)
end()
button('accept', 18, 274, 250, 44, '=SIGN UP', 24, 'accept_on')
button('end', 296, 274, 250, 44, 'end_btn', 24, 'end_on')
end()
rect('offerCard', 464, 116, 564, 330, 'offer_on')
step(14, 'Customer', 'whoBack', 'who', 'whoNext')
step(76, 'Price', 'rateBack', 'rate', 'rateNext', 'rate_note')
button('offer', 140, 186, 324, 46, '=PUT UP FOR SALE', 24)
text(18, 252, 528, 24, 'gate_note', 18, DIM, 'center')
button('gate', 140, 280, 324, 38, 'gate_btn', 20, 'gate_on')
end()
box(464, 460, 564, 90)
wrap(478, 468, 536, 76, 'trace', 18, DIM)
end()

# Climate: the same page for a thermostat, vent or unit
rect('climatePage', 0, 0, W, H, 'climate_on')
pic(12, 60, 440, 492, 'hm_plate', depth=2)
dial(82, 68, 300, 'hm_dial_temp', 'hm_needle_set', 'needleTarget')
add(f'<sprite depth="7" name="needleIndoor" pos="232,-218" width="300" height="300" sprite="hm_needle" pivot="center"/>')
text(12, 374, 440, 40, 'indoor', 38, CREAM, 'center')
text(12, 416, 440, 22, '=in this home', 18, DIM, 'center')
text(28, 456, 100, 26, '=TARGET', 20, DIM)
button('cooler', 130, 450, 44, 38, '=-', 28, 'mine_on')
box(182, 450, 100, 38, '20,20,18', 4)
text(182, 456, 100, 28, 'target', 26, AMBER, 'center', 7)
button('warmer', 290, 450, 44, 38, '=+', 28, 'mine_on')
text(28, 508, 100, 26, '=MODE', 20, DIM)
box(182, 500, 100, 38, '20,20,18', 4)
text(182, 507, 100, 28, 'mode', 24, AMBER, 'center', 7)
button('mode', 290, 500, 130, 38, '=CHANGE', 20, 'mine_on')
for x, w, name, k, col in ((464, 190, 'NOW', 'state', 'state_rgb'), (662, 176, 'OUTSIDE', 'outside', CREAM), (846, 182, 'USING', 'climate_watts', CREAM)):
    box(x, 60, w, 52)
    text(x + 10, 76, 70, 22, '=' + name, 16, DIM)
    text(x + 62, 72, w - 72, 28, k, 22, col, 'right')
text(464, 122, 190, 24, 'list', 20, AMBER)
text(656, 122, 196, 24, 'season', 18, DIM, 'right')
rows(464, 150, 564)
pager(860, 116)
end()

# Transfer switch: the two supplies on the left, the blade in the middle, the house on the right.
rect('transferPage', 0, 0, W, H, 'transfer_on')
def lane(x, y, w, h, col): add(f'<sprite depth="4" pos="{x},{-y}" width="{w}" height="{h}" sprite="menu_empty" color="{{hm_{col}}}" type="sliced"/>')
for y, k, name, ico, col in ((60, 'h', 'HOME', 'hm_batt', '121,206,110'), (310, 'g', 'GRID', 'ui_game_symbol_electric_power', AMBER)):
    box(12, y, 420, 240)
    add(f'<sprite depth="4" pos="12,{-y}" width="5" height="240" sprite="menu_empty" color="{{hm_{k}_state_rgb}}" type="sliced"/>')
    pic(28, y + 10, 38, 38, ico, col)
    text(78, y + 14, 160, 32, '=' + name, 28)
    text(240, y + 18, 178, 28, k + '_state', 24, k + '_state_rgb', 'right')
for i, (k, name, ico, col) in enumerate((('h_sun', 'Sun', 'hm_sun', AMBER), ('h_cell', 'Batteries', 'hm_batt', '121,206,110'), ('h_gen', 'Generators', 'hm_gen', '222,120,62'))):
    y = 116 + i * 38
    pic(32, y, 28, 28, ico, col)
    text(78, y + 2, 160, 26, '=' + name, 21, DIM)
    text(320, y + 1, 98, 28, k, 23, k + '_rgb', 'right')
    if i: text(196, y + 3, 118, 24, k + '_time', 19, AMBER, 'right')
bar(32, 238, 386, 14, 'h_fill', '121,206,110')
bar(32, 254, 386, 5, 'h_keep_fill', AMBER)
text(32, 268, 386, 24, 'h_note', 18, DIM)
for i, (k, name) in enumerate((('g_who', 'Supplier'), ('g_rate', 'Price'), ('g_today', 'Spent today'), ('g_time', 'Your Dukes last'))):
    y = 362 + i * 38
    text(32, y + 2, 160, 26, '=' + name, 21, DIM)
    text(190, y, 228, 30, k, 25, AMBER if i >= 2 else CREAM, 'right')
text(32, 514, 386, 24, 'g_note', 18, DIM)
# The power path. Only the lit lanes carry power. The blade rests on one contact, as in the cabinet.
lane(432, 176, 100, 8, 'path_h_rgb'); lane(432, 426, 100, 8, 'path_g_rgb')
lane(524, 176, 8, 66, 'path_h_rgb'); lane(524, 368, 8, 66, 'path_g_rgb')
lane(576, 301, 84, 8, 'path_o_rgb')
box(480, 232, 100, 146, '20,20,18', 2)
for y in (242, 354): pic(521, y, 14, 14, 'menu_empty', '200,190,160', 5)
for y, k in ((256, 'blade_h_on'), (305, 'blade_g_on')):
    rect(k[:7], 0, 0, W, H, k); lane(524, y, 8, 49, 'blade_rgb'); end()
lane(524, 301, 56, 8, 'blade_rgb')
text(536, 240, 42, 20, '=HOME', 14, DIM); text(536, 352, 42, 20, '=GRID', 14, DIM)
box(660, 60, 368, 262)
text(660, 76, 368, 26, '=YOUR HOUSE', 22, DIM, 'center')
text(660, 112, 368, 52, 'house', 48, CREAM, 'center')
text(660, 172, 368, 32, 'house_state', 28, 'house_state_rgb', 'center')
for i, name in enumerate(('AUTO', 'HOME', 'GRID')):
    x = 676 + i * 114
    lane(x, 264, 106, 5, f'm{i}_rgb')
    button(f'mode{i}', x, 222, 106, 40, '=' + name, 22, 'mine_on')
text(660, 284, 368, 24, '=AUTO: your own power first, then the grid', 17, DIM, 'center')
box(660, 334, 368, 216)
text(676, 348, 180, 24, '=KEEP IN BATTERIES', 18, DIM)
button('keepBack', 860, 342, 38, 34, '=-', 26, 'mine_on')
text(900, 347, 76, 28, 'keep', 24, AMBER, 'center')
button('keepNext', 978, 342, 38, 34, '=+', 26, 'mine_on')
text(676, 380, 340, 22, 'keep_note', 17, DIM)
text(676, 418, 180, 24, '=WHEN THAT IS USED UP', 18, DIM)
text(676, 444, 232, 28, 'order', 21, AMBER)
button('orderFlip', 916, 438, 100, 34, '=CHANGE', 18, 'mine_on')
text(676, 500, 232, 24, '=Wires on the wrong side?', 18, DIM)
button('swap', 916, 494, 100, 34, '=SWAP', 18, 'mine_on')
end()

# Company
rect('companyPage', 0, 0, W, H, 'company_on')
pic(12, 66, 300, 484, 'hm_plate', depth=2)
text(12, 84, 300, 24, 'rank_no', 20, DIM, 'center')
text(12, 108, 300, 38, 'rank', 34, AMBER, 'center')
bar(36, 154, 252, 14, 'rank_fill', AMBER)
text(24, 176, 276, 24, 'rank_note', 18, DIM, 'center')
for i, (k, name) in enumerate((('credits', 'Dukes'), ('customers', 'Customers'), ('sold', 'Energy sold'), ('earned', 'Earned'), ('spent', 'Spent on power'))):
    y = 210 + i * 46
    box(28, y, 268, 41, '20,20,18', 4)
    text(40, y + 10, 130, 24, '=' + name, 19, DIM, depth=7)
    text(160, y + 7, 124, 30, k, 25, CREAM, 'right', 7)
button('cashBack', 28, 446, 38, 34, '=-', 24)
text(70, 452, 60, 26, 'sum', 22, AMBER, 'center')
button('cashNext', 134, 446, 38, 34, '=+', 24)
button('rename', 184, 446, 112, 34, '=RENAME', 18, 'own_on')
button('payIn', 28, 490, 130, 44, '=PAY IN', 21)
button('payOut', 166, 490, 130, 44, '=TAKE OUT', 21)
box(324, 66, 330, 484)
text(338, 76, 180, 28, '=JOB BOARD', 24, AMBER)
text(500, 80, 142, 24, 'goals', 18, DIM, 'right')
for i in range(7):
    y = 116 + i * 60
    pic(338, y + 4, 30, 30, f'=g{i}_icon', f'g{i}_rgb')
    text(380, y + 6, 264 if i < 6 else 160, 28, f'g{i}', 20)
button('station', 552, 476, 90, 34, '=REPORT', 18)
text(666, 66, 220, 26, 'list', 22, AMBER)
button('staff', 898, 60, 130, 32, 'staff_btn', 20)
rows(666, 96, 362)
pager(860, 500)
end()

# Admins: the companies you work for on the left, the people who run this one on the right.
rect('staffPage', 0, 0, W, H, 'staff_on')
text(16, 66, 300, 26, '=WORKING FOR', 22, AMBER)
text(320, 70, 172, 22, 'firms', 18, DIM, 'right')
rows(12, 96, 484, 'f')
button('staffBack', 12, 502, 160, 38, '=BACK', 20)
text(512, 66, 300, 26, 'list', 22, AMBER)
rows(508, 96, 520)
pager(860, 60)
rect('hireCard', 508, 496, 520, 54, 'own_on')
box(0, 0, 520, 54)
button('whoBack', 12, 10, 36, 34, '=-', 26)
text(56, 14, 254, 28, 'who', 24, CREAM, 'center')
button('whoNext', 318, 10, 36, 34, '=+', 26)
button('hire', 370, 10, 138, 34, '=ADD ADMIN', 20)
end()
end()

# First-time naming, for a company or a plant
rect('setupPage', 0, 0, W, H, 'setup_on')
pic(220, 120, 600, 340, 'hm_plate', depth=2)
text(220, 150, 600, 40, 'setup_head', 34, AMBER, 'center')
wrap(260, 200, 520, 60, 'setup', 22, CREAM, 'center')
add('<textfield name="hmName" depth="7" pos="320,-280" width="400" height="44" character_limit="24" backgroundcolor="20,20,18" bordercolor="[lightGrey]"/>')
button('setup', 390, 350, 260, 50, 'setup_btn', 26)
button('nameBack', 450, 412, 140, 34, '=BACK', 20, 'naming_on')
end()

box(0, H - 44, W, 44, '30,30,28', 3)
text(16, H - 34, W - 32, 28, 'foot', 22, 'foot_rgb')
add('</window>')

SCALE = 4


def icon(draw, size=64):
    im = Image.new('RGBA', (size * SCALE,) * 2)
    draw(ImageDraw.Draw(im), size * SCALE / 64)
    return im.resize((size, size), Image.LANCZOS)
def sun(d, s):
    w = (255,) * 4
    d.ellipse([20*s, 20*s, 44*s, 44*s], fill=w)
    for a in range(8):
        c, n = math.cos(a*math.pi/4), math.sin(a*math.pi/4)
        d.line([(32+17*c)*s, (32+17*n)*s, (32+27*c)*s, (32+27*n)*s], fill=w, width=int(5*s))
def batt(d, s):
    w = (255,) * 4
    d.rounded_rectangle([8*s, 18*s, 52*s, 48*s], 4*s, outline=w, width=int(5*s)); d.rectangle([52*s, 27*s, 58*s, 39*s], fill=w)
    for x in (17, 28, 39): d.rectangle([x*s, 27*s, (x+6)*s, 39*s], fill=w)
def gen(d, s):
    w = (255,) * 4
    for a in range(8):
        c, n = math.cos(a*math.pi/4), math.sin(a*math.pi/4)
        d.line([32*s, 32*s, (32+27*c)*s, (32+27*n)*s], fill=w, width=int(10*s))
    d.ellipse([12*s, 12*s, 52*s, 52*s], fill=w)
    d.polygon([(p[0]*s, p[1]*s) for p in ((36,15),(22,35),(31,35),(28,49),(42,28),(33,28))], fill=(0, 0, 0, 0))
def deal(d, s):
    w = (255,) * 4
    d.rounded_rectangle([12*s, 6*s, 52*s, 58*s], 4*s, outline=w, width=int(5*s))
    for y in (20, 30): d.line([21*s, y*s, 43*s, y*s], fill=w, width=int(4*s))
    d.line([21*s, 45*s, 27*s, 41*s, 32*s, 47*s, 43*s, 42*s], fill=w, width=int(3*s))
def flame(d, s):
    w = (255,) * 4; t = [i*math.pi/20 for i in range(41)]
    drop = lambda cx, by, r, h: [(( cx+r*math.sin(a)*(1-math.cos(a))/1.3)*s, (by-h*(1+math.cos(a))/2)*s) for a in t]
    d.polygon(drop(32, 60, 26, 56), fill=w); d.polygon(drop(32, 56, 12, 26), fill=(0, 0, 0, 0))
def cool(d, s):
    w = (255,) * 4
    for a in range(6):
        c, n = math.cos(a*math.pi/3+math.pi/2), math.sin(a*math.pi/3+math.pi/2); P = lambda r, q: ((32+c*r-n*q)*s, (32+n*r+c*q)*s)
        d.line([P(0, 0), P(28, 0)], fill=w, width=int(4.5*s)); d.line([P(25, 8), P(17, 0), P(25, -8)], fill=w, width=int(4*s))
def pump(d, s):
    w = (255,) * 4
    for x, y, k in ((10, 24, 1), (54, 40, -1)):
        d.line([x*s, y*s, (x+k*36)*s, y*s], fill=w, width=int(7*s)); e = x+k*44; d.polygon([(e*s, y*s), ((e-k*14)*s, (y-11)*s), ((e-k*14)*s, (y+11)*s)], fill=w)
def vent(d, s):
    w = (255,) * 4; d.rounded_rectangle([7*s, 14*s, 57*s, 50*s], 3*s, outline=w, width=int(4.5*s))
    for y in (23, 32, 41): d.line([15*s, y*s, 49*s, y*s], fill=w, width=int(4.5*s))
def comfort(d, s):
    w = (255,) * 4
    d.line([(5*s, 32*s), (32*s, 8*s), (59*s, 32*s)], fill=w, width=int(5.5*s), joint='curve'); d.line([(13*s, 29*s), (13*s, 57*s), (51*s, 57*s), (51*s, 29*s)], fill=w, width=int(5*s), joint='curve')
    d.rounded_rectangle([28.5*s, 23*s, 35.5*s, 46*s], 3.5*s, fill=w); d.ellipse([25*s, 39*s, 39*s, 53*s], fill=w)
def admin(d, s):
    w = (255,) * 4
    d.ellipse([21*s, 7*s, 43*s, 29*s], fill=w); d.pieslice([9*s, 33*s, 55*s, 81*s], 180, 360, fill=w)
    d.polygon([(27*s, 33*s), (37*s, 33*s), (32*s, 47*s)], fill=(0, 0, 0, 0))
def todo(d, s): d.rounded_rectangle([12*s, 12*s, 52*s, 52*s], 5*s, outline=(255,)*4, width=int(5*s))
def done(d, s):
    todo(d, s); d.line([21*s, 32*s, 30*s, 41*s, 45*s, 22*s], fill=(255,)*4, width=int(7*s), joint='curve')
def plate(w=440, h=484):
    """Dark painted instrument panel with a pressed edge and four screws."""
    import numpy as np
    rng = np.random.default_rng(7)
    n = Image.fromarray((rng.random((h // 4, w // 4)) * 255).astype('uint8')).resize((w, h), Image.BICUBIC)
    v = 50 + (np.asarray(n, float) - 128) * .035 + rng.normal(0, 1.1, (h, w)) + np.linspace(4, -4, h)[:, None]
    im = Image.fromarray(np.dstack([v, v, v * .95, np.full((h, w), 255)]).clip(0, 255).astype('uint8'), 'RGBA')
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w-1, h-1], outline=(8, 8, 8, 255), width=3); d.line([4, 4, w-5, 4], fill=(86, 86, 80, 255)); d.line([4, 4, 4, h-5], fill=(74, 74, 70, 255))
    for x, y in ((16, 16), (w-17, 16), (16, h-17), (w-17, h-17)):
        d.ellipse([x-6, y-6, x+6, y+6], fill=(112, 110, 102, 255), outline=(20, 20, 18, 255)); d.line([x-4, y-3, x+4, y+3], fill=(34, 34, 32, 255), width=2)
    return im
def hazard():
    im = Image.new('RGBA', (1040 * 2, 16), (30, 30, 28, 255)); d = ImageDraw.Draw(im)
    for x in range(-40, 2100, 56): d.polygon([(x, 16), (x+28, 16), (x+44, 0), (x+16, 0)], fill=(214, 156, 48, 255))
    return im.resize((1040, 8), Image.LANCZOS)


config, atlas = map(Path, sys.argv[1:3])
config.mkdir(parents=True, exist_ok=True)
nl = '\n'
(config / 'windows.xml').write_text('<!-- Written by art/screens.py. Edit that file, not this one. -->\n<configs>\n<append xpath="/windows">\n' + nl.join(out) + '\n</append>\n</configs>\n', encoding='utf-8')
(config / 'xui.xml').write_text('<configs>\n<append xpath="/xui">\n<window_group name="hmConsole" close_compass_on_open="true" defaultselected="hmConsole">\n<window name="hmConsole"/>\n</window_group>\n</append>\n</configs>\n', encoding='utf-8')
for name, f in dict(sun=sun, batt=batt, gen=gen, deal=deal, flame=flame, cool=cool, pump=pump, vent=vent, admin=admin, comfort=comfort, todo=todo, done=done).items(): icon(f).save(atlas / f'hm_{name}.png')
plate().save(atlas / 'hm_plate.png'); plate(1016, 494).save(atlas / 'hm_plate_wide.png'); hazard().save(atlas / 'hm_hazard.png')
