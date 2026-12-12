"""Verify the official offline HUB favicon in first-party HTML.
Without arguments, inspect tracked HTML, except the immutable old 2.0.0 delivery.
Explicit paths can be checked or normalized with --fix before packaging.
"""
import argparse, base64, re, subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
ICO=(ROOT/"Assets/hub.ico").read_bytes()
assert ICO[:4]==b"\x00\x00\x01\x00"
DATA="data:image/x-icon;base64,"+base64.b64encode(ICO).decode("ascii")
TAG='<link rel="icon" type="image/x-icon" href="'+DATA+'">'
HEAD=re.compile(r"<head\b[^>]*>",re.I)
ICON=re.compile(r"""<link\b(?=[^>]*\brel\s*=\s*(?:"[^"]*\bicon\b[^"]*"|'[^']*\bicon\b[^']*'|icon\b))[^>]*>""",re.I)
def normalize(html):
    clean=ICON.sub("",html)
    if HEAD.search(clean):
        return HEAD.sub(lambda m:m.group()+TAG,clean,count=1)
    # Insert into an existing implicit HTML5 head.
    start=re.search(r"<html\b[^>]*>",clean,re.I)
    if not start:
        raise ValueError("Missing HTML root")
    return clean[:start.end()]+TAG+clean[start.end():]
def valid(html):
    links=ICON.findall(html)
    if len(links)!=1:
        return False
    # HTML5 permits an omitted head tag when metadata comes first.
    # Require the icon in the metadata before visible content, not the body.
    match=ICON.search(html)
    visible=re.search(r"<(?:body|main|header|h[1-6]|section|div|p)\b",html,re.I)
    end_head=re.search(r"</head\s*>",html,re.I)
    if (visible and match.start()>visible.start()) or (end_head and match.start()>end_head.start()):
        return False
    return DATA in links[0] and links[0].count(DATA)==1
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--fix",action="store_true")
    parser.add_argument("paths",nargs="*",type=Path)
    args=parser.parse_args()
    if args.fix and not args.paths:
        parser.error("--fix requires explicitly selected editable HTML paths")
    paths=args.paths or [ROOT/p for p in subprocess.check_output(["git","ls-files","-z"],cwd=ROOT).decode().split("\0") if p.lower().endswith((".html",".htm")) and p!="delivery/meter-x-2.0.0/Manual.html"]
    for path in paths:
        if path.is_symlink() or not path.is_file():
            raise ValueError("Not a regular HTML file: "+str(path))
        html=path.read_text(encoding="utf-8-sig")
        if args.fix:
            if "delivery" in path.resolve().relative_to(ROOT).parts:
                raise ValueError("Do not modify historical delivery files")
            after=normalize(html)
            if html!=after:path.write_text(after,encoding="utf-8")
            html=after
        if not valid(html):raise ValueError("Missing or incorrect official favicon: "+str(path))
        print("PASS",path)
    sample="<html><head><link rel='shortcut icon' href='old.ico'></head><body>Test</body></html>"
    fixed=normalize(sample)
    assert valid(fixed) and normalize(fixed)==fixed and "old.ico" not in fixed and "<body>Test</body>" in fixed
    implicit=normalize('<!doctype html><html lang="en"><meta charset="utf-8"><title>Guide</title><h1>Guide</h1></html>')
    assert valid(implicit) and normalize(implicit)==implicit
if __name__=="__main__":main()
