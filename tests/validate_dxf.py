"""Independent parser check of the DXF produced by the real C# export path."""
import sys
import ezdxf

document = ezdxf.readfile(sys.argv[1])
assert document.dxfversion == "AC1024"
assert document.units == 4, f"Wrong units: {document.units}"
auditor = document.audit()
assert not auditor.errors, [(e.code, e.message) for e in auditor.errors]
for fix in auditor.fixes:
    print(f"DXF audit correction {fix.code}: {fix.message}")
    # Known netDxf metadata issue. Never accept a silent geometry correction.
    assert fix.code == 202 and "invalid owner handle of RASTERVARIABLES(" in fix.message, fix.message
assert len(auditor.fixes) <= 1, "Additional DXF corrections require review"
model = document.modelspace()
outline = next(e for e in model.query("LWPOLYLINE") if e.dxf.layer == "舞台")
assert outline.closed
assert list(outline.get_points("xy")) == [(0, 0), (12000, 0), (12000, 5000), (0, 5000)]
hidden = next(e for e in model.query("LWPOLYLINE") if e.dxf.layer == "隐线")
assert hidden.dxf.linetype.lower() == "dashed"
labels = {e.dxf.text for e in model.query("TEXT")}
assert {"12000 mm", "舞台 12 米"} <= labels, labels
assert len(model.query("SOLID")) > 0
assert len(model.query("LINE")) > 0
print(f"DXF parsed, audited, and geometry verified; audit fixes: {len(auditor.fixes)}")
