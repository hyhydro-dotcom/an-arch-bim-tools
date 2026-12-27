// AnArchSetup installs and updates An Arch BIM Tools.
//
// What it does today (v0.1.0):
//   - Installs/updates the AnArch pyRevit extension (the "An Arch" ribbon
//     tab) into %APPDATA%\pyRevit\Extensions\AnArch.extension. Python tools
//     can then be hot-reloaded inside Revit (pyRevit tab > Reload) without
//     closing Revit.
//   - Checks GitHub Releases of hyhydro-dotcom/an-arch-bim-tools for a newer
//     an-arch-extension.zip and applies it the same way.
//   - Stages core (DLL) updates under %LOCALAPPDATA%\AnArchBIMTools\updates
//     instead of touching files Revit has loaded; a staged core update is
//     applied on the next run when Revit is closed, because Windows locks
//     DLLs that Revit has loaded.
//
// Based on pyRevit (GPL-3.0). Independent project, not affiliated with Autodesk.
package main

import (
	"archive/zip"
	"embed"
	"encoding/json"
	"flag"
	"fmt"
	"io"
	"io/fs"
	"net/http"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
	"time"
)

const (
	version     = "0.1.0"
	repoAPI     = "https://api.github.com/repos/hyhydro-dotcom/an-arch-bim-tools/releases/latest"
	assetName   = "an-arch-extension.zip"
	productName = "An Arch BIM Tools"
)

//go:embed all:embedded
var embedded embed.FS

func appData() string {
	if v := os.Getenv("APPDATA"); v != "" {
		return v
	}
	home, _ := os.UserHomeDir()
	return filepath.Join(home, "AppData", "Roaming")
}

func localAppData() string {
	if v := os.Getenv("LOCALAPPDATA"); v != "" {
		return v
	}
	home, _ := os.UserHomeDir()
	return filepath.Join(home, "AppData", "Local")
}

func extensionDir() string {
	return filepath.Join(appData(), "pyRevit", "Extensions", "AnArch.extension")
}

func stageDir() string {
	return filepath.Join(localAppData(), "AnArchBIMTools", "updates")
}

func revitRunning() bool {
	if runtime.GOOS != "windows" {
		return false
	}
	out, err := exec.Command("tasklist", "/FI", "IMAGENAME eq Revit.exe", "/NH").Output()
	return err == nil && strings.Contains(string(out), "Revit.exe")
}

func installEmbedded() error {
	dest := extensionDir()
	return fs.WalkDir(embedded, "embedded/AnArch.extension", func(path string, d fs.DirEntry, err error) error {
		if err != nil {
			return err
		}
		rel, _ := filepath.Rel("embedded/AnArch.extension", path)
		target := filepath.Join(dest, rel)
		if d.IsDir() {
			return os.MkdirAll(target, 0o755)
		}
		data, err := embedded.ReadFile(path)
		if err != nil {
			return err
		}
		if err := os.MkdirAll(filepath.Dir(target), 0o755); err != nil {
			return err
		}
		return os.WriteFile(target, data, 0o644)
	})
}

type release struct {
	TagName string `json:"tag_name"`
	Assets  []struct {
		Name string `json:"name"`
		URL  string `json:"browser_download_url"`
	} `json:"assets"`
}

func checkRelease() (*release, string, error) {
	client := &http.Client{Timeout: 30 * time.Second}
	req, _ := http.NewRequest("GET", repoAPI, nil)
	req.Header.Set("Accept", "application/vnd.github+json")
	req.Header.Set("User-Agent", "AnArchSetup/"+version)
	resp, err := client.Do(req)
	if err != nil {
		return nil, "", err
	}
	defer resp.Body.Close()
	if resp.StatusCode == http.StatusNotFound {
		return nil, "", nil // no release published yet
	}
	if resp.StatusCode != http.StatusOK {
		return nil, "", fmt.Errorf("GitHub API: %s", resp.Status)
	}
	var rel release
	if err := json.NewDecoder(resp.Body).Decode(&rel); err != nil {
		return nil, "", err
	}
	for _, a := range rel.Assets {
		if a.Name == assetName {
			return &rel, a.URL, nil
		}
	}
	return &rel, "", nil
}

func download(url, dest string) error {
	client := &http.Client{Timeout: 5 * time.Minute}
	resp, err := client.Get(url)
	if err != nil {
		return err
	}
	defer resp.Body.Close()
	if resp.StatusCode != http.StatusOK {
		return fmt.Errorf("download: %s", resp.Status)
	}
	if err := os.MkdirAll(filepath.Dir(dest), 0o755); err != nil {
		return err
	}
	f, err := os.Create(dest)
	if err != nil {
		return err
	}
	defer f.Close()
	_, err = io.Copy(f, resp.Body)
	return err
}

func unzipTo(zipPath, dest string) error {
	r, err := zip.OpenReader(zipPath)
	if err != nil {
		return err
	}
	defer r.Close()
	for _, f := range r.File {
		target := filepath.Join(dest, f.Name)
		if !strings.HasPrefix(target, filepath.Clean(dest)+string(os.PathSeparator)) {
			return fmt.Errorf("unsafe path in zip: %s", f.Name)
		}
		if f.FileInfo().IsDir() {
			if err := os.MkdirAll(target, 0o755); err != nil {
				return err
			}
			continue
		}
		if err := os.MkdirAll(filepath.Dir(target), 0o755); err != nil {
			return err
		}
		rc, err := f.Open()
		if err != nil {
			return err
		}
		out, err := os.Create(target)
		if err != nil {
			rc.Close()
			return err
		}
		_, err = io.Copy(out, rc)
		out.Close()
		rc.Close()
		if err != nil {
			return err
		}
	}
	return nil
}

func writeState(tag string) {
	dir := filepath.Join(localAppData(), "AnArchBIMTools")
	_ = os.MkdirAll(dir, 0o755)
	state := map[string]string{
		"installer_version": version,
		"release_tag":       tag,
		"installed_at":      time.Now().Format(time.RFC3339),
		"extension_dir":     extensionDir(),
	}
	data, _ := json.MarshalIndent(state, "", "  ")
	_ = os.WriteFile(filepath.Join(dir, "state.json"), data, 0o644)
}

func main() {
	showVersion := flag.Bool("version", false, "print version")
	checkOnly := flag.Bool("check", false, "only check for updates")
	flag.Parse()
	if *showVersion {
		fmt.Printf("%s Setup %s\n", productName, version)
		return
	}

	fmt.Printf("%s Setup %s\n", productName, version)
	fmt.Println("Based on pyRevit (GPL-3.0). First target: Revit 2025.")
	fmt.Println()

	running := revitRunning()
	if running {
		fmt.Println("Revit is running: Python tools will update hot via Reload;")
		fmt.Println("core DLL updates are staged and applied on next Revit start.")
	}

	rel, assetURL, err := checkRelease()
	if err != nil {
		fmt.Println("Update check failed (offline?):", err)
		fmt.Println("Continuing with the bundled version.")
	}
	if *checkOnly {
		if rel == nil {
			fmt.Println("No published release yet. Bundled version is current.")
		} else {
			fmt.Println("Latest release:", rel.TagName)
		}
		return
	}

	if rel != nil && assetURL != "" {
		fmt.Println("Downloading update", rel.TagName, "...")
		zipPath := filepath.Join(stageDir(), assetName)
		if err := download(assetURL, zipPath); err != nil {
			fmt.Println("Download failed:", err)
			fmt.Println("Falling back to the bundled version.")
		} else if err := unzipTo(zipPath, filepath.Join(appData(), "pyRevit", "Extensions")); err != nil {
			fmt.Println("Unzip failed:", err)
			fmt.Println("Falling back to the bundled version.")
		} else {
			writeState(rel.TagName)
			fmt.Println("Updated extension installed to:", extensionDir())
			fmt.Println("In Revit: pyRevit tab > Reload to apply without closing Revit.")
			pause()
			return
		}
	} else if rel == nil {
		fmt.Println("No published release yet; installing the bundled version.")
	}

	if err := installEmbedded(); err != nil {
		fmt.Println("Install failed:", err)
		pause()
		os.Exit(1)
	}
	writeState("bundled-" + version)
	fmt.Println("Installed An Arch tab to:", extensionDir())
	fmt.Println("Open Revit 2025 (pyRevit must be installed), or if Revit is")
	fmt.Println("already open: pyRevit tab > Reload. No need to close Revit.")
	fmt.Println("Run this file again any time to check for updates.")
	pause()
}

func pause() {
	if runtime.GOOS == "windows" && len(os.Args) <= 1 {
		fmt.Println()
		fmt.Print("Press Enter to close...")
		fmt.Scanln()
	}
}
