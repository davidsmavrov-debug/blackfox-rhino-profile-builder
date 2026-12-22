import json
from pathlib import Path
root = Path(__file__).parent
for filename in ("European", "Standardized"):
    data = json.loads((root / (filename + ".json")).read_text(encoding="utf-8"))
    lines = []
    for family, catalog in data.items():
        for name, row in catalog["profiles"].items():
            rings = []
            for ring in row["rings"]:
                if ring[0] != "arcs":
                    raise ValueError(f"Unexpected geometry {family} / {name}: {ring[0]}")
                rings.append(";".join(",".join(map(str, p)) for p in ring[1]))
            lines.append("\t".join((family, catalog["standard"], name, str(row["area_mm2"]), *rings)))
    (root / "src" / (filename + ".tsv")).write_text("\n".join(lines)+"\n", encoding="utf-8")
    print(filename, len(lines))