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
public sealed class BuildInstallersModule : Module
{
    protected override async Task ExecuteModuleAsync(IModuleContext context, CancellationToken cancellationToken)
    {
        if (!File.Exists(PyRevitPaths.IsccPath))
        {
            Console.WriteLine($"::error::Inno Setup compiler was not found at {PyRevitPaths.IsccPath}");
            throw new FileNotFoundException("Inno Setup compiler was not found.", PyRevitPaths.IsccPath);
        }

        Directory.CreateDirectory(PyRevitPaths.DistPath);
        foreach (var script in PyRevitPaths.InstallerScripts)
        {
            try
            {
                await context.Shell.Command.ExecuteCommandLineTool(
                    new GenericCommandLineToolOptions(PyRevitPaths.IsccPath)
                    {
                        Arguments = [Path.GetFullPath(script)],
                    },
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"::error::Inno Setup failed compiling {Path.GetFileName(script)} with {PyRevitPaths.IsccPath}: {ex.Message}");
                throw;
            }
        }

        // No CLI MSI: An Arch is delivered only as the per-user installer above.
    }
}
