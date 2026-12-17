#!/usr/bin/env python3
"""Parse a ServiceNow "Knowledge List" PDF export into structured KB records.

The export is a single wide table. The last column ("Article body") is a tall cell
that wraps and continues across pages until the next KB row starts, while the other
columns are only filled on the row's first line. Plain text extraction therefore
interleaves the article body with unrelated metadata, which is the "confusion"
this parser removes: it uses the PDF word coordinates (x for the column, y for the
line) to attribute every word to the correct column and to the correct KB.

Usage:
    python parse_kb_pdf.py <input.pdf> <output.json> <output.csv>

Requires: pip install pymupdf
"""

import sys
import json
import csv
import re

import pymupdf

# Column boundaries by x0 (left edge of the word). Derived from the report layout;
# adjust only if the report template changes.
COLUMNS = [
    ("number", 0.0, 92.0),
    ("version", 92.0, 160.0),
    ("short", 160.0, 230.0),
    ("author", 230.0, 300.0),
    ("category", 300.0, 372.0),
    ("workflow", 372.0, 442.0),
    ("updated", 442.0, 510.0),
    ("article", 510.0, 2000.0),
]

PAGE_TOP = 45.0        # ignore the page header ("Knowledge List / Page N")
PAGE_BOTTOM = 745.0    # ignore the page footer ("Run By ...")
HEADER_BAND = 12.0     # height below the "Number" header cell to ignore
LINE_TOL = 6.0         # y tolerance for grouping words into a visual line
PARAGRAPH_GAP = 20.0   # y gap that starts a new paragraph (normal leading is ~12, list ~17.6)


def col_of(x0):
    for name, lo, hi in COLUMNS:
        if lo <= x0 < hi:
            return name
    return None


def collect_words(doc):
    rows = []
    for pno, page in enumerate(doc):
        words = page.get_text("words")
        header_y = None
        for w in words:
            if w[4] == "Number" and w[0] < 92.0:
                header_y = w[1]
                break
        for w in words:
            x0, y0, text = w[0], w[1], w[4]
            if y0 < PAGE_TOP or y0 > PAGE_BOTTOM:
                continue
            if header_y is not None and y0 <= header_y + HEADER_BAND:
                continue  # repeated table header (and the report title block on page 1)
            col = col_of(x0)
            if col is not None:
                rows.append({"page": pno, "y": y0, "x0": x0, "text": text, "col": col})
    return rows


def key(row):
    return (row["page"], row["y"])


def visual_lines(words):
    """Group words into visual lines, recording the vertical gap before each line."""
    if not words:
        return []
    words = sorted(words, key=lambda r: (r["page"], r["y"], r["x0"]))
    lines, line_words = [], []
    cur_page, cur_y, prev_y = words[0]["page"], words[0]["y"], words[0]["y"]
    gap = 0.0
    for r in words:
        if r["page"] != cur_page:
            lines.append((" ".join(line_words), 0.0))
            line_words = []
            cur_page, cur_y, gap = r["page"], r["y"], 0.0
        elif abs(r["y"] - cur_y) > LINE_TOL:
            gap = r["y"] - prev_y
            lines.append((" ".join(line_words), gap))
            line_words = []
            cur_y = r["y"]
        line_words.append(r["text"])
        prev_y = r["y"]
    if line_words:
        lines.append((" ".join(line_words), gap))
    return lines


def lines_text(words):
    """Reflow visual lines into paragraphs.

    The export renders the article body in a narrow column, so a single sentence is
    split across many short visual lines. We merge those lines back into paragraphs
    (blank line between paragraphs) and keep hyphenated words intact when a line ends
    with a hyphen, which is how the source wraps compound words.
    """
    paragraphs, current = [], ""
    for text, gap in visual_lines(words):
        text = text.strip()
        if not text:
            continue
        if not current:
            current = text
        elif gap > PARAGRAPH_GAP:
            paragraphs.append(current)
            current = text
        elif current.endswith("-"):
            current += text
        else:
            current += " " + text
    if current:
        paragraphs.append(current)
    return "\n\n".join(paragraphs)


def parse(src):
    doc = pymupdf.open(src)
    rows = collect_words(doc)
    starts = [r for r in rows if r["col"] == "number" and re.fullmatch(r"KB\d+", r["text"])]
    starts.sort(key=key)

    records = []
    for i, start in enumerate(starts):
        lo = key(start)
        hi = key(starts[i + 1]) if i + 1 < len(starts) else (10**9, 10**9)
        seg = [r for r in rows if lo <= key(r) < hi]

        def field(name):
            return lines_text([r for r in seg if r["col"] == name]).replace("\n", " ").strip()

        records.append({
            "number": start["text"],
            "version": field("version"),
            "shortDescription": field("short"),
            "author": field("author"),
            "category": field("category"),
            "workflow": field("workflow"),
            "updated": field("updated"),
            "articleBody": lines_text([r for r in seg if r["col"] == "article"]),
        })
    return records


def main():
    if len(sys.argv) != 4:
        print(__doc__)
        sys.exit(2)
    src, out_json, out_csv = sys.argv[1:4]
    records = parse(src)

    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(records, f, ensure_ascii=False, indent=2)

    fields = ["number", "version", "shortDescription", "author", "category", "workflow", "updated", "articleBody"]
    with open(out_csv, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        w.writerows(records)

    print(f"Parsed {len(records)} KB records -> {out_json}, {out_csv}")


if __name__ == "__main__":
    main()
