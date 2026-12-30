#pragma warning disable ConsoleUse // GitHub Actions workflow commands (::error::/::warning::) must go to stdout directly; the pipeline logger would prefix them and annotations would not register.
using Build.Helpers;
using Build.Modules;
using Build.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularPipelines;
using ModularPipelines.Extensions;

PyRevitPaths.Initialize();

if (args is ["test-catalog", var catalogPath, var outputPath])
{
    var requests = System.Text.Json.JsonSerializer.Deserialize<TestCatalogRequest[]>(File.ReadAllText(catalogPath))!;
    var suites = requests.Select(request => new TestCatalogSuite(
        request.Project,
        request.Framework,
        request.Sources.SelectMany(path => TestMetadata.Read(File.ReadAllText(path), path, request.Defines)).ToArray())).ToArray();
    File.WriteAllText(outputPath, System.Text.Json.JsonSerializer.Serialize(suites));
    return;
}

var builder = Pipeline.CreateBuilder(args);

BuildConfiguration.AddBuildSources(builder.Configuration, args);

var modes = PipelineModes.Parse(args);

modes.EnsureTestSigningAllowed(
    (builder.Configuration.GetSection("Build").Get<BuildOptions>() ?? new BuildOptions()).Channel,
    string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase),
    OperatingSystem.IsWindows());

builder.Services.AddOptions<BuildOptions>().Bind(builder.Configuration.GetSection("Build"));
builder.Services.AddOptions<SigningOptions>().Bind(builder.Configuration.GetSection("Signing"));
builder.Services.AddOptions<TestSigningOptions>().Bind(builder.Configuration.GetSection("TestSigning"));
builder.Services.Configure<TestSigningOptions>(options => options.Local = modes.SignsWithLocalCertificate);
builder.Services.AddOptions<PublishOptions>().Bind(builder.Configuration.GetSection("Publish"));

// On GitHub Actions a plain `ci` run also packs the per-user An Arch installer and
// stages it into bin/, so the unsigned-bin artifact carries the full installer even
// though the upstream release workflow only runs on pyrevitlabs/pyRevit. Local `ci`
// runs are unchanged and do not require Inno Setup.
var packInstallerInCi = modes.Ci
    && !modes.Packages
    && !modes.SignsTestBinaries
    && string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);

builder.Services.Configure<BuildOptions>(options => options.RequireInstallerTooling = modes.Packages || packInstallerInCi);

if (modes.Release)
{
    builder.Services.AddModule<ValidateTagMatchesVersionModule>();
}

if (modes.Ci)
{
    builder.Services.AddModule<CheckEnvironmentModule>();
    builder.Services.AddModule<ValidateAgentSkillsModule>();
    builder.Services.AddModule<ResolveVersioningModule>();
    builder.Services.AddModule<SetCopyrightYearModule>();
    builder.Services.AddModule<StampVersionModule>();
    builder.Services.AddModule<CheckRevitApiCompatModule>();
    builder.Services.AddModule<SeedProductDataModule>();
    builder.Services.AddModule<SetProductDataModule>();
    builder.Services.AddModule<BuildLabsModule>();
    builder.Services.AddModule<CheckDeployLocksModule>();
    builder.Services.AddModule<BuildIronPythonDepsModule>();
    builder.Services.AddModule<BuildLoadersModule>();
    builder.Services.AddModule<BuildRuntimeModule>();
    builder.Services.AddModule<BuildRunnersModule>();
    builder.Services.AddModule<BuildShellModule>();
    builder.Services.AddModule<StageBinAssetsModule>();
    builder.Services.AddModule<BuildAutocompModule>();
    builder.Services.AddModule<VerifyLibGit2Module>();
    builder.Services.AddModule<PruneRuntimeAssetsModule>();
    builder.Services.AddModule<StageReleaseMetadataModule>();
    builder.Services.AddModule<WriteCiBinManifestModule>();
    builder.Services.AddModule<BinCompleteModule>();
}

if (packInstallerInCi)
{
    builder.Services.AddModule<RejectTestSignedBinariesModule>();
    builder.Services.AddModule<RestoreStampedMetadataModule>();
    builder.Services.AddModule<BuildInstallersModule>();
    builder.Services.AddModule<StageInstallerInBinModule>();
    builder.Services.AddModule<PublishInstallerToCiReleaseModule>();
}

if (modes.Packages)
{
    builder.Services.AddModule<RejectTestSignedBinariesModule>();
    builder.Services.AddModule<RestoreStampedMetadataModule>();
    builder.Services.AddModule<BuildInstallersModule>();
    // No Chocolatey packages: they wrap the signed admin installer, which An Arch
    // does not ship (per-user, no-admin delivery only).
    builder.Services.AddModule<StageStandaloneDoctorModule>();
}

if (modes.Sign || modes.Publish)
{
    builder.Services.AddModule<SignBinariesModule>();
    builder.Services.AddModule<SignDistInstallersModule>();
    // No Chocolatey signing: An Arch ships no .nupkg (see pack above).
}

if (modes.SignsTestBinaries)
{
    builder.Services.AddModule<SignTestBinariesModule>();
}

if (modes.RemoveCert)
{
    builder.Services.AddModule<RemoveTestCertificateModule>();
}

if (modes.TrustCert)
{
    builder.Services.AddModule<TrustTestCertificateModule>();
}

if (modes.Publish)
{
    builder.Services.AddModule<GenerateReleaseNotesModule>();
    builder.Services.AddModule<PublishGithubReleaseModule>();
}

if (modes.Winget)
{
    builder.Services.AddModule<PublishWingetModule>();
}

if (modes.Choco)
{
    builder.Services.AddModule<PublishChocoModule>();
}

if (modes.Notify)
{
    builder.Services.AddModule<NotifyIssuesModule>();
}

try
{
    await builder.Build().RunAsync();
}
catch (Exception exception)
{
    var detail = exception.ToString();
    if (detail.Length > 3500)
    {
        detail = detail[..3500];
    }

    Console.WriteLine(
        "::error::Pipeline failed: "
        + detail.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A"));
    throw;
}
