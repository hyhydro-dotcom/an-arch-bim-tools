# An Arch BIM Tools

**An Arch BIM Tools** is a personalized fork of [pyRevit](https://github.com/pyrevitlabs/pyRevit), tailored for architectural documentation in Autodesk Revit and coordination with structural, MEP and interior disciplines.

- Brand: **An Arch BIM Tools**
- Ribbon tab: **An Arch**
- First target: **Autodesk Revit 2025**
- Upstream: pyrevitlabs/pyRevit, branch `develop`
- Working branch: `anarch/main` (keep `develop` clean for upstream sync)

## Licence and attribution

This project is based on pyRevit, copyright (c) 2014-2026 Ehsan Iran-Nejad (pyrevitlabs.io), and is free software distributed under the **GNU General Public License v3.0**. See `LICENSE.txt`. Modified versions that are distributed must provide the corresponding source code under the same licence, keep the original copyright and licence notices, and state that changes were made.

An Arch BIM Tools is an independent project. It is not affiliated with or endorsed by Autodesk. Autodesk and Revit are trademarks of Autodesk, Inc.

## Rebrand strategy

1. **Display brand first** - product name, logo and icons, ribbon tab, installer name, README and Vietnamese UI text.
2. **Technical identifiers later, in tested steps** - assembly/DLL names, namespaces, `%AppData%` config folder, CLI name, registry keys, add-in GUID and update channel. This layer decides whether An Arch BIM Tools can install side by side with stock pyRevit.
3. **Keep licence and attribution untouched** - `LICENSE.txt`, upstream copyright notices and "Based on pyRevit" credit.

A blanket find-and-replace of `pyrevit` is explicitly avoided: the string appears in roughly 2,100 files, including build scripts, namespaces and config paths.

## Personalization roadmap (architecture first)

- Check views not placed on sheets, and empty sheets
- Model warning report
- Rename views/sheets to Vietnamese office conventions
- Missing-parameter checks for doors, windows and rooms
- Batch PDF/DWG export by sheet set with file naming rules
- Grid/level deviation report against linked structural and MEP models (report only; other disciplines' documentation is not produced here)

## Build note

Building requires Windows: .NET 10 SDK, MSBuild, Go, Inno Setup 6 and WiX v3. Core build: `cd build && dotnet run -c Release -- ci`. Final build and Revit 2025 testing run on Windows (local PC or GitHub Actions).

## Display-brand status (2026-12-26)

- Done: README rebranded to An Arch BIM Tools with `docs/static/AnArchBanner.svg` and `docs/static/AnArchLogo.svg`; badges point at this fork; upstream credit and GPL-3.0 notice kept.
- Done: new built-in `extensions/AnArch.extension` providing the **An Arch** ribbon tab with an About button. Not yet tested inside Revit 2025.
- Deferred to the tested technical-identifier step: renaming the shared `pyRevit.tab` folders (Core, Tools, Tags and Templates extensions all contribute panels to that one tab), the loader tab prefix in `RibbonScanner.cs`, installer/product names and PNG icons. Renaming folders is a delete-plus-add change and must be verified with a Windows build and a Revit 2025 load/reload test before release.
