"""Static regression checks for the five-language HUB catalog and generated manuals."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
def read(name):
    return (root / name).read_text(encoding="utf-8-sig")

source = read("MainWindow.xaml.cs")
blocks = {}
pattern = r'add\("([^"]+)","([^"]+)",\s*"""\n([\s\S]*?)\n\s*"""\);'
for filename in ("ManualLocalesContent.cs", "ManualLocalesControls.cs", "ManualLocalesSteps.cs"):
    for match in re.finditer(pattern, read(filename)):
        group, product, content = match.groups()
        key = (group, product)
        if key in blocks:
            raise SystemExit(f"Duplicate translation block: {key}")
        rows = content.strip().splitlines()
        for row in rows:
            cols = row.split("|")
            if len(cols) != 3 or not all(c.strip() for c in cols):
                raise SystemExit(f"Incomplete ES/FR/DE translation: {key}")
        blocks[key] = len(rows)

expected = {}
for group, marker in (
    ("body", "ProductManuals=new"),
    ("controls", "ProductControlReference=new"),
    ("recipe", "ProductRecipes=new"),
    ("steps", "ProductTutorialSteps=new"),
):
    start = source.index(marker)
    end = source.index("\n };", start)
    for line in source[start:end].splitlines():
        product = re.match(r'\s*\["([^"]+)"\]', line)
        if not product:
            continue
        arrays = re.findall(r'new string\[\]\{((?:"(?:\\.|[^"\\])*"\s*,?\s*)+)\}', line)
        counts = [len(re.findall(r'"(?:\\.|[^"\\])*"', a)) for a in arrays]
        if not counts:
            raise SystemExit(f"Unable to read manual source: {group}/{product[1]}")
        if group in ("body", "steps") and (len(counts) != 2 or counts[0] != counts[1]):
            raise SystemExit(f"EN/IT source length mismatch: {group}/{product[1]}")
        if group == "controls" and any(n != 3 for n in counts):
            raise SystemExit(f"Control reference source mismatch: {product[1]}")
        expected[group, product[1]] = len(counts) if group == "controls" else 1 if group == "recipe" else counts[0]

if blocks != expected:
    diff = [(k, expected.get(k), blocks.get(k)) for k in sorted(expected.keys() | blocks.keys()) if expected.get(k) != blocks.get(k)]
    raise SystemExit(f"Manual localization mismatch: {diff}")

def five(values, label):
    if not isinstance(values, list) or len(values) != 5 or not all(isinstance(s, str) and s.strip() for s in values):
        raise SystemExit(f"Missing locale in {label}")

feed = json.loads(read("evolution-content.json"))
for news in feed["news"]:
    five(news["title"], news["id"])
    five(news["text"], news["id"])
for note in feed["releaseNotes"]:
    if note.get("build") or note["id"].startswith(("modular-", "hub-090-test")):
        raise SystemExit(f"Development-only or generic release note: {note['id']}")
    five(note["title"], note["id"])
    for section in note["sections"]:
        for row in section["lines"]:
            five(row, note["id"])
for product, locales in feed["manuals"].items():
    if set(locales) != {"en", "it", "es", "fr", "de"}:
        raise SystemExit(f"Incomplete remote manual: {product}")
    for locale, manual in locales.items():
        if not manual["install"].strip() or len(manual["body"]) != 4 or not all(s.strip() for s in manual["body"]):
            raise SystemExit(f"Incomplete manual section: {product}/{locale}")

# Localized Analyzer call sites must supply the five strings. Raw telemetry
# identifiers deliberately remain stable and language-neutral for diagnostics.
literal = r'"(?:\\.|[^"\\])*"'
old_call = re.compile(r'\bL\(\s*' + literal + r'\s*,\s*' + literal + r'\s*\)')
for filename in ("tools/PerformanceAnalyzer/Program.cs", "tools/PerformanceAnalyzer/GraphicsOptimizer.cs"):
    if old_call.search(read(filename)):
        raise SystemExit(f"Two-language Analyzer call remains: {filename}")

print(f"Verified {len(blocks)} manual blocks / {sum(blocks.values())} rows and five-language release content.")
