"""Check committed classic 32-bit DIB icon entries before building either WPF application."""
from pathlib import Path
import struct

root = Path(__file__).resolve().parents[1]
source = (root / "deploy/max/3AD-icon.png").read_bytes()
assert source[:8] == b"\x89PNG\r\n\x1a\n"
for project in ("RapidDraft.App", "RapidDraft.Installer"):
    assets = root / "src" / project / "Assets"
    assert (assets / "3AD.png").read_bytes() == source
    data = (assets / "3AD.ico").read_bytes()
    assert struct.unpack_from("<HHH", data) == (0, 1, 4)
    previous = 6 + 16 * 4
    for i, size in enumerate((16, 24, 32, 48)):
        w, h, colors, reserved, planes, bpp, length, offset = struct.unpack_from("<BBBBHHII", data, 6 + i * 16)
        assert (w, h, colors, reserved, planes, bpp) == (size, size, 0, 0, 1, 32)
        assert offset == previous
        assert struct.unpack_from("<IiiHHI", data, offset) == (40, size, size * 2, 1, 32, 0)
        assert length == 40 + size * size * 4 + ((size + 31) // 32) * 4 * size
        pixels = data[offset + 40:offset + 40 + size * size * 4]
        assert len(pixels) == size * size * 4
        assert min(pixels[3::4]) < max(pixels[3::4])
        previous += length
    assert previous == len(data)
print("3AD PNG identity and classic 32-bit ICO directory, bitmap and alpha data verified")
