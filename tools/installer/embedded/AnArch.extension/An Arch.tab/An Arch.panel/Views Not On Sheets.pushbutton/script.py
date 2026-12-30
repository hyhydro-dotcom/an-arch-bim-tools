# -*- coding: utf-8 -*-
"""List views that are not placed on any sheet.

Schedules are excluded because they are placed with schedule sheet
instances, not viewports. Read-only: nothing in the model is changed.
"""
from pyrevit import revit, DB, script
from pyrevit.compat import get_elementid_value_func

get_elementid_value = get_elementid_value_func()
doc = revit.doc
output = script.get_output()

EXCLUDED_TYPES = set([
    DB.ViewType.DrawingSheet,
    DB.ViewType.ProjectBrowser,
    DB.ViewType.SystemBrowser,
    DB.ViewType.Internal,
    DB.ViewType.Undefined,
    DB.ViewType.Schedule,
    DB.ViewType.PanelSchedule,
    DB.ViewType.ColumnSchedule,
    DB.ViewType.CostReport,
    DB.ViewType.LoadsReport,
    DB.ViewType.PresureLossReport,
])

placed_view_ids = set()
for viewport in DB.FilteredElementCollector(doc).OfClass(DB.Viewport):
    placed_view_ids.add(get_elementid_value(viewport.ViewId))

missing = []
for view in DB.FilteredElementCollector(doc).OfClass(DB.View):
    if view.IsTemplate or view.ViewType in EXCLUDED_TYPES:
        continue
    if get_elementid_value(view.Id) not in placed_view_ids:
        missing.append(view)

missing.sort(key=lambda v: (str(v.ViewType), v.Name.lower()))

output.print_md("# An Arch - Views not on sheets")
output.print_md("**{0}** view(s) are not placed on any sheet.".format(len(missing)))
for view in missing:
    output.print_md("- `{0}` - {1}".format(
        view.ViewType, view.Name.replace("|", "/")))
if not missing:
    output.print_md("All views are placed. Good documentation hygiene.")
