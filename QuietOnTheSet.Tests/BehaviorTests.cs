using QuietOnTheSetUI;
using Xunit;

namespace QuietOnTheSet.Tests;

public sealed class BehaviorTests
{
    private const string LegacySettings = """
        <configuration>
          <userSettings>
            <QuietOnTheSetUI.Properties.Settings>
              <setting name="MaxVolume"><value>37</value></setting>
              <setting name="UnlockCode"><value>old-pin</value></setting>
              <setting name="IsLocked"><value>True</value></setting>
              <setting name="HideNotifications"><value>True</value></setting>
            </QuietOnTheSetUI.Properties.Settings>
          </userSettings>
        </configuration>
        """;

    [Fact]
    public void LaunchArgumentsSupportLegacySpellingsAndClampVolume()
    {
        var options = LaunchOptions.Parse(["-LOCK", "/min", "--quiet", "maxvol=32", "/MAXVOL=120"]);
        Assert.Equal(new LaunchOptions(true, true, true, 100), options);
    }

    [Fact]
    public void MinimizeDoesNotLockAndInvalidVolumeDoesNotEraseValidValue()
    {
        var options = LaunchOptions.Parse(["min", "maxvol=0", "maxvol=-1", "maxvol=12.5"]);
        Assert.Equal(new LaunchOptions(false, true, false, 0), options);
    }

    [Theory]
    [InlineData(0.404f, 40, true)]
    [InlineData(0.4f, 40, false)]
    [InlineData(0.1f, 40, false)]
    [InlineData(1f, null, false)]
    [InlineData(0.001f, 0, true)]
    public void VolumeLimitComparesUnroundedLevel(float volume, int? maximum, bool expected)
    {
        Assert.Equal(expected, VolumeLimit.NeedsCorrection(volume, maximum));
    }

    [Fact]
    public void MigratesNewestCompatiblePreferencesAndSavesOnlyPasswordVerifier()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string legacyDirectory = Directory.CreateDirectory(Path.Combine(directory, "legacy", "1.1.0.0")).FullName;
            string legacyPath = Path.Combine(legacyDirectory, "user.config");
            File.WriteAllText(legacyPath, LegacySettings);
            File.SetLastWriteTimeUtc(legacyPath, DateTime.UtcNow.AddDays(-2));
            string unrelatedPath = Path.Combine(Directory.CreateDirectory(Path.Combine(directory, "other")).FullName,
                "user.config");
            File.WriteAllText(unrelatedPath, "<configuration><userSettings /></configuration>");
            File.SetLastWriteTimeUtc(unrelatedPath, DateTime.UtcNow.AddDays(-1));
            File.WriteAllText(Path.Combine(directory, "user.config"), "<configuration>");

            var store = new SettingsStore(directory);
            Preferences migrated = store.Load();
            Assert.Equal(37, migrated.Maximum);
            Assert.True(migrated.Locked);
            Assert.True(migrated.HideNotifications);
            Assert.False(migrated.StartMinimized);
            Assert.True(migrated.Password?.Verify("old-pin"));
            Assert.False(migrated.Password?.Verify("wrong-pin"));
            Assert.DoesNotContain("old-pin", File.ReadAllText(Path.Combine(directory, "settings.json")));
            Assert.Equal(migrated, store.Load());

            var unlocked = migrated with { Locked = false, Password = null };
            store.Save(unlocked);
            Assert.Equal(unlocked, store.Load());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FailedMigrationWriteKeepsLegacyLockActiveAndCanBeRetried()
    {
        using var directory = new TemporarySettingsDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "user.config"), LegacySettings);
        string settingsPath = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(settingsPath);
        var store = new SettingsStore(directory.Path);

        Preferences migrated = store.Load();
        Assert.True(migrated.Locked);
        Assert.Equal(37, migrated.Maximum);
        Assert.True(migrated.Password?.Verify("old-pin"));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));

        Directory.Delete(settingsPath);
        Preferences retried = store.Load();
        Assert.True(File.Exists(settingsPath));
        Assert.Equal(retried, store.Load());
    }

    [Theory]
    [InlineData("{\"Hash\":\"AAAA\"}")]
    [InlineData("{\"Salt\":\"AAAA\",\"Hash\":null}")]
    [InlineData("{\"Salt\":\"not base64\",\"Hash\":\"AAAA\"}")]
    [InlineData("{\"Salt\":\"AAAA\",\"Hash\":\"AAAA\"}")]
    public void DamagedStoredPasswordIsReportedWithoutChangingTheLock(string verifierJson)
    {
        using var directory = new TemporarySettingsDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"),
            $$"""{"Locked":true,"Maximum":37,"Password":{{verifierJson}}}""");

        Preferences preferences = new SettingsStore(directory.Path).Load();
        Assert.True(preferences.Locked);
        Assert.Equal(37, preferences.Maximum);
        Assert.Null(Assert.IsType<PasswordVerifier>(preferences.Password).Verify("old-pin"));
    }

    private sealed class TemporarySettingsDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory().FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
