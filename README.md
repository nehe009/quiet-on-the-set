# Quiet on the Set

A Windows tray utility that limits the master volume of the default multimedia output. It follows changes to the default output, including USB and Bluetooth devices, and resumes monitoring when an output becomes available.

The release target is Windows 10 (22H2) and Windows 11 on x64. The self-contained Windows package includes the .NET runtime.

## Use

1. Start `QuietOnTheSetUI.exe` and choose a maximum on the slider.
2. Leave both password fields empty or enter the same password in both fields. Select **Lock**.
3. To change the limit or exit, unlock the app first. If you set a password, enter it in both fields and select **Unlock**.
4. Close or minimize the window to leave it running in the tray. Double-click the icon or select **Show** to reopen it.

The app corrects volume changes after Windows applies them. The limit applies while the app is running. A password controls unlocking from the app and is stored as a salted verifier. New preferences are saved in `%LOCALAPPDATA%\QuietOnTheSetUI\settings.json`. On first launch, the app imports compatible legacy preferences from that folder when available. The legacy configuration file is retained.

### Command-line arguments

Options apply to the current launch. The same options may be written bare or prefixed with `-`, `--` or `/`.

| Argument | Effect |
| --- | --- |
| `lock` | Start with the volume limit locked. |
| `maxvol=50` | Set the maximum to 50% for this launch. To save a new maximum, choose it with the slider and lock it. |
| `min` | Start in the tray. |
| `quiet` | Suppress tray balloons for this launch. |

```powershell
.\QuietOnTheSetUI.exe -lock -maxvol=40 -min -quiet
```

## Build and test

Use the .NET 10 SDK. On Windows, run these commands from the repository root.

```powershell
dotnet build QuietOnTheSetUI/QuietOnTheSetUI.sln -c Release
dotnet test QuietOnTheSet.Tests/QuietOnTheSet.Tests.csproj -c Release
dotnet publish QuietOnTheSetUI/QuietOnTheSetUI.csproj -c Release -r win-x64 --self-contained -o artifacts/win-x64
```

To build an installer from the published output, compile `innosetup.iss` with Inno Setup 6.3 or newer. The setup executable is placed in `artifacts/installer`.

For release validation, run the published app on Windows 10 and Windows 11 and check that it:

- Reduces a volume above the limit on lock and after later changes, while leaving lower volumes alone.
- Follows a change of default output and recovers after unplugging or reconnecting the only output.
- Starts in the tray with `min`, preserves the saved lock state, and applies a temporary cap with `lock maxvol=40`.
- Restores the saved maximum after unlocking a temporary cap and restarting without arguments.
- Updates the displayed level after a correction, restores the window from the tray, and exits after unlocking.
- Starts on the next sign-in when enabled, and restores preferences after a restart.
- Shows startup as disabled after moving the portable app to a new directory. Uninstalling an installed copy preserves startup registration for a separate portable copy.

Based on [Quiet on the Set by Troy Larson](https://github.com/troylar/quiet-on-the-set) and the [fork by RenOfHeavens](https://github.com/RenOfHeavens/quiet-on-the-set). Distributed under the [MIT license](LICENSE).
