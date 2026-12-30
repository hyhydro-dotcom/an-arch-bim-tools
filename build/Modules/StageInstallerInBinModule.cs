#pragma warning disable ConsoleUse // GitHub Actions workflow commands (::error::/::warning::) must go to stdout directly; the pipeline logger would prefix them and annotations would not register.
using Build.Helpers;
using ModularPipelines.Attributes;
using ModularPipelines.Context;
using ModularPipelines.Modules;

namespace Build.Modules;

/// <summary>
/// Copies the per-user An Arch installer from <c>dist/</c> into <c>bin/</c> during a GitHub Actions
/// <c>ci</c> run, so the existing unsigned-bin artifact (which uploads <c>bin/**</c>) also carries the
/// full installer without needing a separate release workflow.
/// </summary>
[DependsOn<BuildInstallersModule>]
[DependsOn<BinCompleteModule>(Optional = true)]
public sealed class StageInstallerInBinModule : Module
{
    protected override Task ExecuteModuleAsync(IModuleContext context, CancellationToken cancellationToken)
    {
        var installers = Directory.Exists(PyRevitPaths.DistPath)
            ? Directory.GetFiles(PyRevitPaths.DistPath, "AnArchBIMTools_*.exe")
            : [];
        if (installers.Length == 0)
        {
            Console.WriteLine("::error::No An Arch installer (AnArchBIMTools_*.exe) was produced in dist/.");
            throw new FileNotFoundException(
                "No An Arch installer (AnArchBIMTools_*.exe) was produced in dist/.",
                PyRevitPaths.DistPath);
        }

        Directory.CreateDirectory(PyRevitPaths.BinPath);
        foreach (var installer in installers)
        {
            var destination = Path.Combine(PyRevitPaths.BinPath, Path.GetFileName(installer));
            File.Copy(installer, destination, overwrite: true);
            context.Summary.KeyValue("Packaging", "Installer in bin", Path.GetFileName(installer));
        }

        return Task.CompletedTask;
    }
}
