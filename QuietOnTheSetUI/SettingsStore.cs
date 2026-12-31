using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace QuietOnTheSetUI;

internal sealed record Preferences(
    int Maximum = 100,
    bool Locked = false,
    bool StartMinimized = false,
    bool HideNotifications = false,
    PasswordVerifier? Password = null)
{
    public Preferences WithVolumeLock(bool locked, int selectedMaximum, bool temporaryMaximum, PasswordVerifier? password) =>
        this with
        {
            Locked = locked,
            Maximum = locked && !temporaryMaximum ? selectedMaximum : Maximum,
            Password = locked ? password : null
        };
}

internal sealed class SettingsStore
{
    private readonly string directory;
    private string SettingsPath => Path.Combine(directory, "settings.json");

    public SettingsStore(string? directory = null)
    {
        this.directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuietOnTheSetUI");
    }

    public Preferences Load()
    {
        if (File.Exists(SettingsPath))
        {
            var preferences = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(SettingsPath))
                ?? throw new JsonException("The settings file is empty.");
            return preferences with { Maximum = Math.Clamp(preferences.Maximum, 0, 100) };
        }

        if (!Directory.Exists(directory))
        {
            return new Preferences();
        }

        foreach (string path in Directory.EnumerateFiles(directory, "user.config", SearchOption.AllDirectories)
                     .OrderByDescending(File.GetLastWriteTimeUtc))
        {
            XElement? legacy;
            try
            {
                legacy = XDocument.Load(path).Element("configuration")?.Element("userSettings")
                    ?.Element("QuietOnTheSetUI.Properties.Settings");
            }
            catch (Exception exception) when (IsSettingsError(exception))
            {
                Trace.TraceWarning("Skipped an unreadable legacy settings file: {0}", exception.Message);
                continue;
            }

            if (legacy is null || !legacy.Elements("setting").Any())
            {
                continue;
            }

            var migrated = ReadLegacyPreferences(legacy);
            try
            {
                Save(migrated, overwrite: false);
            }
            catch (Exception exception) when (IsSettingsError(exception))
            {
                Trace.TraceWarning("Could not persist migrated preferences: {0}", exception.Message);
            }

            return migrated;
        }

        return new Preferences();
    }

    private static Preferences ReadLegacyPreferences(XElement legacy)
    {
        string? Read(string name) => legacy.Elements("setting")
            .FirstOrDefault(setting => (string?)setting.Attribute("name") == name)?.Element("value")?.Value;
        bool ReadBoolean(string name) => bool.TryParse(Read(name), out bool value) && value;

        int maximum = int.TryParse(Read("MaxVolume"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? Math.Clamp(value, 0, 100)
            : 100;
        bool locked = ReadBoolean("IsLocked");
        return new Preferences(maximum, locked, ReadBoolean("StartMinimized"),
            ReadBoolean("HideNotifications"), locked ? PasswordVerifier.Create(Read("UnlockCode") ?? "") : null);
    }

    public void Save(Preferences preferences) => Save(preferences, overwrite: true);

    private void Save(Preferences preferences, bool overwrite)
    {
        Directory.CreateDirectory(directory);
        string temporaryPath = SettingsPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(preferences));
            File.Move(temporaryPath, SettingsPath, overwrite);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    public static bool IsSettingsError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or XmlException;
}
