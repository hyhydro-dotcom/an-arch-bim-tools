# AnArchSetup

Windows installer/updater for An Arch BIM Tools (Revit 2025 first target).

- Installs the bundled `AnArch.extension` (the An Arch ribbon tab) into
  `%APPDATA%\pyRevit\Extensions\AnArch.extension`.
- Checks GitHub Releases for `an-arch-extension.zip` and applies it;
  Python tools then hot-reload inside Revit without closing it
  (pyRevit tab > Reload).
- Core DLL updates are staged under `%LOCALAPPDATA%\AnArchBIMTools\updates`
  and applied when Revit is closed, because Windows locks loaded DLLs.

Build (any OS with Go):

```bash
cd tools/installer
GOOS=windows GOARCH=amd64 CGO_ENABLED=0 go build -trimpath -ldflags='-s -w' -o AnArchSetup.exe .
```

Keep `embedded/AnArch.extension` in sync with `extensions/AnArch.extension`.
Based on pyRevit (GPL-3.0); independent project, not affiliated with Autodesk.
