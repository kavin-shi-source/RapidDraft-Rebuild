"""Validate the actual packaged Max macro, icon bitmaps and Windows binaries."""
from pathlib import Path
import struct
import sys

root = Path(sys.argv[1])
payload = root / "payload"
assert (root / "RapidDraft.Installer.exe").is_file()
assert (payload / "Scripts/RapidDraft/RapidDraft.App.exe").is_file()
assert (payload / "Scripts/RapidDraft/RapidDraft.Main.ms").is_file()
macro = (payload / "UserMacros/RapidDraft-RapidDraft.mcr").read_text(encoding="utf-8-sig")
assert "kavin_shi‘s 施工图绘制系统" in macro
assert 'icon:#("Kavin3AD", 1)' in macro
assert "on execute do" in macro and "getDir #maxRoot" in macro
main = (payload / "Scripts/RapidDraft/RapidDraft.Main.ms").read_text(encoding="utf-8-sig")
assert "getSourceFileName()" in main
assert "if not doesFileExist exePath" in main
assert "3AD-startup.log" in main
for size, height in ((16, 15), (24, 24)):
    for variant, bpp in (("i", 24), ("a", 8)):
        bmp = (payload / f"UserIcons/Kavin3AD_{size}{variant}.bmp").read_bytes()
        assert bmp[:2] == b"BM"
        assert struct.unpack_from("<ii", bmp, 18) == (size, height)
        assert struct.unpack_from("<H", bmp, 28)[0] == bpp
        if variant == "a":
            offset = struct.unpack_from("<I", bmp, 10)[0]
            assert min(bmp[offset:]) < max(bmp[offset:]), "Alpha mask lacks variation"
print("Installer payload and Max icon dimensions verified")
