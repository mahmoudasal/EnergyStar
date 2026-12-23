# EnergyStar

EnergyStar is a terrible* Windows application that leverages [Windows EcoQoS API](https://devblogs.microsoft.com/performance-diagnostics/introducing-ecoqos/) to throttle any inactive user process and background applications to improve system thermal and battery life, similar to the process management strategy on modern Apple macOS releases.

## See It In Action

![Battery stat on Z13](https://pbs.twimg.com/media/FY5oAiFVQAAlR5d?format=png&name=medium)

*: By saying _terrible_, I mean currently there are a few known limitations on track to be addressed. See below.

## Known Limitations

* System processes (which is Session 0) do not get throttled, except for a fixed list of background services if you turn that on. Windows does not let any program slow down Microsoft Defender and the kernel.

## Usage

Download the release binary and double click `EnergyStar.exe`

Windows 11 is required. The program is a single native executable and does not need the .NET runtime.

Closing the window leaves EnergyStar running in the tray, as a leaf icon that is gray while nothing is slowed down. Windows 11 may put it behind the `^` arrow; drag it to the taskbar to keep it visible. Click it to open the window, or right-click it for a menu.

* **Pause** puts the settings of slowed down apps back to what they were, until you choose **Resume**.
* **Slow down apps only on battery** is on by default, so EnergyStar waits while the computer is plugged in.
* **Turn off CPU turbo on battery** is on by default. It sets the maximum processor state on battery of the current power plan to 99%, and puts it back when you plug in, pause or exit. If EnergyStar is killed, that happens the next time it starts.
* **Also slow down Windows services** covers services that only work in the background, such as the search index, Windows Update, diagnostics and app updaters. Services for sound, network, input and security stay at full speed. Windows asks for administrator rights once each time EnergyStar starts, and a second `EnergyStar.exe` does the work until you exit.
* **Start with Windows** starts this copy of `EnergyStar.exe` in the tray when you sign in, so put it in a permanent place first.
* **App list** holds three lists. Pick a running app or type a file name, in which `*` and `?` are wildcards, such as `adobe*`. A list also covers everything that its apps start.
  * **Never slow down or freeze** wins over the other two.
  * **Always slow down** also works while plugged in. The app you are using still runs at full speed.
  * **Freeze on battery** completely stops apps that have been in the background for 5 to 10 minutes. They wake when you switch to them, plug in, pause or exit, or choose **Wake frozen apps** in the menu of the tray icon. A frozen app does not sync, play sound, show notifications or react to its own tray icon, and can lose network connections. Do not freeze apps with global hotkeys, or that other programs talk to. EnergyStar refuses the ones known to hang other programs, such as OneDrive and Google Drive.
* **Work services** stops the services of SOLIDWORKS Electrical, Flow Simulation, Visualize, the SOLIDWORKS license server, their SQL Server, and GameLoop, and starts them again. Windows asks for administrator rights each time. Close those programs first. Restarting Windows also starts the services.
* **Battery drain** is calculated from the remaining energy while on battery. To see what EnergyStar saves, compare the averages with it active and paused, doing similar things at the same screen brightness. They cover the time since EnergyStar started.
* **Battery care plan** reminds you to plug in and unplug at certain charge levels. EnergyStar cannot start or stop charging itself, because Windows has no function for that. **Guide** explains the plans, how to make a battery last, and how to turn on the charge limit of HP business laptops.

**Exit** in the menu, `EnergyStar.exe --stop`, and Ctrl+C in the console build undo all changes and close EnergyStar. Ending the process from the Details tab of Task Manager does not.

## Building

EnergyStar is compiled with .NET Native AOT. You need the .NET 10 SDK, and Visual Studio 2022 or later (or its Build Tools) with the "Desktop development with C++" workload.

```powershell
# The .NET linker lookup needs vswhere.exe on the PATH
$env:Path += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"

# No console window; use "-c Release" for a console build that logs what it does
dotnet publish EnergyStar\EnergyStar.csproj -c ReleaseInvisible -r win-x64
```

The result is `EnergyStar\bin\ReleaseInvisible\net10.0-windows\win-x64\publish\EnergyStar.exe`. For `win-arm64`, the MSVC ARM64 build tools are needed as well.

## License

Dual licensed: MIT License with Microsoft exemptions.
