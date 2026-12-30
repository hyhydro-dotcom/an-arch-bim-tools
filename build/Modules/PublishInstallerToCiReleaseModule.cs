#pragma warning disable ConsoleUse // GitHub Actions workflow commands (::error::/::notice::) must go to stdout directly.
using System.Text;
using Build.Helpers;
using ModularPipelines.Attributes;
using ModularPipelines.Context;
using ModularPipelines.Modules;
using Octokit;

namespace Build.Modules;

/// <summary>
/// Publishes the per-user An Arch installer built in a GitHub Actions <c>ci</c> run to a rolling
/// prerelease (<c>anarch-ci-latest</c>) on this repository, so the installer can be downloaded
/// without a GitHub sign-in (Actions artifacts require one) and then placed on Drive for testing.
/// </summary>
[DependsOn<StageInstallerInBinModule>]
public sealed class PublishInstallerToCiReleaseModule : Module
{
    private const string ReleaseTag = "anarch-ci-latest";

    protected override async Task ExecuteModuleAsync(IModuleContext context, CancellationToken cancellationToken)
    {
        var installer = Directory.Exists(PyRevitPaths.DistPath)
            ? Directory.GetFiles(PyRevitPaths.DistPath, "AnArchBIMTools_*.exe")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault()
            : null;
        if (installer is null)
        {
            throw new FileNotFoundException(
                "No An Arch installer (AnArchBIMTools_*.exe) was produced in dist/.",
                PyRevitPaths.DistPath);
        }

        var repository = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY");
        var parts = repository?.Split('/', 2);
        if (parts is not { Length: 2 })
        {
            throw new InvalidOperationException(
                $"GITHUB_REPOSITORY is not set to owner/repo (got '{repository}').");
        }

        var (owner, repo) = (parts[0], parts[1]);
        var token = ResolveToken()
            ?? throw new InvalidOperationException(
                "No GitHub token available (GITHUB_TOKEN/GH_TOKEN env or checkout credentials).");
        var client = GitHubClientFactory.Create(token, context.Logger);

        Release release;
        try
        {
            release = await client.Repository.Release.Get(owner, repo, ReleaseTag);
        }
        catch (NotFoundException)
        {
            release = await client.Repository.Release.Create(
                owner,
                repo,
                new NewRelease(ReleaseTag)
                {
                    Name = "An Arch BIM Tools — CI installer (rolling)",
                    Body = "Rolling per-user (no-admin) An Arch BIM Tools installer built by CI "
                        + "from anarch/main. Unsigned; Windows SmartScreen may warn.",
                    Draft = false,
                    Prerelease = true,
                    TargetCommitish = "anarch/main",
                });
        }

        var existingAssets = await client.Repository.Release.GetAllAssets(owner, repo, release.Id);
        foreach (var asset in existingAssets.Where(asset =>
            asset.Name.StartsWith("AnArchBIMTools_", StringComparison.OrdinalIgnoreCase)
            && asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
        {
            await client.Repository.Release.DeleteAsset(owner, repo, asset.Id);
        }

        await using var stream = File.OpenRead(installer);
        var uploaded = await client.Repository.Release.UploadAsset(
            release,
            new ReleaseAssetUpload
            {
                ContentType = "application/octet-stream",
                FileName = Path.GetFileName(installer),
                RawData = stream,
            },
            cancellationToken);

        Console.WriteLine($"::notice::An Arch installer published: {uploaded.BrowserDownloadUrl}");
        context.Summary.KeyValue("Packaging", "Installer release asset", uploaded.BrowserDownloadUrl);
    }

    private static string? ResolveToken()
    {
        foreach (var name in new[] { "GITHUB_TOKEN", "GH_TOKEN" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        var gitConfig = Path.Combine(PyRevitPaths.Root, ".git", "config");
        if (!File.Exists(gitConfig))
        {
            return null;
        }

        foreach (var line in File.ReadAllLines(gitConfig))
        {
            var marker = "AUTHORIZATION: basic ";
            var index = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                continue;
            }

            try
            {
                var decoded = Encoding.UTF8.GetString(
                    Convert.FromBase64String(line[(index + marker.Length)..].Trim()));
                var separator = decoded.IndexOf(':');
                if (separator >= 0 && separator + 1 < decoded.Length)
                {
                    return decoded[(separator + 1)..];
                }
            }
            catch (FormatException)
            {
            }
        }

        return null;
    }
}
