using QuietOnTheSetUI;
using Xunit;

namespace QuietOnTheSet.Tests;

public sealed class BehaviorTests
{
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
    public void MigratesLegacyPreferencesAndSavesOnlyPasswordVerifier()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string legacyDirectory = Directory.CreateDirectory(Path.Combine(directory, "legacy", "1.1.0.0")).FullName;
            File.WriteAllText(Path.Combine(legacyDirectory, "user.config"), """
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
                """);

            var store = new SettingsStore(directory);
            Preferences migrated = store.Load();
            Assert.Equal(37, migrated.Maximum);
            Assert.True(migrated.Locked);
            Assert.True(migrated.HideNotifications);
            Assert.False(migrated.StartMinimized);
            Assert.True(migrated.Password?.Matches("old-pin"));
            Assert.False(migrated.Password?.Matches("wrong-pin"));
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
}
