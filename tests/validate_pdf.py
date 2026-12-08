"""Check that the PDF contains visible strokes, not just a valid header."""
import sys
import pymupdf
with pymupdf.open(sys.argv[1]) as doc:
    page = doc[0]
    assert 1100 < page.rect.width < 1250
    assert 800 < page.rect.height < 900
    paths = page.get_drawings()
    assert any(p.get("width", 0) and p["width"] >= 0.45 for p in paths), paths
    pix = page.get_pixmap(matrix=pymupdf.Matrix(1, 1), colorspace=pymupdf.csGRAY, alpha=False)
    assert sum(v < 180 for v in pix.samples) > 500, "No visible outline in rasterized PDF"
print("A3 PDF vector strokes and raster visibility verified (including white source layer in monochrome mode)")

from pathlib import Path
with pymupdf.open(Path(sys.argv[1]).with_name("two-frames.pdf")) as doc:
    assert len(doc) == 2, len(doc)
    for page in doc:
        assert page.get_drawings(), "Empty frame page"
print("Multi-frame PDF page count verified")
