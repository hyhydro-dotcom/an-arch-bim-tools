#pragma warning disable ConsoleUse // GitHub Actions workflow commands (::error::/::warning::) must go to stdout directly; the pipeline logger would prefix them and annotations would not register.
using Build.Helpers;
using Build.Options;
using Microsoft.Extensions.Options;
using ModularPipelines.Context;
using ModularPipelines.Modules;

namespace Build.Modules;

public sealed class CheckEnvironmentModule(IOptions<BuildOptions> buildOptions) : Module
{
    private static readonly (string Name, Func<string?> Resolver)[] CoreTools =
    [
        ("dotnet", static () => ToolResolutionHelper.ResolveOnPath("dotnet")),
        ("go", static () => ToolResolutionHelper.ResolveOnPath("go")),
    ];

    protected override Task ExecuteModuleAsync(IModuleContext context, CancellationToken cancellationToken)
    {
        var missing = CoreTools
            .Where(tool => string.IsNullOrWhiteSpace(tool.Resolver()))
            .Select(tool => tool.Name)
            .ToList();

        if (buildOptions.Value.RequireInstallerTooling && !File.Exists(PyRevitPaths.IsccPath))
        {
            Console.WriteLine(
                $"::warning::Inno Setup compiler (ISCC.exe) not found at {PyRevitPaths.IsccPath}; "
                + "BuildInstallers will install it per-user before packing.");
        }

        if (missing.Count > 0)
        {
            var message = "Missing required build tools: " + string.Join(", ", missing);
            Console.WriteLine($"::error::{message}");
            throw new InvalidOperationException(message);
        }

        context.Summary.KeyValue("Build", "Configuration", buildOptions.Value.Configuration);
        return Task.CompletedTask;
    }
}
