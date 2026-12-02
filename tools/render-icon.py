"""Renders src/PenShelf.App/Assets/penshelf.svg into penshelf.ico and penshelf-256.png next to it.

The generated files are committed, so building the app needs none of this. Run it after editing the SVG:

    python tools/render-icon.py [--browser PATH]

Needs Pillow (pip install pillow) and a Chromium-based browser (Microsoft Edge or Google Chrome) for rendering
the SVG; the browser is found automatically on Windows, macOS and Linux, or given with --browser.
"""
import argparse
import os
import shutil
import subprocess
import tempfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "src" / "PenShelf.App" / "Assets"
SVG = ASSETS / "penshelf.svg"
ICO_SIZES = [16, 24, 32, 48, 64, 128, 256]
RENDER_SIZE = 1024  # rendered once large, then scaled down for every size

BROWSERS = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
    "microsoft-edge", "google-chrome", "chromium", "chromium-browser",
]


def find_browser(explicit):
    for candidate in [explicit] if explicit else BROWSERS:
        path = candidate if os.path.isfile(candidate) else shutil.which(candidate)
        if path:
            return path
    raise SystemExit("No Edge or Chrome found; pass --browser PATH.")


def render(browser, size):
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / "icon.html"
        shot = Path(tmp) / "icon.png"
        page.write_text(
            f'<html><body style="margin:0;background:transparent">'
            f'<img src="{SVG.as_uri()}" width="{size}" height="{size}"></body></html>', encoding="utf-8")
        subprocess.run([browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                        "--default-background-color=00000000", f"--window-size={size},{size}",
                        f"--screenshot={shot}", page.as_uri()], check=True, capture_output=True, timeout=120)
        with Image.open(shot) as image:
            return image.convert("RGBA").crop((0, 0, size, size))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--browser")
    args = parser.parse_args()

    big = render(find_browser(args.browser), RENDER_SIZE)
    if big.getchannel("A").getextrema()[1] == 0:
        raise SystemExit("The browser rendered an empty image.")

    images = [big.resize((s, s), Image.LANCZOS) for s in ICO_SIZES]
    images[-1].save(ASSETS / "penshelf-256.png", optimize=True)
    images[-1].save(ASSETS / "penshelf.ico", format="ICO", sizes=[(s, s) for s in ICO_SIZES],
                    append_images=images[:-1])
    print(f"Wrote {ASSETS / 'penshelf.ico'} and {ASSETS / 'penshelf-256.png'}")


if __name__ == "__main__":
    main()
