# Quiet on the Set

A Windows tray utility that limits the master volume of the default multimedia output. It follows changes to the default output, including USB and Bluetooth devices, and resumes monitoring when an output becomes available.

The release target is Windows 10 (22H2) and Windows 11 on x64. The self-contained Windows package includes the .NET runtime.

## Use

1. Start `QuietOnTheSetUI.exe` and choose a maximum on the slider.
2. Leave both password fields empty or enter the same password in both fields. Select **Lock limit**.
3. To change the limit or exit, unlock the app first. If you set a password, enter it in both fields and select **Unlock**.
4. Close or minimize the window to leave it running in the tray. Double-click the icon or select **Open window** to reopen it.

Choose **English**, **Español**, or **Follow Windows** under **Preferences → Language**. The language changes immediately and is saved for the next launch.

Under **Preferences → Appearance**, choose **Light**, **Dark**, or **Follow Windows**. Use **Exit** and reopen the app to apply the chosen theme. The Windows high-contrast theme takes priority.

The app corrects volume changes after Windows applies them. The limit applies while the app is running. A password controls unlocking from the app and is stored as a salted verifier. New preferences are saved in `%LOCALAPPDATA%\QuietOnTheSetUI\settings.json`. On first launch, the app imports compatible legacy preferences from that folder when available. The legacy configuration file is retained.

### Output limits and tray status

Select **Output limit…** while unlocked to save a separate maximum for the output shown in the dialog. Clear **Set a separate limit for this output** and save to restore the general limit for that output. Windows can distinguish two outputs that have the same display name. A saved limit follows the Windows output that was selected when the dialog opened.

When locked, the app applies the active output's saved limit or falls back to the general slider limit. A temporary `maxvol` overrides both until you move the general slider. Hover over the tray icon or open its menu to see the active output, lock state, and applied limit. If Windows has no default multimedia output, the tray shows **No audio output**.

Enable **Hide Tray Icon** if you want the app to run in the background without a tray icon. Press **Ctrl+Alt+Shift+Q** to reopen the window. If Windows cannot register that shortcut, the app keeps the tray icon available.

### Time-based limits

While unlocked, open **Schedule…** to enable and configure **Morning**, **Afternoon**, and **Night** independently. Choose a 12-hour or 24-hour display and set a start, end, and maximum for each enabled period. For example, **22:00–06:00** and **10:00 PM–06:00 AM** cover the same overnight period. Changing the format preserves the times. The start is included and the end belongs to the next period or to the usual limit. Enabled periods must have different start and end times and cannot overlap.

When the app is locked, a scheduled maximum can lower the general, output-specific, or temporary command-line limit. A stricter limit already in effect still applies. During gaps or disabled periods, the app uses the usual limit. At a boundary, the app updates the cap and lowers the volume if needed. The tray shows the period when it determines the applied limit.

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

For the opt-in Windows audio probe, see [Windows audio diagnostics](DIAGNOSTICO-WINDOWS.md).
For installation, permissions, and testing of the managed Windows service, see [Managed mode](MODO-ADMINISTRADO.md).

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
- Applies different limits when switching between two saved outputs, falls back to the general limit on an unconfigured output, and updates the tray status at each switch.
- Hides the tray icon when requested, restores the window with Ctrl+Alt+Shift+Q, and retains the tray icon when the shortcut is unavailable.
- Applies a scheduled limit across midnight and restores the usual cap at the end of the period.
- Starts in the tray with `min`, preserves the saved lock state, and applies a temporary cap with `lock maxvol=40`.
- Restores the saved maximum after unlocking a temporary cap and restarting without arguments.
- Updates the displayed level after a correction, restores the window from the tray, and exits after unlocking.
- Starts on the next sign-in when enabled, and restores preferences after a restart.
- Shows startup as disabled after moving the portable app to a new directory. Uninstalling an installed copy preserves startup registration for a separate portable copy.

Based on [Quiet on the Set by Troy Larson](https://github.com/troylar/quiet-on-the-set) and the [fork by RenOfHeavens](https://github.com/RenOfHeavens/quiet-on-the-set). Distributed under the [MIT license](LICENSE).
