# -*- coding: utf-8 -*-
"""Group model warnings by description. Read-only."""
from pyrevit import revit, script

doc = revit.doc
output = script.get_output()

warnings = list(doc.GetWarnings())
groups = {}
for warning in warnings:
    text = warning.GetDescriptionText()
    entry = groups.setdefault(text, [0, 0])
    entry[0] += 1
    try:
        entry[1] += len(list(warning.GetFailingElements()))
    except Exception:
        pass

output.print_md("# An Arch - Warning report")
output.print_md("**{0}** warning(s) in **{1}** group(s).".format(
    len(warnings), len(groups)))
for text in sorted(groups, key=lambda t: -groups[t][0]):
    count, elements = groups[text]
    output.print_md("- **{0}x** ({1} element(s)) - {2}".format(
        count, elements, text.replace("|", "/")))
if not warnings:
    output.print_md("No warnings. Clean model.")
