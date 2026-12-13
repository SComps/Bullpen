"""
patch_teletype_font.py
Patches TELETYPE1945-1985.ttf to add missing ASCII punctuation glyphs.
Missing: , ' " : ; < = > ? [ \ ] { | }
Style: hand-drawn typewriter, ~600 unit advance, 1000 UPM
x-height ~500, cap-height ~650, baseline=0, ascender=750
Stroke weight ~40-50 units (matching the font's existing thin strokes)
"""
import sys
import shutil
from fontTools.ttLib import TTFont
from fontTools.pens.ttGlyphPen import TTGlyphPen

SRC = r'e:\BullPen\Assets\Fonts\TELETYPE1945-1985.ttf'
DST = r'e:\BullPen\Assets\Fonts\TELETYPE1945-1985.ttf'
BAK = r'e:\BullPen\Assets\Fonts\TELETYPE1945-1985.bak.ttf'

ADV = 601   # advance width (monospace, same as A)
SW  = 38    # stroke half-width
CAP = 640   # cap height
XH  = 490   # x-height
BASE = 0    # baseline
DESC = -180 # descender for comma/semicolon tail

def rect(pen, x0, y0, x1, y1):
    """Draw a filled rectangle (clockwise = filled in TTF)."""
    pen.beginPath()
    pen.endPath()
    # TTGlyphPen uses moveTo/lineTo/closePath
    pen.moveTo((x0, y0))
    pen.lineTo((x0, y1))
    pen.lineTo((x1, y1))
    pen.lineTo((x1, y0))
    pen.closePath()

def add_glyph(font, name, codepoint, draw_fn):
    """Add or replace a glyph in the font."""
    pen = TTGlyphPen(font.getGlyphSet())
    draw_fn(pen)
    glyph = pen.glyph()
    font['glyf'][name] = glyph
    font['hmtx'].metrics[name] = (ADV, 0)
    # Add to cmap
    for table in font['cmap'].tables:
        if table.format in (4, 12):
            table.cmap[codepoint] = name
    # Add to glyph order if not present
    if name not in font.getGlyphOrder():
        font.getGlyphOrder().append(name)

# ── individual glyph draw functions ──────────────────────────────────────────

CX = ADV // 2   # centre x = 300

def draw_comma(pen):
    # dot at ~(285-315, 25-65)  + curved tail down-left
    # dot body
    pen.moveTo((270, 25))
    pen.lineTo((270, 75))
    pen.lineTo((330, 75))
    pen.lineTo((330, 25))
    pen.closePath()
    # tail: narrow stroke descending left
    pen.moveTo((270, 25))
    pen.lineTo((245, -60))
    pen.lineTo((275, -60))
    pen.lineTo((300, 25))
    pen.closePath()

def draw_apostrophe(pen):
    # small straight tick at top (like in existing period but higher)
    # top-centre around (280-320, 580-650)
    pen.moveTo((270, 560))
    pen.lineTo((260, 650))
    pen.lineTo((300, 650))
    pen.lineTo((310, 560))
    pen.closePath()

def draw_doublequote(pen):
    # two vertical ticks side by side at top
    # left tick
    pen.moveTo((210, 560))
    pen.lineTo((200, 650))
    pen.lineTo((240, 650))
    pen.lineTo((250, 560))
    pen.closePath()
    # right tick
    pen.moveTo((350, 560))
    pen.lineTo((340, 650))
    pen.lineTo((380, 650))
    pen.lineTo((390, 560))
    pen.closePath()

def draw_colon(pen):
    # two dots vertically stacked
    # top dot  ~(265-335, 300-370)
    pen.moveTo((265, 300))
    pen.lineTo((265, 370))
    pen.lineTo((335, 370))
    pen.lineTo((335, 300))
    pen.closePath()
    # bottom dot  ~(265-335, 25-95)
    pen.moveTo((265, 25))
    pen.lineTo((265, 95))
    pen.lineTo((335, 95))
    pen.lineTo((335, 25))
    pen.closePath()

def draw_semicolon(pen):
    # top dot + bottom comma
    # top dot
    pen.moveTo((265, 300))
    pen.lineTo((265, 370))
    pen.lineTo((335, 370))
    pen.lineTo((335, 300))
    pen.closePath()
    # comma dot
    pen.moveTo((265, 25))
    pen.lineTo((265, 75))
    pen.lineTo((325, 75))
    pen.lineTo((325, 25))
    pen.closePath()
    # comma tail
    pen.moveTo((265, 25))
    pen.lineTo((240, -60))
    pen.lineTo((270, -60))
    pen.lineTo((295, 25))
    pen.closePath()

def draw_less(pen):
    # < two strokes forming a left-pointing chevron
    # top arm: from right to tip
    pen.moveTo((450, CAP))
    pen.lineTo((450, CAP - 40))
    pen.lineTo((160, BASE + XH//2 + 20))
    pen.lineTo((160, BASE + XH//2 - 20))
    pen.closePath()
    # bottom arm: tip back to right
    pen.moveTo((160, BASE + XH//2 + 20))
    pen.lineTo((160, BASE + XH//2 - 20))
    pen.lineTo((450, BASE))
    pen.lineTo((450, BASE + 40))
    pen.closePath()

def draw_equals(pen):
    # two horizontal bars
    # top bar
    pen.moveTo((140, 320))
    pen.lineTo((140, 360))
    pen.lineTo((460, 360))
    pen.lineTo((460, 320))
    pen.closePath()
    # bottom bar
    pen.moveTo((140, 160))
    pen.lineTo((140, 200))
    pen.lineTo((460, 200))
    pen.lineTo((460, 160))
    pen.closePath()

def draw_greater(pen):
    # > mirror of <
    pen.moveTo((150, CAP))
    pen.lineTo((150, CAP - 40))
    pen.lineTo((440, BASE + XH//2 + 20))
    pen.lineTo((440, BASE + XH//2 - 20))
    pen.closePath()
    pen.moveTo((440, BASE + XH//2 + 20))
    pen.lineTo((440, BASE + XH//2 - 20))
    pen.lineTo((150, BASE))
    pen.lineTo((150, BASE + 40))
    pen.closePath()

def draw_question(pen):
    # top arc (simplified as 3 rectangles for a blocky typewriter look)
    # top horizontal bar
    pen.moveTo((200, CAP - 40))
    pen.lineTo((200, CAP))
    pen.lineTo((400, CAP))
    pen.lineTo((400, CAP - 40))
    pen.closePath()
    # right vertical
    pen.moveTo((360, XH + 20))
    pen.lineTo((360, CAP))
    pen.lineTo((400, CAP))
    pen.lineTo((400, XH + 20))
    pen.closePath()
    # middle curve bottom horizontal
    pen.moveTo((260, XH + 20))
    pen.lineTo((260, XH + 60))
    pen.lineTo((400, XH + 60))
    pen.lineTo((400, XH + 20))
    pen.closePath()
    # short stem down to gap
    pen.moveTo((260, XH - 20))
    pen.lineTo((260, 150))
    pen.lineTo((300, 150))
    pen.lineTo((300, XH - 20))
    pen.closePath()
    # dot
    pen.moveTo((265, 25))
    pen.lineTo((265, 95))
    pen.lineTo((335, 95))
    pen.lineTo((335, 25))
    pen.closePath()

def draw_bracketleft(pen):
    # [ : vertical bar left + two serifs
    x0, x1 = 220, 260
    pen.moveTo((x0, BASE))
    pen.lineTo((x0, CAP))
    pen.lineTo((x1, CAP))
    pen.lineTo((x1, BASE))
    pen.closePath()
    # top horizontal
    pen.moveTo((x0, CAP - 40))
    pen.lineTo((x0, CAP))
    pen.lineTo((380, CAP))
    pen.lineTo((380, CAP - 40))
    pen.closePath()
    # bottom horizontal
    pen.moveTo((x0, BASE))
    pen.lineTo((x0, BASE + 40))
    pen.lineTo((380, BASE + 40))
    pen.lineTo((380, BASE))
    pen.closePath()

def draw_backslash(pen):
    # \ diagonal from top-left to bottom-right
    pen.moveTo((140, CAP))
    pen.lineTo((140, CAP - 50))
    pen.lineTo((420, BASE))
    pen.lineTo((420, BASE + 50))
    pen.closePath()

def draw_bracketright(pen):
    # ] mirror of [
    x0, x1 = 340, 380
    pen.moveTo((x0, BASE))
    pen.lineTo((x0, CAP))
    pen.lineTo((x1, CAP))
    pen.lineTo((x1, BASE))
    pen.closePath()
    # top horizontal
    pen.moveTo((220, CAP - 40))
    pen.lineTo((220, CAP))
    pen.lineTo((x1, CAP))
    pen.lineTo((x1, CAP - 40))
    pen.closePath()
    # bottom horizontal
    pen.moveTo((220, BASE))
    pen.lineTo((220, BASE + 40))
    pen.lineTo((x1, BASE + 40))
    pen.lineTo((x1, BASE))
    pen.closePath()

def draw_braceleft(pen):
    # { : like [ but with middle bump
    pen.moveTo((300, BASE))
    pen.lineTo((300, XH//2 - 40))
    pen.lineTo((260, XH//2 - 40))
    pen.lineTo((260, XH//2 + 40))
    pen.lineTo((300, XH//2 + 40))
    pen.lineTo((300, CAP))
    # outer left
    pen.lineTo((260, CAP))
    pen.lineTo((260, XH//2 + 80))
    pen.lineTo((200, XH//2 + 40))
    pen.lineTo((200, XH//2 - 40))
    pen.lineTo((260, XH//2 - 80))
    pen.lineTo((260, BASE))
    pen.closePath()
    # top arm
    pen.moveTo((260, CAP - 40))
    pen.lineTo((260, CAP))
    pen.lineTo((360, CAP))
    pen.lineTo((360, CAP - 40))
    pen.closePath()
    # bottom arm
    pen.moveTo((260, BASE))
    pen.lineTo((260, BASE + 40))
    pen.lineTo((360, BASE + 40))
    pen.lineTo((360, BASE))
    pen.closePath()

def draw_pipe(pen):
    # | vertical bar centred
    pen.moveTo((280, BASE))
    pen.lineTo((280, CAP))
    pen.lineTo((320, CAP))
    pen.lineTo((320, BASE))
    pen.closePath()

def draw_braceright(pen):
    # } mirror of {
    pen.moveTo((300, BASE))
    pen.lineTo((300, XH//2 - 40))
    pen.lineTo((340, XH//2 - 40))
    pen.lineTo((340, XH//2 + 40))
    pen.lineTo((300, XH//2 + 40))
    pen.lineTo((300, CAP))
    pen.lineTo((340, CAP))
    pen.lineTo((340, XH//2 - 80))
    pen.lineTo((400, XH//2 - 40))
    pen.lineTo((400, XH//2 + 40))
    pen.lineTo((340, XH//2 + 80))
    pen.lineTo((340, CAP))
    # outer shape done — top/bottom arms
    pen.closePath()
    pen.moveTo((240, CAP - 40))
    pen.lineTo((240, CAP))
    pen.lineTo((340, CAP))
    pen.lineTo((340, CAP - 40))
    pen.closePath()
    pen.moveTo((240, BASE))
    pen.lineTo((240, BASE + 40))
    pen.lineTo((340, BASE + 40))
    pen.lineTo((340, BASE))
    pen.closePath()

# ── Main ──────────────────────────────────────────────────────────────────────

shutil.copy2(SRC, BAK)
print('Backup saved to', BAK)

font = TTFont(SRC)

GLYPHS = [
    ('comma',        0x002C, draw_comma),
    ('quotesingle',  0x0027, draw_apostrophe),
    ('quotedbl',     0x0022, draw_doublequote),
    ('colon',        0x003A, draw_colon),
    ('semicolon',    0x003B, draw_semicolon),
    ('less',         0x003C, draw_less),
    ('equal',        0x003D, draw_equals),
    ('greater',      0x003E, draw_greater),
    ('question',     0x003F, draw_question),
    ('bracketleft',  0x005B, draw_bracketleft),
    ('backslash',    0x005C, draw_backslash),
    ('bracketright', 0x005D, draw_bracketright),
    ('braceleft',    0x007B, draw_braceleft),
    ('bar',          0x007C, draw_pipe),
    ('braceright',   0x007D, draw_braceright),
]

for name, cp, fn in GLYPHS:
    add_glyph(font, name, cp, fn)
    print('Added glyph: %s (U+%04X)' % (name, cp))

font.save(DST)
print('Saved patched font to', DST)
