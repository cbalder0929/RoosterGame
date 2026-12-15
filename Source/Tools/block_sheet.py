"""Cut 'blocking animation.png' (6x2 grid of 362px cells) into the game sheet
Content/Characters/rooster_block.png (also 6x2; a single row would pass the 2048px texture limit).
Frames are 234px tall like rooster_walk.png, so both sheets draw at the same scale. The artist's
rooster drifts inside its cells, so every frame is pinned: the red wing patch sits where it does in
the idle frame, and the feet rest on the idle frame's ground line.
Run: python Tools/block_sheet.py"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT.parent / "assets" / "blocking animation.png"
DST = ROOT / "Content" / "Characters" / "rooster_block.png"
CELL, COLS, ROWS = 362, 6, 2
SCALE = 223 / 300           # standing height: walk frame 0 / block frame 0
FRAME_W, FRAME_H = 276, 234
BODY_X = FRAME_W // 2 + 38  # wing patch in the idle frame: 38px right of the frame centre
GROUND_Y = 231              # first row below the feet in the idle frame
# Measured centre of the red wing patch in each source cell.
WING_X = (243, 240, 234, 226, 219, 215, 222, 224, 221, 212, 211, 213)

sheet = Image.open(SRC).convert("RGBA")
size = round(CELL * SCALE)
out = Image.new("RGBA", (FRAME_W * COLS, FRAME_H * ROWS), (0, 0, 0, 0))
for i, wing_x in enumerate(WING_X):
    ox, oy = (i % COLS) * CELL, (i // COLS) * CELL
    pose = sheet.crop((ox, oy, ox + CELL, oy + CELL)).resize((size, size), Image.LANCZOS)
    feet = pose.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()[3]
    frame = Image.new("RGBA", (FRAME_W, FRAME_H), (0, 0, 0, 0))
    frame.paste(pose, (round(BODY_X - wing_x * SCALE), GROUND_Y - feet))
    out.paste(frame, ((i % COLS) * FRAME_W, (i // COLS) * FRAME_H))
DST.parent.mkdir(parents=True, exist_ok=True)
out.save(DST)
print(f"wrote {DST} ({out.width}x{out.height}, frame {FRAME_W}x{FRAME_H})")
