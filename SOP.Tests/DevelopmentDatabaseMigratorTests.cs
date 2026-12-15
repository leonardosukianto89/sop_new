using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SOPDB.Persistence;

namespace SOP.Tests;

public sealed class DevelopmentDatabaseMigratorTests
{
    [Fact]
    public void Auto_migrate_debug_is_enabled_only_for_development_with_explicit_setting()
    {
        var enabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DevelopmentDatabaseMigrator.AutoMigrateOnStartupKey] = "true"
            })
            .Build();
        var disabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DevelopmentDatabaseMigrator.AutoMigrateOnStartupKey] = "false"
            })
            .Build();

        Assert.True(DevelopmentDatabaseMigrator.IsAutoMigrateEnabled(
            enabledConfiguration,
            new TestEnvironment(Environments.Development)));
        Assert.False(DevelopmentDatabaseMigrator.IsAutoMigrateEnabled(
            disabledConfiguration,
            new TestEnvironment(Environments.Development)));
        Assert.False(DevelopmentDatabaseMigrator.IsAutoMigrateEnabled(
            enabledConfiguration,
            new TestEnvironment(Environments.Production)));
    }

    [Fact]
    public void Launch_profiles_disable_demo_seed_for_smooth_debug_startup()
    {
        var launchSettingsPath = Path.Combine(
            FindRepositoryRoot(),
            "SOP",
            "Properties",
            "launchSettings.json");
        using var document = JsonDocument.Parse(
            File.ReadAllText(launchSettingsPath));
        var profiles = document.RootElement.GetProperty("profiles");

        foreach (var profileName in new[] { "http", "https", "IIS Express" })
        {
            var environmentVariables = profiles.GetProperty(profileName)
                .GetProperty("environmentVariables");
            Assert.Equal(
                Environments.Development,
                environmentVariables.GetProperty("ASPNETCORE_ENVIRONMENT")
                    .GetString());
            Assert.Equal(
                "true",
                environmentVariables.GetProperty(
                        "Database__AutoMigrateOnStartup")
                    .GetString());
            Assert.Equal(
                "false",
                environmentVariables.GetProperty("DemoData__Enabled")
                    .GetString());
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SOP_NEW.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Repository root SOP_NEW.sln tidak ditemukan.");
    }

    private sealed class TestEnvironment(string environmentName)
        : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "SOP.Tests";
        public string ContentRootPath { get; set; } =
            Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } =
            new NullFileProvider();
    }
}
