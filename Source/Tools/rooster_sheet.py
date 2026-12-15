"""Cut 'Embroidered Rooster Walking Sprite Sheet.png' (3x2 grid of 512px cells)
into a single-row strip Content/Characters/rooster_walk.png.
Every frame uses the same crop window inside its cell, so the rooster keeps the
position the artist drew it at (no jitter). Run: python Tools/rooster_sheet.py"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT.parent / "assets" / "Embroidered Rooster Walking Sprite Sheet.png"
DST = ROOT / "Content" / "Characters" / "rooster_walk.png"
CELL, COLS, ROWS = 512, 3, 2
CROP = (26, 16, 506, 484)   # union of all frame bounds + small margin (480x468)
SCALE = 0.5                 # 240x234 per frame; drawn at ~108px tall in game

sheet = Image.open(SRC).convert("RGBA")
cw, ch = CROP[2] - CROP[0], CROP[3] - CROP[1]
fw, fh = round(cw * SCALE), round(ch * SCALE)
strip = Image.new("RGBA", (fw * COLS * ROWS, fh), (0, 0, 0, 0))
for i in range(COLS * ROWS):
    ox, oy = (i % COLS) * CELL, (i // COLS) * CELL
    frame = sheet.crop((ox + CROP[0], oy + CROP[1], ox + CROP[2], oy + CROP[3]))
    strip.paste(frame.resize((fw, fh), Image.LANCZOS), (i * fw, 0))
DST.parent.mkdir(parents=True, exist_ok=True)
strip.save(DST)
print(f"wrote {DST} ({strip.width}x{strip.height}, frame {fw}x{fh})")
