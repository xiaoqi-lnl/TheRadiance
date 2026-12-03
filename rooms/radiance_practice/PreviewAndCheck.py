"""Check exported geometry, then create a static palette preview (not a gameplay capture)."""
from collections import Counter, deque
from pathlib import Path
from PIL import Image, ImageOps
import sys

root = Path(__file__).resolve().parent
levels = root.parents[1] / 'mod' / 'levels'
game = Path(sys.argv[1])
name = 'radiance_practice'
lines = (levels / f'{name}.txt').read_text().splitlines()
assert lines[0] == name
assert lines[1].split('|')[0] == '70*40'
assert lines[3] == '0,0', 'expected one camera at origin'
tiles = [tuple(map(int, v.split(','))) for v in lines[11].split('|') if v]
assert len(tiles) == 70 * 40
cells = {(i // 40, i % 40): v for i, v in enumerate(tiles)}
mouths = [p for p, v in cells.items() if v[0] == 4]
ends = [p for p, v in cells.items() if 4 in v[1:]]
assert len(mouths) == len(ends) == 4, (mouths, ends)
reached = set()
for mouth in mouths:
    queue, seen, found = deque([mouth]), {mouth}, set()
    while queue:
        x, y = queue.popleft()
        if (x, y) in ends:
            found.add((x, y))
        for q in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
            if q not in seen and 3 in cells.get(q, ())[1:]:
                seen.add(q)
                queue.append(q)
    assert len(found) == 1, f'broken/ambiguous entrance: {mouth}: {found}'
    reached.update(found)
assert reached == set(ends)
assert all(cells[x,y][0] == 0 for x in range(27,43) for y in range(5,34))
assert all(cells[x,39][0] == 1 for x in range(70)), 'floor has a hole'
assert '|' not in lines[1] or lines[1].split('|')[1] == '-1', 'expected no water'
lightmap = Image.open(root / f'{name}.png')
assert lightmap.size == (1940,1220)
assert lightmap.convert('L').getpixel((0,0)) == 0
assert lightmap.convert('L').getpixel((1939,1219)) == 0
render = Image.open(levels / f'{name}_1.png').convert('RGB')
assert render.size == (1400,800)
# Dry palette 0 with static depth fog. Dynamic noise and lighting remain game-owned.
palette = Image.open(game / 'RainWorld_Data/StreamingAssets/palettes/palette0.png').convert('RGB')
fog = palette.getpixel((1,0))
fog_amount = palette.getpixel((9,0))[0] / 255
colours = []
for red, green, blue in render.get_flattened_data():
    if (red,green,blue) == (255,255,255):
        colour = palette.getpixel((0,0))
    else:
        red = red - 90 if red > 90 else red
        band = min(2,max(0,(red-1)//30))
        depth = (red-1)%30
        colour = palette.getpixel((0 if green >= 16 else depth,7-band))
        weight = depth / 30 * fog_amount * (0.5 if green >= 16 and depth < 10 else 1)
        colour = tuple(round(a*(1-weight)+b*weight) for a,b in zip(colour,fog))
    colours.append(colour)
preview = Image.new('RGB',render.size)
preview.putdata(colours)
preview.save(root / 'preview.png')
ImageOps.fit(preview,(100,50),method=Image.Resampling.LANCZOS).save(levels / f'{name}_thumb.png')
print('ROOM_CHECK_OK: 70x40, one camera, four connected entrances, open flight corridor, continuous floor, valid PNGs')
print('PREVIEW:',root / 'preview.png')
