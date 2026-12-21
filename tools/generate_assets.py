"""Regenerate derived indexes from reviewed manifest entries and provenance records."""
import csv
import json
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def generate(root=ROOT):
    def update(name):
        path = root / "data" / (name + ".v0.1.json")
        return path, json.loads(path.read_text("utf-8-sig"))

    manifest_path, manifest = update("asset_manifest")
    catalog_path, catalog = update("screen_catalog")
    audit_path, audit = update("asset_path_map")
    entries = manifest["assets"]
    included = [e for e in entries if e["included"]]
    matching = sum(e["matchingTemplate"] for e in included)
    full = sum(e["role"] == "full_screen_reference" for e in included)
    missing = len(entries) - len(included)
    manifest["counts"] = dict(Counter(e["status"] for e in entries))
    manifest["inventoryCounts"] = dict(includedImages=len(included), matchingTemplates=matching,
                                       fullScreenReferences=full, unavailableImages=missing)
    origins = Counter(m["origin"] for m in audit["mappings"])
    audit["summary"] = dict(originalIncluded=origins["existing"], newPhotos=origins["photo"],
                            totalIncluded=len(included), matchingTemplates=matching,
                            fullScreenReferences=full, unavailable=missing)
    fields = "path templateId displayName status included mode screenId role matchingTemplate priority sizeBytes sha256 note".split()
    catalog["screenElements"] = [{k: v for k, v in e.items() if k not in
                                  ("included", "sizeBytes", "sha256", "width", "height", "originalPath")} for e in entries]
    for path, value in [(manifest_path, manifest), (catalog_path, catalog), (audit_path, audit)]:
        path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    with (root / "data/asset_overview.v0.1.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fields, extrasaction="ignore", lineterminator="\n")
        writer.writeheader()
        writer.writerows(entries)


if __name__ == "__main__":
    generate()
