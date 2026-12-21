using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;
using NyangShinobi.App;
using NyangShinobi.App.Updates;
using NyangShinobi.Device.Adb;

namespace NyangShinobi.Integration.Tests;

public sealed class PortableLayoutTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedZipVerifiesOuterLauncherAndAppPayloadTogether(bool tamperLauncher)
    {
        var (bytes, release) = UpdateTestData.Package(nested: true);
        var work = UpdateTestData.DirectoryPath(); var zipPath = Path.Combine(work, "input.zip");
        await File.WriteAllBytesAsync(zipPath, bytes, Token);
        if (tamperLauncher)
        {
            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Update);
            var name = release.Zip.Name[..^4] + "/" + PortableLayout.Launcher;
            zip.GetEntry(name)!.Delete(); using var stream = zip.CreateEntry(name).Open(); stream.WriteByte(0);
        }
        var output = Path.Combine(work, "extracted");
        if (tamperLauncher)
            await Assert.ThrowsAsync<InvalidDataException>(() => UpdatePackage.ExtractAsync(zipPath, output, release, Token));
        else
        {
            await UpdatePackage.ExtractAsync(zipPath, output, release, Token);
            Assert.Equal(2, BuildMetadata.Read(output).SchemaVersion);
            Assert.Equal(output, PortableLayout.InstallationRoot(Path.Combine(output, "app")));
            Assert.Equal("app/install-manifest.json", PortableLayout.ManifestRelativePath(output));
            Assert.False(File.Exists(Path.Combine(output, InstallManifest.FileName))); // 구형 파서는 교체 전 거부한다.
            Assert.Contains(InstallManifest.Read(output).Files, file => file.Path == PortableLayout.Launcher);
            Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "assets", "홈", "버튼", "임무.png"), Token),
                await File.ReadAllBytesAsync(Path.Combine(output, "app", "assets", "홈", "버튼", "임무.png"), Token));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task NestedInstallAndRollbackManageOuterFilesAndPreserveBothPersonalLocations(bool restartFails, bool lockFile)
    {
        var plan = Plan(true, true);
        var app = PortableLayout.AppDirectory(plan.TargetRoot);
        File.WriteAllText(Path.Combine(plan.TargetRoot, "personal.txt"), "outer-personal");
        File.WriteAllText(Path.Combine(app, "personal.json"), "app-personal");
        using var locked = lockFile ? new FileStream(Path.Combine(app, "core.dll"), FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        var result = await UpdateInstaller.InstallAsync(plan, _ => restartFails ? throw new IOException("restart fixture") : Task.CompletedTask, Token);
        var succeeded = !restartFails && !lockFile;
        Assert.Equal(succeeded, result.Success); Assert.Equal(!succeeded, result.RolledBack);
        var version = succeeded ? plan.ExpectedVersion : "0.1.0-rc.1";
        Assert.Equal(version, BuildMetadata.Read(plan.TargetRoot).Version);
        Assert.Equal("launcher-" + version, File.ReadAllText(Path.Combine(plan.TargetRoot, PortableLayout.Launcher)));
        Assert.Equal("guide-" + version, File.ReadAllText(Path.Combine(plan.TargetRoot, PortableLayout.Guide)));
        Assert.Equal("0.1.0-rc.1", BuildMetadata.Read(plan.BackupRoot).Version);
        Assert.Equal("outer-personal", File.ReadAllText(Path.Combine(plan.TargetRoot, "personal.txt")));
        Assert.Equal("app-personal", File.ReadAllText(Path.Combine(app, "personal.json")));
        foreach (var file in InstallManifest.Read(plan.TargetRoot).Files) UpdateFiles.VerifyFile(plan.TargetRoot, file);
        Assert.Equal(succeeded, File.Exists(Path.Combine(app, "added.dll")));
        Assert.Equal(!succeeded, File.Exists(Path.Combine(app, "old-only.dll")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LayoutMigrationIsBlockedBeforeBackupOrReplacement(bool fromNested)
    {
        var plan = Plan(fromNested, !fromNested);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => UpdateInstaller.InstallAsync(plan, _ => throw new IOException("must not restart"), Token));
        Assert.Contains("수동 설치", error.Message);
        Assert.False(Directory.Exists(plan.BackupRoot));
        Assert.Equal("0.1.0-rc.1", BuildMetadata.Read(plan.TargetRoot).Version);
        foreach (var file in InstallManifest.Read(plan.TargetRoot).Files) UpdateFiles.VerifyFile(plan.TargetRoot, file);
    }

    [Theory]
    [InlineData("missing-launcher")]
    [InlineData("extra-root-file")]
    [InlineData("schema")]
    [InlineData("ambiguous-root")]
    public void NestedManifestRejectsWrongBoundaryAndMissingEntryPoints(string kind)
    {
        var root = UpdateTestData.DirectoryPath(); UpdateTestData.WriteInstallation(root, "0.1.0", nested: true);
        var path = PortableLayout.ManifestPath(root); var manifest = InstallManifest.Read(root);
        if (kind == "missing-launcher") manifest = manifest with { Files = manifest.Files.Where(file => file.Path != PortableLayout.Launcher).ToArray() };
        if (kind == "extra-root-file") manifest = manifest with { Files = manifest.Files.Append(new("rogue.dll", 1, new string('0', 64))).ToArray() };
        if (kind == "schema") manifest = manifest with { SchemaVersion = 1 };
        if (kind == "ambiguous-root") File.Copy(Path.Combine(root, "app", BuildMetadata.FileName), Path.Combine(root, BuildMetadata.FileName));
        UpdateFiles.WriteJson(path, manifest);
        Assert.Throws<InvalidDataException>(() => InstallManifest.Read(root));
    }

    [Fact]
    public void NestedPlanUsesOuterRootAndRefusesAnAppOnlyTransaction()
    {
        var plan = Plan(true, true); plan.Validate();
        var wrong = plan with { TransactionRoot = Path.Combine(plan.TargetRoot, ".updates", plan.Nonce) };
        Assert.Throws<InvalidDataException>(wrong.Validate);
        Assert.Equal(Path.Combine(plan.TargetRoot, "app", "NyangShinobi.App.exe"), PortableLayout.Executable(plan.TargetRoot));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BundledAdbUsesAbsoluteContentPathAndExplicitOverrideIsPreserved(bool custom)
    {
        var root = UpdateTestData.DirectoryPath(); File.WriteAllText(Path.Combine(root, "adb.exe"), "fixture");
        var options = custom ? new AdbOptions { ExecutablePath = "custom-adb.exe" } : null;
        using var services = new ServiceCollection().AddNyangShinobi(Path.Combine(root, "data", "settings.default.v0.1.json"), adbOptions: options).BuildServiceProvider();
        Assert.Equal(custom ? "custom-adb.exe" : Path.Combine(root, "adb.exe"), services.GetRequiredService<AdbOptions>().ExecutablePath);
    }

    private static UpdatePlan Plan(bool currentNested, bool nextNested)
    {
        var root = UpdateTestData.DirectoryPath(); UpdateTestData.WriteInstallation(root, "0.1.0-rc.1", nested: currentNested);
        var nonce = Guid.NewGuid().ToString("N"); using var parent = Process.GetCurrentProcess();
        var plan = new UpdatePlan(1, root, Path.Combine(PortableLayout.UpdateDirectory(root), nonce), "0.1.0-rc.2", parent.Id, parent.StartTime.ToUniversalTime().Ticks, nonce);
        UpdateTestData.WriteInstallation(plan.PackageRoot, plan.ExpectedVersion, true, nested: nextNested);
        return plan;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnedAssetRenamingInstallsOrRestoresOriginalPathsWithoutTouchingPersonalFiles(bool failRestart)
    {
        var plan = Plan(true, true);
        const string oldPath = "app/assets/images_nav/mission.png";
        const string newPath = "app/assets/홈/버튼/임무.png";
        var originalBytes = new byte[] { 3, 7, 11, 255 };
        var oldFile = UpdateFiles.InRoot(plan.TargetRoot, oldPath);
        var newFile = UpdateFiles.InRoot(plan.PackageRoot, newPath);
        Directory.CreateDirectory(Path.GetDirectoryName(oldFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(newFile)!);
        await File.WriteAllBytesAsync(oldFile, originalBytes, Token);
        await File.WriteAllBytesAsync(newFile, originalBytes, Token);
        UpdateTestData.WriteManifest(plan.TargetRoot);
        UpdateTestData.WriteManifest(plan.PackageRoot);
        var personal = UpdateFiles.InRoot(plan.TargetRoot, "app/assets/개인/스크린샷.png");
        Directory.CreateDirectory(Path.GetDirectoryName(personal)!);
        await File.WriteAllTextAsync(personal, "preserve-personal", Token);
        var result = await UpdateInstaller.InstallAsync(plan,
            _ => failRestart ? throw new IOException("renamed package restart fixture") : Task.CompletedTask, Token);
        Assert.Equal(!failRestart, result.Success); Assert.Equal(failRestart, result.RolledBack);
        Assert.Equal(failRestart, File.Exists(oldFile));
        Assert.Equal(!failRestart, File.Exists(UpdateFiles.InRoot(plan.TargetRoot, newPath)));
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(UpdateFiles.InRoot(plan.TargetRoot, failRestart ? oldPath : newPath), Token));
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(UpdateFiles.InRoot(plan.BackupRoot, oldPath), Token));
        Assert.Equal("preserve-personal", await File.ReadAllTextAsync(personal, Token));
    }

    [Fact]
    public async Task NewKoreanAssetPathCannotOverwriteAnUnmanagedPersonalFile()
    {
        var plan = Plan(true, true);
        const string relative = "app/assets/홈/버튼/임무.png";
        var incoming = UpdateFiles.InRoot(plan.PackageRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(incoming)!);
        await File.WriteAllTextAsync(incoming, "incoming", Token);
        UpdateTestData.WriteManifest(plan.PackageRoot);
        var personal = UpdateFiles.InRoot(plan.TargetRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(personal)!);
        await File.WriteAllTextAsync(personal, "personal", Token);
        await Assert.ThrowsAsync<IOException>(() => UpdateInstaller.InstallAsync(plan, _ => Task.CompletedTask, Token));
        Assert.False(Directory.Exists(plan.BackupRoot));
        Assert.Equal("personal", await File.ReadAllTextAsync(personal, Token));
    }
}
