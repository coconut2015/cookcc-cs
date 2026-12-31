"""Draws results.svg from the tables in README.md.  Run it after a change of the tables: python chart.py"""
import re
from pathlib import Path

FOLDER = Path (__file__).parent

# the name in the tables, the name in the chart, and whether it is cookcc-cs
TOOLS = [
    ("Handwritten", "Handwritten", False),
    ("Parlot", "Parlot", False),
    ("CookCCEcs", 'cookcc-cs, "ecs"', True),
    ("CookCC", 'cookcc-cs, "compressed"', True),
    ("GplexGppg", "GPLEX and GPPG", False),
    ("Antlr", "ANTLR", False),
]

# the title of the panel, how the text before its table starts, and the heading of the times
PANELS = [
    ("One JSON text of about 100,000 chars", "**JSON:**", "One text of about 100,000 chars, ms"),
    ("The first JSON parse in a new process", "**The first parse**", "JSON, ms"),
]

WIDTH = 830
NAMES = 190     # the width of the names on the left
PANEL = 310     # the width of a panel, with the times after the bars
BAR = 200       # the length of the longest bar
TOP = 88
ROW = 30
THICK = 18

STYLE = """
    .surface { fill: #ffffff; }
    text { font: 13px -apple-system, "Segoe UI", Helvetica, Arial, sans-serif; fill: #191919; }
    .title { font-size: 16px; font-weight: 600; }
    .panel { font-weight: 600; }
    .note { font-size: 12px; fill: #666666; }
    .other { fill: #8c8c8c; }
    .ours { fill: #257de0; }
    .base { stroke: #b5b5b5; }
    @media (prefers-color-scheme: dark) {
      .surface { fill: #191919; }
      text { fill: #efefef; }
      .note { fill: #9c9c9c; }
      .other { fill: #7d7d7d; }
      .ours { fill: #338ced; }
      .base { stroke: #5a5a5a; }
    }
"""


def read_times (lines, start, heading):
    """Returns the times of each tool under a heading of the first table after the line that begins with start."""
    begin = [n for n, line in enumerate (lines) if line.startswith (start)]
    if len (begin) != 1:
        raise ValueError (f"README.md needs one line that begins with {start}")
    rows = []
    for line in lines[begin[0]:]:
        if line.startswith ("|"):
            rows.append ([cell.strip () for cell in line.split ("|")[1:-1]])
        elif rows:
            break
    if not rows or rows[0].count (heading) != 1:
        raise ValueError (f"the table after {start} needs one column {heading}")
    column = rows[0].index (heading)
    times = {}
    for tool in [tool for tool, _, _ in TOOLS] + ["Csly"]:
        found = [row for row in rows if row[0] == tool]
        if len (found) != 1 or len (found[0]) != len (rows[0]):
            raise ValueError (f"the table after {start} needs one whole row {tool}")
        times[tool] = found[0][column]
        if not re.fullmatch (r"\d+(\.\d+)?( - \d+(\.\d+)?)?", times[tool]):
            raise ValueError (f"not a time in the table after {start}, row {tool}: {times[tool]}")
    return times


def middle (time):
    """Returns the middle of a time such as "0.85 - 0.87", or the time itself if it is one number."""
    numbers = [float (number) for number in time.split (" - ")]
    return sum (numbers) / len (numbers)


def escape (text):
    return text.replace ("&", "&amp;").replace ("<", "&lt;").replace ('"', "&quot;")


def draw ():
    lines = (FOLDER / "README.md").read_text (encoding = "utf-8").splitlines ()
    tables = [read_times (lines, start, heading) for _, start, heading in PANELS]
    bottom = TOP + ROW * len (TOOLS)
    height = bottom + 60
    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {WIDTH} {height}" width="{WIDTH}" height="{height}" role="img"'
        ' aria-labelledby="title">',
        "  <title id=\"title\">Times to parse JSON in ms, from the tables in README.md</title>",
        f"  <style>{STYLE}  </style>",
        f'  <rect class="surface" width="{WIDTH}" height="{height}" rx="6"/>',
        '  <text class="title" x="16" y="30">Time to parse JSON, in ms (less is better)</text>',
    ]
    for row, (_, name, _) in enumerate (TOOLS):
        y = TOP + ROW * row + ROW / 2 + 4.5
        out.append (f'  <text x="{NAMES - 10}" y="{y:g}" text-anchor="end">{escape (name)}</text>')
    for number, ((title, _, _), times) in enumerate (zip (PANELS, tables)):
        x = NAMES + number * (PANEL + 10)
        longest = max (middle (times[key]) for key, _, _ in TOOLS)
        out.append (f'  <text class="panel" x="{x}" y="{TOP - 16}">{escape (title)}</text>')
        for row, (key, _, ours) in enumerate (TOOLS):
            y = TOP + ROW * row + (ROW - THICK) / 2
            length = BAR * middle (times[key]) / longest
            r = min (4, length)
            out.append (
                f'  <path class="{"ours" if ours else "other"}" d="M{x} {y:g}h{length - r:.1f}a{r:g} {r:g} 0 0 1 {r:g} {r:g}'
                f'v{THICK - 2 * r:g}a{r:g} {r:g} 0 0 1 -{r:g} {r:g}h-{length - r:.1f}z"/>')
            out.append (f'  <text x="{x + length + 8:.1f}" y="{y + THICK / 2 + 4.5:g}">{times[key]}</text>')
        out.append (f'  <path class="base" d="M{x} {TOP}V{bottom}"/>')
    out.append (
        f'  <text class="note" x="16" y="{bottom + 26}">The lowest and the highest result of three runs; a bar ends in the middle.'
        " Each panel has its own scale.</text>")
    out.append (
        f'  <text class="note" x="16" y="{bottom + 44}">csly is left out, since it takes much longer: {tables[0]["Csly"]} ms for the large text,'
        f' and {tables[1]["Csly"]} ms for the first parse.</text>')
    out.append ("</svg>")
    (FOLDER / "results.svg").write_text ("\n".join (out) + "\n", encoding = "utf-8", newline = "\n")


draw ()
