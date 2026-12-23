# EnergyStar

EnergyStar is a terrible* Windows application that leverages [Windows EcoQoS API](https://devblogs.microsoft.com/performance-diagnostics/introducing-ecoqos/) to throttle any inactive user process and background applications to improve system thermal and battery life, similar to the process management strategy on modern Apple macOS releases.

## See It In Action

![Battery stat on Z13](https://pbs.twimg.com/media/FY5oAiFVQAAlR5d?format=png&name=medium)

*: By saying _terrible_, I mean currently there are a few known limitations on track to be addressed. See below.

## Known Limitations

* Throttle is always engaged regardless of power scheme and power source.
* System processes (which is Session 0) do not get throttled. Currently there are some assumption that non-user processes know what they are doing.
* Process exemption list is not user configurable.

## Usage

Download the release binary and double click `EnergyStar.exe`

Windows 11 is required. The program is a single native executable and does not need the .NET runtime.

To stop it, run `EnergyStar.exe --stop`, or press Ctrl+C in the console build. This puts the priority and power settings of throttled processes back to what they were. Ending it from Task Manager does not.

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
