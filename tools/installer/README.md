# AnArchSetup

Windows installer/updater for An Arch BIM Tools (Revit 2025).

**Standalone**: installs a native C# Revit add-in that creates its own
**An Arch** ribbon tab. **No pyRevit required** and nothing is installed
into pyRevit. The legacy v0.1 pyRevit extension folder is removed if found.

- DLL: `%LOCALAPPDATA%\AnArchBIMTools\addin\2025\AnArchAddin.dll`
- Manifest: `%APPDATA%\Autodesk\Revit\Addins\2025\AnArch.addin`
- Update check: GitHub Releases asset `an-arch-addin.zip`. Native DLLs are
  locked while Revit runs, so updates are staged and applied by re-running
  the installer after closing Revit; they load on the next Revit launch.

Build the add-in first (`src/AnArchAddin`, .NET 8), copy
`AnArchAddin.dll` + `AnArch.addin` into `embedded/`, then:

```bash
cd tools/installer
GOOS=windows GOARCH=amd64 CGO_ENABLED=0 go build -trimpath -ldflags='-s -w' -o AnArchSetup.exe .
```

Independent project, not affiliated with Autodesk.
