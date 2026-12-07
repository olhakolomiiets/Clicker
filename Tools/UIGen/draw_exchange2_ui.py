"""Procedural UI kit for ExchangePanel2. Usage: py -I draw_ui.py <out_dir>"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

OUT = sys.argv[1]
SS = 4  # supersampling
os.makedirs(OUT, exist_ok=True)
FONT_BOLD = 'C:/Windows/Fonts/ariblk.ttf'


def hexc(h, a=255):
    h = h.lstrip('#')
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def canvas(w, h):
    return Image.new('RGBA', (w * SS, h * SS), (0, 0, 0, 0))


def rr_mask(size, box, r):
    m = Image.new('L', size, 0)
    ImageDraw.Draw(m).rounded_rectangle([v * SS for v in box], radius=r * SS, fill=255)
    return m


def ellipse_mask(size, box):
    m = Image.new('L', size, 0)
    ImageDraw.Draw(m).ellipse([v * SS for v in box], fill=255)
    return m


def vgrad(size, top, bottom, y0=0, y1=None):
    w, h = size
    y0 *= SS
    y1 = h if y1 is None else y1 * SS
    g = Image.new('RGBA', size)
    d = ImageDraw.Draw(g)
    for y in range(h):
        t = min(1, max(0, (y - y0) / max(1, (y1 - y0))))
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(4))
        d.line([(0, y), (w, y)], fill=c)
    return g


def fill(img, mask, color_or_img):
    layer = color_or_img if isinstance(color_or_img, Image.Image) else Image.new('RGBA', img.size, color_or_img)
    a = ImageChops.multiply(layer.getchannel('A'), mask)
    layer = layer.copy()
    layer.putalpha(a)
    img.alpha_composite(layer)


def blur(mask, r):
    return mask.filter(ImageFilter.GaussianBlur(r * SS))


def save(img, name):
    w, h = img.size
    img.resize((w // SS, h // SS), Image.LANCZOS).save(os.path.join(OUT, name))
    print('saved', name, w // SS, h // SS)


# ---------------------------------------------------------------- panel frame
def panel():
    W = H = 256
    img = canvas(W, H)
    s = img.size
    # drop shadow
    fill(img, blur(rr_mask(s, (6, 10, W - 6, H - 2), 58), 4), hexc('#000000', 120))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 6), 58), hexc('#0a1c4f'))                     # outline
    fill(img, rr_mask(s, (9, 9, W - 9, H - 11), 53), vgrad(s, hexc('#9fd6ff'), hexc('#2c64cf')))  # bevel
    fill(img, rr_mask(s, (17, 17, W - 17, H - 19), 45), hexc('#16357f'))                  # inner frame
    fill(img, rr_mask(s, (22, 22, W - 22, H - 24), 40), vgrad(s, hexc('#3770d8'), hexc('#1c44a0'), 22, H - 24))
    # inner shadow at top + soft light at bottom
    inner = rr_mask(s, (22, 22, W - 22, H - 24), 40)
    shade = ImageChops.subtract(inner, blur(rr_mask(s, (22, 30, W - 22, H - 20), 40), 3))
    fill(img, shade, hexc('#0b1f5c', 170))
    # bevel highlight line
    hl = ImageChops.subtract(rr_mask(s, (9, 9, W - 9, H - 11), 53), rr_mask(s, (9, 12, W - 9, H - 11), 53))
    fill(img, hl, hexc('#ffffff', 200))
    # gold corner lights
    for x in (30, W - 30 - 26):
        for y in (2, H - 14):
            fill(img, rr_mask(s, (x, y, x + 26, y + 10), 5), hexc('#7a4a00'))
            fill(img, rr_mask(s, (x + 2, y + 2, x + 24, y + 8), 3), vgrad(s, hexc('#fff2a8'), hexc('#ffb20f'), y + 2, y + 8))
    save(img, 'ex2_panel.png')


# ---------------------------------------------------------------- title plate
def title_plate():
    W, H = 256, 160
    img = canvas(W, H)
    s = img.size
    fill(img, blur(rr_mask(s, (6, 10, W - 6, H - 2), 44), 4), hexc('#000000', 130))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 6), 46), hexc('#0a1c4f'))
    fill(img, rr_mask(s, (9, 9, W - 9, H - 11), 41), vgrad(s, hexc('#d6efff'), hexc('#4d8ff0')))
    fill(img, rr_mask(s, (15, 15, W - 15, H - 17), 35), vgrad(s, hexc('#4a8cf5'), hexc('#1d48ad'), 15, H - 17))
    gloss = rr_mask(s, (19, 18, W - 19, H // 2), 30)
    fill(img, gloss, vgrad(s, hexc('#ffffff', 90), hexc('#ffffff', 0), 18, H // 2))
    # gold lights on the bottom edge corners
    for x in (34, W - 34 - 22):
        fill(img, rr_mask(s, (x, H - 14, x + 22, H - 5), 4), hexc('#7a4a00'))
        fill(img, rr_mask(s, (x + 2, H - 12, x + 20, H - 7), 3), hexc('#ffd84a'))
    save(img, 'ex2_title_plate.png')


# ---------------------------------------------------------------- rows
def row_plate():
    W, H = 128, 96
    img = canvas(W, H)
    s = img.size
    fill(img, rr_mask(s, (2, 2, W - 2, H - 2), 30), hexc('#5b9cf2', 170))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 4), 28), vgrad(s, hexc('#1b4596', 235), hexc('#12357c', 235)))
    hl = ImageChops.subtract(rr_mask(s, (4, 4, W - 4, H - 4), 28), rr_mask(s, (4, 7, W - 4, H - 4), 28))
    fill(img, hl, hexc('#9fd0ff', 120))
    save(img, 'ex2_row.png')


def dropdown_plate():
    W, H = 128, 120
    img = canvas(W, H)
    s = img.size
    fill(img, rr_mask(s, (2, 2, W - 2, H - 2), 40), hexc('#0a1c4f'))
    fill(img, rr_mask(s, (6, 6, W - 6, H - 6), 36), vgrad(s, hexc('#a9dcff'), hexc('#3c7fe6')))
    fill(img, rr_mask(s, (11, 11, W - 11, H - 11), 31), vgrad(s, hexc('#173f96'), hexc('#0f2c6e'), 11, H - 11))
    inner = rr_mask(s, (11, 11, W - 11, H - 11), 31)
    fill(img, ImageChops.subtract(inner, blur(rr_mask(s, (11, 18, W - 11, H - 8), 31), 3)), hexc('#06143d', 160))
    save(img, 'ex2_dropdown.png')


def inset_pill():
    W, H = 128, 100
    img = canvas(W, H)
    s = img.size
    fill(img, rr_mask(s, (2, 2, W - 2, H - 2), 48), hexc('#6aa8f5', 150))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 5), 46), hexc('#081a47'))
    inner = rr_mask(s, (4, 4, W - 4, H - 5), 46)
    fill(img, ImageChops.subtract(inner, blur(rr_mask(s, (4, 12, W - 4, H - 2), 46), 3)), hexc('#000000', 150))
    save(img, 'ex2_inset.png')


# ---------------------------------------------------------------- buttons
def round_button():
    W = H = 128
    img = canvas(W, H)
    s = img.size
    fill(img, blur(ellipse_mask(s, (6, 10, W - 6, H - 2)), 3), hexc('#000000', 120))
    fill(img, ellipse_mask(s, (4, 4, W - 4, H - 6)), hexc('#0a1c4f'))
    fill(img, ellipse_mask(s, (9, 9, W - 9, H - 11)), hexc('#1555b8'))                      # lip
    fill(img, ellipse_mask(s, (9, 9, W - 9, H - 17)), vgrad(s, hexc('#8fd0ff'), hexc('#2b7ae8'), 9, H - 17))
    fill(img, ellipse_mask(s, (24, 14, W - 24, H // 2 - 2)), vgrad(s, hexc('#ffffff', 150), hexc('#ffffff', 10), 14, H // 2))
    save(img, 'ex2_btn_round.png')


def green_button():
    W, H = 256, 140
    img = canvas(W, H)
    s = img.size
    fill(img, blur(rr_mask(s, (8, 14, W - 8, H - 2), 60), 4), hexc('#000000', 120))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 6), 64), hexc('#1d4a08'))                       # outline
    fill(img, rr_mask(s, (9, 9, W - 9, H - 11), 59), hexc('#3c8f12'))                       # 3D lip
    fill(img, rr_mask(s, (9, 9, W - 9, H - 23), 59), vgrad(s, hexc('#c7ff6a'), hexc('#52c41a'), 9, H - 23))
    fill(img, rr_mask(s, (22, 14, W - 22, (H - 23) // 2 + 4), 40), vgrad(s, hexc('#ffffff', 140), hexc('#ffffff', 15), 14, (H - 23) // 2 + 4))
    save(img, 'ex2_btn_green.png')


def red_button():
    W = H = 128
    img = canvas(W, H)
    s = img.size
    fill(img, blur(rr_mask(s, (6, 10, W - 6, H - 2), 34), 3), hexc('#000000', 130))
    fill(img, rr_mask(s, (4, 4, W - 4, H - 6), 34), hexc('#5a0a10'))
    fill(img, rr_mask(s, (8, 8, W - 8, H - 10), 30), hexc('#ffffff'))
    fill(img, rr_mask(s, (14, 14, W - 14, H - 16), 24), hexc('#9e0f1c'))
    fill(img, rr_mask(s, (14, 14, W - 14, H - 24), 24), vgrad(s, hexc('#ff7a7a'), hexc('#e0202e'), 14, H - 24))
    fill(img, rr_mask(s, (22, 18, W - 22, H // 2 - 2), 18), vgrad(s, hexc('#ffffff', 140), hexc('#ffffff', 10), 18, H // 2))
    save(img, 'ex2_btn_red.png')


# ---------------------------------------------------------------- glyph icons
def stroke_icon(name, draw_fn, size=64, shadow=True):
    img = canvas(size, size)
    s = img.size
    m = Image.new('L', s, 0)
    draw_fn(ImageDraw.Draw(m))
    if shadow:
        sh = Image.new('L', s, 0)
        sh.paste(m, (0, 3 * SS))
        fill(img, blur(sh, 1.2), hexc('#0a1c4f', 200))
    fill(img, m, hexc('#ffffff'))
    save(img, name)


def x_icon(d):
    w = 11 * SS
    d.line([(14 * SS, 14 * SS), (50 * SS, 50 * SS)], fill=255, width=w)
    d.line([(50 * SS, 14 * SS), (14 * SS, 50 * SS)], fill=255, width=w)
    for p in ((14, 14), (50, 50), (50, 14), (14, 50)):
        d.ellipse([(p[0] - 5.5) * SS, (p[1] - 5.5) * SS, (p[0] + 5.5) * SS, (p[1] + 5.5) * SS], fill=255)


def chevron_icon(d):
    w = 10 * SS
    pts = [(12 * SS, 22 * SS), (32 * SS, 42 * SS), (52 * SS, 22 * SS)]
    d.line(pts, fill=255, width=w, joint='curve')
    for p in (pts[0], pts[2]):
        d.ellipse([p[0] - 5 * SS, p[1] - 5 * SS, p[0] + 5 * SS, p[1] + 5 * SS], fill=255)


def plus_icon(d):
    d.rounded_rectangle([12 * SS, 26 * SS, 52 * SS, 38 * SS], radius=6 * SS, fill=255)
    d.rounded_rectangle([26 * SS, 12 * SS, 38 * SS, 52 * SS], radius=6 * SS, fill=255)


def minus_icon(d):
    d.rounded_rectangle([12 * SS, 26 * SS, 52 * SS, 38 * SS], radius=6 * SS, fill=255)


# ---------------------------------------------------------------- color icons
def coin(img, cx, cy, r, label='$'):
    s = img.size
    fill(img, ellipse_mask(s, (cx - r, cy - r + 3, cx + r, cy + r + 3)), hexc('#000000', 70))
    fill(img, ellipse_mask(s, (cx - r, cy - r, cx + r, cy + r)), hexc('#8a5200'))
    fill(img, ellipse_mask(s, (cx - r + 3, cy - r + 3, cx + r - 3, cy + r - 3)), vgrad(s, hexc('#fff3a0'), hexc('#f0a000'), cy - r, cy + r))
    ri = r * 0.68
    fill(img, ellipse_mask(s, (cx - ri, cy - ri, cx + ri, cy + ri)), vgrad(s, hexc('#e89a00'), hexc('#ffd64a'), cy - ri, cy + ri))
    if label:
        f = ImageFont.truetype(FONT_BOLD, int(r * 1.05 * SS))
        d = ImageDraw.Draw(img)
        d.text((cx * SS, (cy + 1) * SS), label, font=f, fill=hexc('#9a5a00'), anchor='mm')
        d.text((cx * SS, cy * SS), label, font=f, fill=hexc('#fff6c0'), anchor='mm')


def coin_icon():
    img = canvas(128, 128)
    coin(img, 64, 62, 52)
    save(img, 'ex2_icon_coin.png')


def coins_icon():
    img = canvas(128, 128)
    s = img.size
    # stacked coins (side view)
    for i in range(4):
        y = 100 - i * 13
        fill(img, ellipse_mask(s, (14, y - 12, 78, y + 12)), hexc('#8a5200'))
        fill(img, rr_mask(s, (14, y - 6, 78, y + 6), 1), hexc('#d98a00'))
        fill(img, ellipse_mask(s, (14, y - 18, 78, y + 6)), hexc('#8a5200'))
        fill(img, ellipse_mask(s, (17, y - 16, 75, y + 3)), vgrad(s, hexc('#fff0a0'), hexc('#f2a600'), y - 16, y + 3))
    coin(img, 84, 64, 36)
    save(img, 'ex2_icon_coins.png')


def swap_icon(name='ex2_icon_swap.png', top='#b9f0ff', bottom='#2f9cf0', edge='#0a2a66'):
    img = canvas(128, 128)
    s = img.size
    m = Image.new('L', s, 0)
    d = ImageDraw.Draw(m)
    cx, cy, r, w = 64, 64, 40, 15
    d.arc([(cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS], 200, 330, fill=255, width=w * SS)
    d.arc([(cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS], 20, 150, fill=255, width=w * SS)

    def head(angle_deg, direction):
        a = math.radians(angle_deg)
        px, py = cx + (r - w / 2) * math.cos(a), cy + (r - w / 2) * math.sin(a)
        t = a + direction * math.pi / 2  # tangent
        nx, ny = math.cos(a), math.sin(a)
        L, Wd = 26, 22
        tip = (px + L * math.cos(t), py + L * math.sin(t))
        b1 = (px + Wd * nx, py + Wd * ny)
        b2 = (px - Wd * nx, py - Wd * ny)
        d.polygon([(v[0] * SS, v[1] * SS) for v in (tip, b1, b2)], fill=255)

    head(330, 1)
    head(150, 1)
    outline = m.filter(ImageFilter.MaxFilter(4 * SS + 1))
    fill(img, outline, hexc(edge))
    fill(img, m, vgrad(s, hexc(top), hexc(bottom)))
    save(img, name)


panel()
title_plate()
row_plate()
dropdown_plate()
inset_pill()
round_button()
green_button()
red_button()
stroke_icon('ex2_icon_x.png', x_icon)
stroke_icon('ex2_icon_chevron.png', chevron_icon)
stroke_icon('ex2_icon_plus.png', plus_icon)
stroke_icon('ex2_icon_minus.png', minus_icon)
coin_icon()
coins_icon()
swap_icon()
swap_icon('ex2_icon_swap_gold.png', '#fff6b0', '#ffb300', '#7a4a00')
