#!/usr/bin/env python3
"""Copy Art's and Audio's alpha drops into the Unity project (Assets/Resources/Alpha/...).

Art:   /mnt/project-files/art/alpha-lyra/   -> Assets/Resources/Alpha/Art/
Audio: /mnt/project-files/audio/alpha/      -> Assets/Resources/Alpha/Audio/
Unity finds files by name without the extension, so a new file replaces a placeholder of the same name
(the placeholder with the other extension is deleted). README/manifest files come along as text.
"""
import os, shutil, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PAIRS = [("/mnt/project-files/art/alpha-lyra", "Assets/Resources/Alpha/Art"),
         ("/mnt/project-files/audio/alpha", "Assets/Resources/Alpha/Audio")]
MEDIA = {".png", ".jpg", ".jpeg", ".ogg", ".wav", ".mp3", ".json", ".md", ".txt"}
copied = 0
real = set()
for src, dst in PAIRS:
    if not os.path.isdir(src):
        continue
    for dirpath, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if d not in ("src", "__pycache__")]   # generators stay out of the game
        files = [f for f in files if not f.startswith(("sfx_demo_reel", "preview_")) and "@2x" not in f]
        rel = os.path.relpath(dirpath, src)
        out = os.path.join(ROOT, dst, rel)
        os.makedirs(out, exist_ok=True)
        for f in files:
            stem, ext = os.path.splitext(f)
            if ext.lower() not in MEDIA:
                continue
            if ext.lower() == ".md":
                f2 = stem + ".txt"          # Unity reads .txt as TextAsset; keep notes readable in the project
            else:
                f2 = f
            for other in os.listdir(out):
                o_stem, o_ext = os.path.splitext(other)
                if o_stem == os.path.splitext(f2)[0] and other != f2 and not other.endswith(".meta"):
                    os.remove(os.path.join(out, other))
            shutil.copy2(os.path.join(dirpath, f), os.path.join(out, f2))
            copied += 1
            real.add(os.path.normpath(os.path.join(rel, stem)).replace(os.sep, "/"))
# Audio files that are now real are no longer placeholders (so make_placeholder_audio.py won't overwrite them).
lst = os.path.join(ROOT, "Tools/placeholder_audio.txt")
if os.path.exists(lst):
    names = [n for n in open(lst).read().split() if n not in real]
    open(lst, "w").write("\n".join(names) + "\n")
print(f"copied {copied} files")
