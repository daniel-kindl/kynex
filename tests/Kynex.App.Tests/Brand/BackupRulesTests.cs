using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>
/// AC-035 on the Android host without a device: the system backup and the device transfer copy only the workout store
/// and its write-ahead log, the cloud backup needs end-to-end encryption, and the work files and the installation
/// identifier stay in the no-backup folder. The device check of a system restore is a separate record.
/// </summary>
public sealed class BackupRulesTests
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    [Fact]
    public void TheManifestAllowsTheBackupWithTheRules()
    {
        XElement application = XDocument.Load(Path.Combine(BrandFiles.Host, "AndroidManifest.xml")).Root!.Element("application")!;

        Assert.Equal("true", (string?)application.Attribute(Android + "allowBackup"));
        Assert.Equal("@xml/data_extraction_rules", (string?)application.Attribute(Android + "dataExtractionRules"));
    }

    [Theory]
    [InlineData("cloud-backup")]
    [InlineData("device-transfer")]
    public void EachPathCopiesOnlyTheWorkoutStore(string section)
    {
        XElement rules = Rules().Element(section)!;

        Assert.All(rules.Elements(), static rule => Assert.Equal("include", rule.Name.LocalName));
        Assert.Equal(
            ["file:kynex.db", "file:kynex.db-wal"],
            rules.Elements().Select(static rule => (string?)rule.Attribute("domain") + ":" + (string?)rule.Attribute("path")),
            StringComparer.Ordinal);
    }

    [Fact]
    public void TheCloudBackupNeedsEndToEndEncryption()
    {
        Assert.Equal("true", (string?)Rules().Element("cloud-backup")!.Attribute("disableIfNoEncryptionCapabilities"));
    }

    [Fact]
    public void TheStoreIsTheFileThatTheRulesName()
    {
        string host = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "StoreRecoveryHost.cs"));

        Assert.Contains("FilesDir?.AbsolutePath", host, StringComparison.Ordinal);
        Assert.Contains("Path.Combine(folder, \"kynex.db\")", host, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLaunchRecoversAnInterruptedRestoreThenChecksTheInstallationBeforeTheAppUsesTheStore()
    {
        string app = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "AppHost.cs"));
        string backup = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "BackupHost.cs"));

        // Without the call, a restore that stopped stays half done, and a store from another install keeps its sync state.
        int open = app.IndexOf("SqliteWorkoutStore.Open(", StringComparison.Ordinal);
        int check = app.IndexOf("BackupHost.CheckAtLaunch(store);", StringComparison.Ordinal);
        int returned = app.IndexOf("return store;", StringComparison.Ordinal);
        Assert.True(open >= 0 && check > open && returned > check, "AppHost must call BackupHost.CheckAtLaunch(store) after it opens the store and before it returns it.");

        int recover = backup.IndexOf("RecoverAsync(", StringComparison.Ordinal);
        int installation = backup.IndexOf("StoreInstallation.Check(", StringComparison.Ordinal);
        Assert.True(recover >= 0 && installation > recover, "CheckAtLaunch must recover an interrupted restore before the installation check.");
        Assert.Equal(1, backup.Split("RecoverAsync(", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void TheWorkFilesAndTheInstallationIdentifierAreInTheNoBackupFolder()
    {
        string host = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "BackupHost.cs"));

        Assert.Contains("NoBackupFilesDir?.AbsolutePath", host, StringComparison.Ordinal);
        Assert.Contains("Path.Combine(NoBackupFolder(), WORK_FOLDER)", host, StringComparison.Ordinal);
        Assert.Contains("Path.Combine(NoBackupFolder(), INSTALLATION_FILE)", host, StringComparison.Ordinal);
        Assert.DoesNotContain("FilesDir?.AbsolutePath", host.Replace("NoBackupFilesDir?.AbsolutePath", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    private static XElement Rules()
    {
        return XDocument.Load(Path.Combine(BrandFiles.Resources, "xml", "data_extraction_rules.xml")).Root!;
    }
}
