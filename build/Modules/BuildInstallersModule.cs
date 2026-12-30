#pragma warning disable ConsoleUse // GitHub Actions workflow commands (::error::/::warning::) must go to stdout directly; the pipeline logger would prefix them and annotations would not register.
using System.Diagnostics;
using Build.Helpers;
using Build.Models;
using ModularPipelines.Attributes;
using ModularPipelines.Context;
using ModularPipelines.Models;
using ModularPipelines.Modules;
using ModularPipelines.Options;

namespace Build.Modules;

[DependsOn<RejectTestSignedBinariesModule>]
[DependsOn<RestoreStampedMetadataModule>]
[DependsOn<SignBinariesModule>(Optional = true)]
[DependsOn<BinCompleteModule>(Optional = true)]
public sealed class BuildInstallersModule : Module
{
    private const string InnoSetupDownloadUrl = "https://jrsoftware.org/download.php/is.exe";

    protected override async Task ExecuteModuleAsync(IModuleContext context, CancellationToken cancellationToken)
    {
        var requiredInputs = new[]
        {
            Path.Combine(PyRevitPaths.BinPath, "pyrevit.exe"),
            Path.Combine(PyRevitPaths.BinPath, "pyrevit.ico"),
            Path.Combine(PyRevitPaths.ReleasePath, ".pyrevitargs"),
            Path.Combine(PyRevitPaths.Root, "extensions", "AnArch.extension", "extension.json"),
            Path.Combine(PyRevitPaths.Root, "LICENSE.txt"),
        };
        var missingInputs = requiredInputs.Where(path => !File.Exists(path)).ToArray();
        if (missingInputs.Length > 0)
        {
            var message = "Installer inputs missing before ISCC: " + string.Join(", ", missingInputs);
            Console.WriteLine($"::error::{message}");
            throw new FileNotFoundException(message, missingInputs[0]);
        }

        var isccPath = await EnsureInnoSetupAsync(cancellationToken);

        Directory.CreateDirectory(PyRevitPaths.DistPath);
        foreach (var script in PyRevitPaths.InstallerScripts)
        {
            var (exitCode, output) = await RunProcessAsync(
                isccPath,
                [Path.GetFullPath(script)],
                cancellationToken);
            if (exitCode != 0)
            {
                Console.WriteLine(
                    $"::error::Inno Setup failed compiling {Path.GetFileName(script)} (exit {exitCode}): "
                    + Annotate(output));
                throw new InvalidOperationException(
                    $"Inno Setup failed compiling {Path.GetFileName(script)} with exit code {exitCode}.");
            }

            context.Summary.KeyValue("Packaging", "Installer script", Path.GetFileName(script));
        }

        // No CLI MSI: An Arch is delivered only as the per-user installer above.
    }

    private static string Annotate(string output)
    {
        var tail = output.Length > 3000 ? output[^3000..] : output;
        return tail.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
    }

    private static async Task<string> EnsureInnoSetupAsync(CancellationToken cancellationToken)
    {
        if (File.Exists(PyRevitPaths.IsccPath))
        {
            return PyRevitPaths.IsccPath;
        }

        Console.WriteLine(
            $"::warning::Inno Setup compiler not found at {PyRevitPaths.IsccPath}; "
            + "downloading and installing it per-user for this build.");

        var installDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Inno Setup 6");
        var installerPath = Path.Combine(Path.GetTempPath(), "innosetup-anarch-bootstrap.exe");

        using (var httpClient = new HttpClient())
        {
            httpClient.Timeout = TimeSpan.FromMinutes(10);
            var bytes = await httpClient.GetByteArrayAsync(InnoSetupDownloadUrl, cancellationToken);
            await File.WriteAllBytesAsync(installerPath, bytes, cancellationToken);
        }

        var (exitCode, output) = await RunProcessAsync(
            installerPath,
            [
                "/VERYSILENT",
                "/SUPPRESSMSGBOXES",
                "/NORESTART",
                "/CURRENTUSER",
                $"/DIR={installDir}",
            ],
            cancellationToken);
        var bootstrappedIscc = Path.Combine(installDir, "ISCC.exe");
        if (exitCode != 0 || !File.Exists(bootstrappedIscc))
        {
            Console.WriteLine(
                $"::error::Inno Setup bootstrap install failed (exit {exitCode}): " + Annotate(output));
            throw new InvalidOperationException(
                $"Inno Setup bootstrap install failed with exit code {exitCode}; ISCC.exe not at {bootstrappedIscc}.");
        }

        return bootstrappedIscc;
    }

    private static async Task<(int ExitCode, string Output)> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start {fileName}.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await stdoutTask + await stderrTask;
        Console.WriteLine(output);
        return (process.ExitCode, output);
    }
}
