#!/usr/bin/env python3
"""Extract emission lines from the NIST Handbook of Basic Atomic Spectroscopic Data (SRD 108).

    python3 tools/elements/extract_nist_lines.py <folder for the downloaded pages>

Downloads the "Strong Lines" page of every element the handbook lists (pages already in the folder are
not downloaded again) and writes tools/elements/nist_strong_lines.json: every line between 380 and
750 nm of the neutral (I) and singly ionised (II) atom, as listed: wavelength in air, relative
intensity, spectrum. Intensities are comparable only within one element. Rows without a number as
intensity are skipped and counted. The snapshot is committed, so the app's data can be rebuilt offline.
"""
import datetime
import html
import json
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "nist_strong_lines.json")
BASE = "https://physics.nist.gov/PhysRefData/Handbook/"
MIN_NM, MAX_NM = 380.0, 750.0

ROW = re.compile(r"<tr[^>]*>(.*?)</tr>", re.I | re.S)
CELL = re.compile(r"<td[^>]*>(.*?)</td>", re.I | re.S)
TITLE = re.compile(r"<title>Strong Lines of\s*(.*?)\s*\(\s*([A-Z][a-z]?)\s*\)", re.S)


def text(fragment):
    return html.unescape(re.sub(r"<[^>]+>", "", fragment)).replace("\xa0", " ").strip()


def fetch(url, path):
    if not os.path.exists(path):
        # curl: the site answers 403 to Python's own HTTP client.
        subprocess.run(["curl", "-sSf", "-m", "60", "-o", path, url], check=True)
        time.sleep(0.2)
    with open(path, encoding="latin-1") as f:
        return f.read()


def parse(page):
    title = TITLE.search(html.unescape(page).replace("\xa0", " "))
    if not title:
        raise ValueError("no title")
    symbol, lines, skipped = title.group(2), [], []
    for row in ROW.findall(page):
        cells = [text(c) for c in CELL.findall(row)]
        if len(cells) < 3:
            continue
        spectrum = re.fullmatch(rf"{symbol}\s+(I|II)", cells[2])
        wavelength = re.match(r"\d+\.\d+", cells[1])
        if not spectrum or not wavelength:
            continue
        nm = float(wavelength.group()) / 10
        if not MIN_NM <= nm <= MAX_NM:
            continue
        intensity = re.match(r"\d+", cells[0])
        if not intensity or int(intensity.group()) == 0:
            skipped.append(cells[:3])
            continue
        lines.append({"nm": round(nm, 3), "intensity": int(intensity.group()), "spectrum": f"{symbol} {spectrum.group(1)}"})
    return symbol, lines, skipped


def main():
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    index = fetch(BASE + "element_name.htm", os.path.join(folder, "element_name.htm"))
    names = sorted(set(re.findall(r'href="Tables/([a-z]+)table1\.htm"', index)))
    result = {}
    for name in names:
        page = fetch(f"{BASE}Tables/{name}table2.htm", os.path.join(folder, name + ".htm"))
        try:
            symbol, lines, skipped = parse(page)
        except ValueError as e:
            print(f"{name}: {e}")
            continue
        result[symbol] = lines
        print(f"{symbol}: {len(lines)}" + (f", skipped {skipped}" if skipped else ""))
    data = {"source": "J. E. Sansonetti, W. C. Martin, Handbook of Basic Atomic Spectroscopic Data, NIST SRD 108 "
                      "(J. Phys. Chem. Ref. Data 34, 1559, 2005)",
            "url": BASE, "retrieved": datetime.date.today().isoformat(), "lines": result}
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, separators=(",", ":"))
        f.write("\n")


if __name__ == "__main__":
    main()
