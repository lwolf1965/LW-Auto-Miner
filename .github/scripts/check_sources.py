#!/usr/bin/env python3
"""Source rules that need no game files. Exit code 1 lists every broken rule.

Rules (from the project's own conventions):
  1. Text files are UTF-8; a BOM is allowed; a file uses one kind of line end only.
  2. No `var` in plugin or test code (.editorconfig: real types).
  3. The version is the same in Plugin.cs and Version.Build.props.
  4. LwAutoMiner.xml is well-formed XML.
  5. The README and the user manual (English and Russian) exist.
  6. Every plugin file the tests link to exists.
"""
import re
import sys
import xml.dom.minidom
from pathlib import Path

root = Path(__file__).resolve().parents[2]
problems = []
SKIP = {".git", ".vs", "bin", "obj", ".github"}


def files(*suffixes):
    for p in root.rglob("*"):
        if p.is_file() and p.suffix in suffixes and not (set(p.relative_to(root).parts) & SKIP):
            yield p


for p in files(".cs", ".md", ".csproj", ".props", ".xml", ".yml", ".sln"):
    raw = p.read_bytes()
    rel = p.relative_to(root)
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError:
        problems.append(f"{rel}: not UTF-8")
        continue
    crlf = raw.count(b"\r\n")
    lf = raw.count(b"\n") - crlf
    if crlf and lf:
        problems.append(f"{rel}: mixed line ends ({crlf} CRLF, {lf} LF)")

VAR = re.compile(r"\bvar\s+\w+\s*(=|in\b)")
for p in files(".cs"):
    for n, line in enumerate(p.read_text(encoding="utf-8-sig").splitlines(), 1):
        code = line.split("//")[0]
        if VAR.search(code):
            problems.append(f"{p.relative_to(root)}:{n}: var (write the type)")

plugin = (root / "ClientPlugin" / "Plugin.cs").read_text(encoding="utf-8-sig")
props = (root / "Version.Build.props").read_text(encoding="utf-8-sig")
a = re.search(r'Version\s*=\s*"([\d.]+)"', plugin)
b = re.search(r"<Version>([\d.]+)</Version>", props)
if not a or not b or a.group(1) != b.group(1):
    problems.append(f"version differs: Plugin.cs {a and a.group(1)} / Version.Build.props {b and b.group(1)}")

try:
    xml.dom.minidom.parse(str(root / "LwAutoMiner.xml"))
except Exception as e:  # noqa: BLE001
    problems.append(f"LwAutoMiner.xml: {e}")

for name in ("README.md", "docs/MANUAL.md", "docs/MANUAL.ru.md"):
    if not (root / name).is_file():
        problems.append(f"{name} is missing")

proj = (root / "tests" / "LwAutoMiner.Tests.csproj").read_text(encoding="utf-8-sig")
for m in re.finditer(r'Compile Include="\.\./([^"]+)"', proj):
    if not (root / m.group(1)).is_file():
        problems.append(f"tests link a missing file: {m.group(1)}")

if problems:
    print("\n".join(problems))
    sys.exit(1)
print("sources ok")
