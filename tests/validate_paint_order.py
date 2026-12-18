"""Inspect the real 100 mm test scene from both export paths with an independent rasterizer."""
from pathlib import Path
import sys
import pymupdf

for suffix in ("svg", "pdf"):
    with pymupdf.open(Path(sys.argv[1]) / ("paint." + suffix)) as document:
        page = document[0]
        pix = page.get_pixmap(matrix=pymupdf.Matrix(3, 3), colorspace=pymupdf.csGRAY, alpha=False)
        scale = pix.width / (100 if suffix == "svg" else 210)

        def pixel(x, y):
            return pix.pixel(round(pix.width / 2 + (x - 50) * scale),
                             round(pix.height / 2 - (y - 50) * scale))[0]

        assert 70 < pixel(25, 30) < 190, (suffix, "solid", pixel(25, 30))
        assert pixel(50, 55) > 235, (suffix, "hole", pixel(50, 55))
        assert pixel(25, 50) < 65, (suffix, "line", pixel(25, 50))
        assert min(pixel(x/4, y/4) for x in range(120, 280) for y in range(260, 340)) < 65, (suffix, "text")
        print(suffix, "solid, hole, foreground line and text pixels verified")
