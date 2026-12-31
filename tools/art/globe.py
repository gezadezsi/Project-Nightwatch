"""The world map: coastlines for the rules (data/coast.json) and the two pictures the globe is drawn from.

Sources, both public domain (see CREDITS.md):
  land-50m.json  Natural Earth, from the npm package world-atlas 2.0.2
  etopo1.jpg     NOAA ETOPO1 relief, from the PyPI package basemap-data 2.0.0

    npm pack world-atlas@2.0.2 && pip download --no-deps basemap-data==2.0.0    # then unpack both
    python3 tools/art/globe.py path/to/land-50m.json path/to/etopo1.jpg
"""
import json, os, sys
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
W, H = 4096, 2048

def clip(ring, edge, inside):
    """The part of a ring on one side of a meridian."""
    out = []
    for (ax, ay), (bx, by) in zip(ring, ring[1:] + ring[:1]):
        if inside(ax): out.append((ax, ay))
        if inside(ax) != inside(bx): out.append((edge, ay + (by - ay) * (edge - ax) / (bx - ax)))
    return out

def split(ring):
    """Cuts a ring at the date line, so that no edge runs the long way round the world."""
    points = [ring[0]]
    for x, y in ring[1:]:
        last = points[-1][0]
        points.append((last + (x - last + 180) % 360 - 180, y))
    # A ring that goes once round the world holds a pole: close it over the pole.
    if abs(points[-1][0] - points[0][0]) > 180:
        pole = -90 if sum(y for _, y in points) < 0 else 90
        points += [(points[-1][0], pole), (points[0][0], pole)]
    for shift in (-360, 0, 360):
        part = [(x + shift, y) for x, y in points]
        part = clip(clip(part, -180, lambda x: x >= -180), 180, lambda x: x <= 180)
        if len(part) > 2: yield part

def rings(path):
    t = json.load(open(path))
    (sx, sy), (tx, ty) = t["transform"]["scale"], t["transform"]["translate"]
    arcs = []
    for arc in t["arcs"]:
        x = y = 0; points = []
        for dx, dy in arc:
            x += dx; y += dy
            points.append((x * sx + tx, y * sy + ty))
        arcs.append(points)

    def ring(ids):
        out = []
        for i in ids:
            part = arcs[i] if i >= 0 else arcs[~i][::-1]
            out += part[1:] if out else part
        return out

    def walk(g):
        if g["type"] == "GeometryCollection":
            for h in g["geometries"]: yield from walk(h)
        elif g["type"] == "Polygon":
            yield from (ring(r) for r in g["arcs"])
        else:
            for polygon in g["arcs"]: yield from (ring(r) for r in polygon)

    return [part for r in walk(t["objects"]["land"]) for part in split(r)]

def mask(all_rings):
    """Red: land. Green: a soft halo round the coast. Holes (lakes) cancel out, as in the rules."""
    size = (W * 2, H * 2)
    land = Image.new("1", size, 0)
    for r in all_rings:
        one = Image.new("1", size, 0)
        ImageDraw.Draw(one).polygon([((lon + 180) / 360 * size[0], (90 - lat) / 180 * size[1]) for lon, lat in r], fill=1)
        box = one.getbbox()
        if box: land.paste(Image.frombytes("1", (box[2] - box[0], box[3] - box[1]), bytes(
            a ^ b for a, b in zip(land.crop(box).tobytes(), one.crop(box).tobytes()))), box)
    land = land.convert("L").resize((W, H), Image.LANCZOS)
    return Image.merge("RGB", (land, land.filter(ImageFilter.GaussianBlur(9)), Image.new("L", (W, H), 0)))

if __name__ == "__main__":
    all_rings = rings(sys.argv[1])
    out = os.path.join(ROOT, "game", "assets", "globe")
    os.makedirs(out, exist_ok=True)
    mask(all_rings).save(os.path.join(out, "land.png"), optimize=True)
    Image.MAX_IMAGE_PIXELS = None
    Image.open(sys.argv[2]).convert("L").resize((W, H), Image.LANCZOS).save(os.path.join(out, "relief.jpg"), quality=85)
    lines = ",\n".join("    " + json.dumps([[round(x, 2), round(y, 2)] for x, y in r], separators=(",", ":")) for r in all_rings)
    with open(os.path.join(ROOT, "data", "coast.json"), "w") as f:
        f.write('{\n  "version": 1,\n  "land": [\n' + lines + "\n  ]\n}\n")
