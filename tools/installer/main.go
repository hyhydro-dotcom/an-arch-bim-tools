// AnArchSetup installs and updates An Arch BIM Tools.
//
// v0.2.0: standalone native Revit add-in. Creates its own "An Arch" ribbon
// tab in Revit 2025. No pyRevit required, nothing is installed into pyRevit.
//
//   - Installs AnArchAddin.dll to %LOCALAPPDATA%\AnArchBIMTools\addin\2025
//     and writes AnArch.addin to %APPDATA%\Autodesk\Revit\Addins\2025.
//   - Removes the legacy v0.1 pyRevit extension folder if present.
//   - Checks GitHub Releases for an-arch-addin.zip. Native DLLs are locked
//     while Revit runs, so an update downloaded while Revit is open is
//     staged under %LOCALAPPDATA%\AnArchBIMTools\updates and applied by
//     running this installer again after closing Revit; the new version
//     then loads on the next Revit launch.
//
// Independent project, not affiliated with Autodesk.
package main

import (
	"archive/zip"
	_ "embed"
	"encoding/json"
	"flag"
	"fmt"
	"io"
	"net/http"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
	"time"
)

const (
	version     = "0.2.0"
	repoAPI     = "https://api.github.com/repos/hyhydro-dotcom/an-arch-bim-tools/releases/latest"
	assetName   = "an-arch-addin.zip"
	productName = "An Arch BIM Tools"
	revitYear   = "2025"
)

//go:embed embedded/AnArchAddin.dll
var addinDLL []byte

//go:embed embedded/AnArch.addin
var addinManifest string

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

func dllDir() string {
	return filepath.Join(localAppData(), "AnArchBIMTools", "addin", revitYear)
}

func manifestDir() string {
	return filepath.Join(appData(), "Autodesk", "Revit", "Addins", revitYear)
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

func installDLL(dll []byte) error {
	if err := os.MkdirAll(dllDir(), 0o755); err != nil {
		return err
	}
	dllPath := filepath.Join(dllDir(), "AnArchAddin.dll")
	if err := os.WriteFile(dllPath, dll, 0o644); err != nil {
		return err
	}
	if err := os.MkdirAll(manifestDir(), 0o755); err != nil {
		return err
	}
	manifest := strings.ReplaceAll(addinManifest, "__ANARCH_DLL_PATH__", dllPath)
	return os.WriteFile(filepath.Join(manifestDir(), "AnArch.addin"), []byte(manifest), 0o644)
}

func removeLegacyPyRevitExtension() {
	legacy := filepath.Join(appData(), "pyRevit", "Extensions", "AnArch.extension")
	if _, err := os.Stat(legacy); err == nil {
		if err := os.RemoveAll(legacy); err == nil {
			fmt.Println("Removed legacy v0.1 pyRevit extension:", legacy)
		}
	}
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
		return nil, "", nil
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

func dllFromZip(zipPath string) ([]byte, error) {
	r, err := zip.OpenReader(zipPath)
	if err != nil {
		return nil, err
	}
	defer r.Close()
	for _, f := range r.File {
		if filepath.Base(f.Name) == "AnArchAddin.dll" {
			rc, err := f.Open()
			if err != nil {
				return nil, err
			}
			defer rc.Close()
			return io.ReadAll(rc)
		}
	}
	return nil, fmt.Errorf("AnArchAddin.dll not found in %s", zipPath)
}

func writeState(tag string) {
	dir := filepath.Join(localAppData(), "AnArchBIMTools")
	_ = os.MkdirAll(dir, 0o755)
	state := map[string]string{
		"installer_version": version,
		"release_tag":       tag,
		"installed_at":      time.Now().Format(time.RFC3339),
		"dll_path":          filepath.Join(dllDir(), "AnArchAddin.dll"),
		"manifest_path":     filepath.Join(manifestDir(), "AnArch.addin"),
		"standalone":        "true",
	}
	data, _ := json.MarshalIndent(state, "", "  ")
	_ = os.WriteFile(filepath.Join(dir, "state.json"), data, 0o644)
}

func main() {
	showVersion := flag.Bool("version", false, "print version")
	checkOnly := flag.Bool("check", false, "only check for updates")
	flag.Parse()
	if *showVersion {
		fmt.Printf("%s Setup %s (standalone, no pyRevit)\n", productName, version)
		return
	}

	fmt.Printf("%s Setup %s\n", productName, version)
	fmt.Println("Standalone An Arch tab for Revit 2025. No pyRevit required.")
	fmt.Println()

	running := revitRunning()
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

	dll := addinDLL
	tag := "bundled-" + version
	if rel != nil && assetURL != "" {
		fmt.Println("Downloading update", rel.TagName, "...")
		zipPath := filepath.Join(stageDir(), assetName)
		if err := download(assetURL, zipPath); err != nil {
			fmt.Println("Download failed:", err)
			fmt.Println("Falling back to the bundled version.")
		} else if downloaded, err := dllFromZip(zipPath); err != nil {
			fmt.Println("Update package invalid:", err)
			fmt.Println("Falling back to the bundled version.")
		} else {
			dll = downloaded
			tag = rel.TagName
		}
	} else if rel == nil {
		fmt.Println("No published release yet; installing the bundled version.")
	}

	if running {
		staged := filepath.Join(stageDir(), "AnArchAddin.dll")
		_ = os.MkdirAll(stageDir(), 0o755)
		if err := os.WriteFile(staged, dll, 0o644); err == nil {
			fmt.Println("Revit is running, so the native DLL cannot be replaced now.")
			fmt.Println("Update staged at:", staged)
			fmt.Println("Close Revit, run this installer again, then reopen Revit.")
			pause()
			return
		}
	}

	if err := installDLL(dll); err != nil {
		fmt.Println("Install failed:", err)
		pause()
		os.Exit(1)
	}
	removeLegacyPyRevitExtension()
	writeState(tag)
	fmt.Println("Installed standalone An Arch tab for Revit 2025.")
	fmt.Println("DLL:", filepath.Join(dllDir(), "AnArchAddin.dll"))
	fmt.Println("Manifest:", filepath.Join(manifestDir(), "AnArch.addin"))
	fmt.Println("Open Revit 2025 - the An Arch tab appears on its own.")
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
