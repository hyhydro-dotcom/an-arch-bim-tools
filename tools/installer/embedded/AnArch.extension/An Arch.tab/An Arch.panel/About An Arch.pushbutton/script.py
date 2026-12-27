# -*- coding: utf-8 -*-
"""About An Arch BIM Tools."""
from pyrevit import forms

try:
    revit_version = __revit__.Application.VersionNumber
except Exception:
    revit_version = "unknown"

forms.alert(
    "An Arch BIM Tools\n\n"
    "Architectural documentation and BIM coordination "
    "for Autodesk Revit.\n"
    "Revit version: {0}\n\n"
    "Based on pyRevit, distributed under GPL-3.0.\n"
    "See AN-ARCH.md in the repository for the roadmap.".format(revit_version),
    title="An Arch BIM Tools",
)
