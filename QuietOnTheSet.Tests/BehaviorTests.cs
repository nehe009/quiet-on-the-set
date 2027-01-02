using QuietOnTheSetUI;
using Xunit;

namespace QuietOnTheSet.Tests;

public sealed class BehaviorTests
{
    [Fact]
    public void DiagnosticLogsAreOptInAndKeepOnlyTheCurrentAndPreviousFiles()
    {
        using var directory = new TemporarySettingsDirectory();
        string path = Path.Combine(directory.Path, "audio.jsonl");
        const int maximumBytes = 512;
        using (var log = new DiagnosticLog(path, "test", maximumBytes: maximumBytes))
        {
            log.Write("discarded");
            Assert.False(File.Exists(path));
            log.Configure(DiagnosticLevel.Events);
            for (int index = 0; index < 20; index++)
            {
                log.Write("example", new { index });
            }

            log.Configure(DiagnosticLevel.Off);
            log.Write("discarded");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);
                    return reader.ReadToEnd().Contains("loggingStopped", StringComparison.Ordinal);
                }
                catch (IOException)
                {
                    return false;
                }
            }, TimeSpan.FromSeconds(5)));
        }

        string[] files = Directory.GetFiles(directory.Path);
        Assert.Equal(2, files.Length);
        Assert.Contains(Path.ChangeExtension(path, ".previous.jsonl"), files);
        Assert.All(files, file => Assert.InRange(new FileInfo(file).Length, 1, maximumBytes));
        Assert.All(files.SelectMany(File.ReadLines), line =>
        {
            using var json = System.Text.Json.JsonDocument.Parse(line);
            Assert.NotEqual("discarded", json.RootElement.GetProperty("kind").GetString());
        });
        Assert.Contains("loggingStopped", File.ReadAllText(path));
    }

    [Fact]
    public void InterfaceLanguageAndAppearanceAreOptionalAndPersistWithExistingPreferences()
    {
        using var directory = new TemporarySettingsDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), """{"Maximum":40,"Locked":true}""");
        var store = new SettingsStore(directory.Path);
        Preferences previous = store.Load();
        Assert.Null(previous.InterfaceLanguage);
        Assert.Null(previous.Appearance);

        store.Save(previous with { InterfaceLanguage = "es", Appearance = "dark" });
        Preferences saved = store.Load();
        Assert.Equal("es", saved.InterfaceLanguage);
        Assert.Equal("dark", saved.Appearance);
        Assert.Equal(40, saved.Maximum);
        Assert.True(saved.Locked);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(100)]
    public void ManagedPolicyReadsTheConfiguredMaximum(int maximum)
    {
        string json = $$"""{ "maximumPercent": {{maximum}} }""";
        Assert.Equal(maximum, ManagedAudioPolicy.Parse(json).MaximumPercent);
    }

    [Fact]
    public void ManagedPolicySharesDeviceAndOvernightLimitsWithTheDesktopApp()
    {
        var schedule = new DailySchedule(null, null, new ScheduledPeriod(true, new TimeOnly(22, 0), new TimeOnly(6, 0), 30));
        var policy = new ManagedAudioPolicy(60, new Dictionary<string, int> { ["headphones"] = 20 }, schedule,
            DiagnosticLevel.Detailed);
        var deployed = ManagedAudioPolicy.Parse(System.Text.Json.JsonSerializer.Serialize(policy)).ToPreferences();
        Assert.Equal(DiagnosticLevel.Detailed, deployed.Diagnostics);
        Assert.Equal(30, deployed.ResolveLimit("speakers", deployed.Maximum, false, new TimeOnly(1, 0)).Maximum);
        Assert.Equal(20, deployed.ResolveLimit("headphones", deployed.Maximum, false, new TimeOnly(1, 0)).Maximum);
        Assert.Equal(60, deployed.ResolveLimit("speakers", deployed.Maximum, false, new TimeOnly(6, 0)).Maximum);
    }

    [Fact]
    public void SavingTwelveHourDisplayDoesNotChangeTheScheduledTime()
    {
        using var directory = new TemporarySettingsDirectory();
        var store = new SettingsStore(directory.Path);
        var original = new Preferences(Schedule: new DailySchedule(null, null,
            new ScheduledPeriod(true, new TimeOnly(22, 0), new TimeOnly(6, 0), 30)));
        store.Save(original);
        Assert.False(store.Load().UseTwelveHourClock);

        store.Save(original with { UseTwelveHourClock = true });
        Preferences saved = store.Load();
        Assert.True(saved.UseTwelveHourClock);
        Assert.Equal(original.Schedule, saved.Schedule);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"maximumPercent\":-1}")]
    [InlineData("{\"maximumPercent\":101}")]
    [InlineData("{\"maximumPercent\":\"25\"}")]
    public void ManagedPolicyRejectsMissingOrInvalidLimits(string json)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => ManagedAudioPolicy.Parse(json));
    }

    [Fact]
    public void ManagedToleranceIgnoresMinorRoundingButStillEnforcesZero()
    {
        const float tolerance = 0.000005f;
        Assert.True(VolumeLimit.NeedsCorrection(0.250004f, 25));
        Assert.False(VolumeLimit.NeedsCorrection(0.250004f, 25, tolerance));
        Assert.True(VolumeLimit.NeedsCorrection(0.250006f, 25, tolerance));
        Assert.True(VolumeLimit.NeedsCorrection(0.000001f, 0, tolerance));
    }

    [Fact]
    public void AudioDiagnosticsDefaultToReadOnlyAndAllowAnExplicitCap()
    {
        Assert.Equal(new DiagnosticOptions("standard.jsonl", 45, null),
            DiagnosticOptions.Parse(["--diagnose-audio", "standard.jsonl"]));
        Assert.Equal(new DiagnosticOptions("system.jsonl", 60, 25),
            DiagnosticOptions.Parse(["--diagnose-audio", "system.jsonl", "--seconds=60", "--cap=25"]));
    }

    [Fact]
    public void AudioDiagnosticsCanFollowTheCapOption()
    {
        string[] arguments = ["--cap=25", "--diagnose-audio", "report with spaces.jsonl", "--seconds=45"];
        Assert.Equal(1, DiagnosticOptions.FindSwitch(arguments));
        Assert.Equal(new DiagnosticOptions("report with spaces.jsonl", 45, 25), DiagnosticOptions.Parse(arguments));
    }

    [Fact]
    public void AudioDiagnosticsRejectMissingReportPathAndDuplicateModeSwitch()
    {
        Assert.Null(DiagnosticOptions.Parse(["--cap=25", "--diagnose-audio"]));
        Assert.Null(DiagnosticOptions.Parse(["--diagnose-audio", "--cap=25"]));
        Assert.Null(DiagnosticOptions.Parse(["--diagnose-audio", "report.jsonl", "--diagnose-audio", "other.jsonl"]));
    }

    [Theory]
    [InlineData("--cap=101")]
    [InlineData("--cap=-1")]
    [InlineData("--seconds=0")]
    [InlineData("--seconds=181")]
    [InlineData("--unknown=1")]
    public void AudioDiagnosticsRejectInvalidOptions(string option)
    {
        Assert.Null(DiagnosticOptions.Parse(["--diagnose-audio", "report.jsonl", option]));
    }

    [Theory]
    [InlineData(21, 59, false)]
    [InlineData(22, 0, true)]
    [InlineData(0, 0, true)]
    [InlineData(5, 59, true)]
    [InlineData(6, 0, false)]
    public void NightScheduleIncludesTheStartAndExcludesTheEnd(int hour, int minute, bool expected)
    {
        var period = new ScheduledPeriod(true, new TimeOnly(22, 0), new TimeOnly(6, 0), 30);
        Assert.Equal(expected, period.Includes(new TimeOnly(hour, minute)));
    }

    [Fact]
    public void OvernightOverlapDetectionAllowsAdjacentOrDisabledPeriods()
    {
        var night = new ScheduledPeriod(true, new TimeOnly(22, 0), new TimeOnly(6, 0), 30);
        var morning = new ScheduledPeriod(true, new TimeOnly(5, 0), new TimeOnly(12, 0), 40);
        Assert.True(night.Overlaps(morning));
        Assert.False(night.Overlaps(morning with { Start = new TimeOnly(6, 0) }));
        Assert.False(night.Overlaps(morning with { Enabled = false }));
    }

    [Fact]
    public void SchedulePersistsAndOnlyLowersGeneralDeviceAndSessionLimits()
    {
        using var directory = new TemporarySettingsDirectory();
        var store = new SettingsStore(directory.Path);
        var schedule = new DailySchedule(
            new ScheduledPeriod(true, new TimeOnly(7, 0), new TimeOnly(12, 0), 45),
            new ScheduledPeriod(false, new TimeOnly(12, 0), new TimeOnly(22, 0), 15),
            new ScheduledPeriod(true, new TimeOnly(22, 0), new TimeOnly(6, 0), 30));
        store.Save(new Preferences(Maximum: 60, HideTrayIcon: true, Schedule: schedule)
            .WithDeviceMaximum("headphones", 20));

        Preferences saved = store.Load();
        Assert.True(saved.HideTrayIcon);
        Assert.Equal(schedule, saved.Schedule);
        Assert.Equal(new VolumeSetting(30, LimitSource.Schedule, DayPart.Night), saved.ResolveLimit(null, 60, false, new TimeOnly(1, 0)));
        Assert.Equal(new VolumeSetting(45, LimitSource.Schedule, DayPart.Morning), saved.ResolveLimit(null, 60, false, new TimeOnly(8, 0)));
        Assert.Equal(new VolumeSetting(60, LimitSource.General), saved.ResolveLimit(null, 60, false, new TimeOnly(15, 0)));
        Assert.Equal(new VolumeSetting(60, LimitSource.General), saved.ResolveLimit(null, 60, false, new TimeOnly(6, 30)));
        Assert.Equal(new VolumeSetting(20, LimitSource.Device), saved.ResolveLimit("headphones", 60, false, new TimeOnly(1, 0)));
        Assert.Equal(new VolumeSetting(30, LimitSource.Schedule, DayPart.Night), saved.ResolveLimit(null, 40, true, new TimeOnly(1, 0)));
    }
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

    [Fact]
    public void LaunchMaximumStaysTemporaryThroughLockAndUnlock()
    {
        var preferences = new Preferences(Maximum: 40);
        Preferences locked = preferences.WithVolumeLock(true, 25, true, null);
        Assert.True(locked.Locked);
        Assert.Equal(40, locked.Maximum);
        Assert.Equal(preferences, locked.WithVolumeLock(false, 25, true, null));
    }

    [Fact]
    public void OnlyLockingWithAManualSelectionUpdatesSavedMaximum()
    {
        var preferences = new Preferences(Maximum: 40);
        Preferences locked = preferences.WithVolumeLock(true, 55, false, null);
        Assert.Equal(55, locked.Maximum);
        Assert.Equal(55, locked.WithVolumeLock(false, 20, false, null).Maximum);
    }

    [Fact]
    public void SavedLimitsFollowTheOutputAndFallBackToTheGeneralOrSessionLimit()
    {
        var preferences = new Preferences(Maximum: 50)
            .WithDeviceMaximum("headphones", 25)
            .WithDeviceMaximum("speakers", 40);

        Assert.Equal(new VolumeSetting(25, LimitSource.Device), preferences.ResolveLimit("headphones", 50, false));
        Assert.Equal(new VolumeSetting(40, LimitSource.Device), preferences.ResolveLimit("speakers", 50, false));
        Assert.Equal(new VolumeSetting(50, LimitSource.General), preferences.ResolveLimit("headset", 50, false));
        Assert.Equal(new VolumeSetting(50, LimitSource.General), preferences.ResolveLimit(null, 50, false));
        Assert.Equal(new VolumeSetting(15, LimitSource.Session), preferences.ResolveLimit("headphones", 15, true));
    }

    [Fact]
    public void DeviceLimitsSurviveRestartAndRemovingOnePreservesTheOthers()
    {
        using var directory = new TemporarySettingsDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), """{"Maximum":55,"Locked":true}""");
        var store = new SettingsStore(directory.Path);
        Preferences previous = store.Load();
        Assert.Equal(new VolumeSetting(55, LimitSource.General), previous.ResolveLimit("speakers", previous.Maximum, false));

        store.Save(previous.WithDeviceMaximum("headphones", 0).WithDeviceMaximum("speakers", 35));
        Preferences configured = store.Load();
        Assert.Equal(0, configured.GetDeviceMaximum("headphones"));
        Assert.True(configured.Locked);

        store.Save(configured.WithDeviceMaximum("headphones", null));
        Preferences removed = store.Load();
        Assert.Equal(new VolumeSetting(55, LimitSource.General), removed.ResolveLimit("headphones", removed.Maximum, false));
        Assert.Equal(35, removed.GetDeviceMaximum("speakers"));
        Assert.Equal(0, configured.GetDeviceMaximum("headphones"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(@"C:\Tools\Quiet on the Set\QuietOnTheSetUI.exe", true)]
    [InlineData("\"c:\\tools\\quiet on the set\\quietonthesetui.exe\"", true)]
    [InlineData("\"C:\\Old Folder\\QuietOnTheSetUI.exe\"", false)]
    public void StartupRegistrationMatchesOnlyTheCurrentExecutable(string? registered, bool expected)
    {
        Assert.Equal(expected, StartupCommand.Matches(registered, @"C:\Tools\Quiet on the Set\QuietOnTheSetUI.exe", null));
    }

    [Fact]
    public void ManagedStartupRegistrationMatchesBothHostAndAssembly()
    {
        const string host = @"C:\Program Files\dotnet\dotnet.exe";
        const string assembly = @"C:\Tools\Current\QuietOnTheSetUI.dll";
        string command = StartupCommand.Format(host, assembly);
        Assert.True(StartupCommand.Matches(command, host, assembly));
        Assert.False(StartupCommand.Matches(command, host, @"C:\Tools\Old\QuietOnTheSetUI.dll"));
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
    public void CustomRestoreShortcutSurvivesRestart()
    {
        using var directory = new TemporarySettingsDirectory();
        var store = new SettingsStore(directory.Path);
        var shortcut = new KeyboardShortcut(ShortcutModifiers.Control | ShortcutModifiers.Alt, 'R');
        store.Save(new Preferences(HideTrayIcon: true, RestoreShortcut: shortcut));

        Assert.Equal(shortcut, store.Load().GetRestoreShortcut());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"RestoreShortcut":{"Modifiers":3,"Key":123}}""")]
    [InlineData("""{"RestoreShortcut":{"Modifiers":2,"Key":81}}""")]
    public void MissingOrUnsupportedRestoreShortcutUsesTheOriginalShortcut(string json)
    {
        using var directory = new TemporarySettingsDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), json);
        var store = new SettingsStore(directory.Path);

        Assert.Equal(KeyboardShortcut.Default, store.Load().GetRestoreShortcut());
    }

    [Fact]
    public void RecoversSavedLockAndLimitWhenPrimarySettingsAreCorrupt()
    {
        using var directory = new TemporarySettingsDirectory();
        var store = new SettingsStore(directory.Path);
        var locked = new Preferences(Maximum: 37, Locked: true, Password: PasswordVerifier.Create("pin"));
        store.Save(locked);

        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), "invalid JSON");

        Assert.Equal(locked, store.Load(out bool recovered));
        Assert.True(recovered);
    }

    [Fact]
    public void CorruptSettingsWithoutBackupAreNotTreatedAsNewPreferences()
    {
        using var directory = new TemporarySettingsDirectory();
        var store = new SettingsStore(directory.Path);
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), "invalid JSON");

        Assert.Throws<System.Text.Json.JsonException>(() => store.Load());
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
