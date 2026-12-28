# AnArchAddin - standalone An Arch tab for Revit 2025

Native C# Revit add-in. Creates its own **An Arch** ribbon tab.
**No pyRevit required** - independent of pyRevit at runtime.

Buttons: About, Views Not On Sheets, Warning Report (all read-only).

## Build

```bash
cd src/AnArchAddin
dotnet build -c Release
```

Targets `net8.0-windows` (Revit 2025) and references the Revit 2025 API
through the Nice3point NuGet packages. `EnableWindowsTargeting` allows
building on Linux/CI; the DLL only runs inside Revit on Windows.

## Install

`AnArchSetup.exe` installs `AnArchAddin.dll` to
`%LOCALAPPDATA%\AnArchBIMTools\addin\2025\` and writes `AnArch.addin` to
`%APPDATA%\Autodesk\Revit\Addins\2025\` with the DLL path filled in.

Native DLLs are locked while Revit runs, so updates are staged by the
installer and applied on the next Revit launch.
