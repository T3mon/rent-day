"""Packs recorded 138x60 preview frames from /tmp/rent_day_previews/<clip>/ into crisp horizontal
PNG strips in art/previews/<clip>.png (loaded directly by ui/MenuSkills.cs).

Usage:
    godot-mono --path . --windowed --resolution 400x225 --script tools/previews/record.gd
    python3 tools/previews/pack.py
"""
import glob
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, 'tools', 'anim'))
from pngio import png, read_png

SRC = '/tmp/rent_day_previews'
OUT = os.path.join(ROOT, 'art', 'previews')


def pack_clip(clip_dir, out_path):
    files = sorted(glob.glob(os.path.join(clip_dir, '*.png')))
    if not files:
        return 0
    frames = []
    w = h = 0
    for f in files:
        fw, fh, rows = read_png(f)
        w, h = fw, fh
        frames.append(rows)
    strip_rows = [[px for frame in frames for px in frame[y]] for y in range(h)]
    png(out_path, w * len(frames), h, strip_rows)
    return len(frames)


def main():
    os.makedirs(OUT, exist_ok=True)
    clips = sorted(d for d in os.listdir(SRC) if os.path.isdir(os.path.join(SRC, d)))
    for clip in clips:
        out_path = os.path.join(OUT, f'{clip}.png')
        count = pack_clip(os.path.join(SRC, clip), out_path)
        kb = os.path.getsize(out_path) / 1024.0 if os.path.exists(out_path) else 0
        print(f'  {clip:16s} {count:2d} frames  ({kb:5.1f} KB) -> art/previews/{clip}.png')


if __name__ == '__main__':
    main()
