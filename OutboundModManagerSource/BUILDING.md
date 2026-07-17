# Building Outbound Mod Manager from Source

This document explains how to reproduce the Windows build of Outbound Mod Manager from the source project included with this release.

## Project overview

Outbound Mod Manager is a Windows Presentation Foundation (WPF) application written in C# and targeting `.NET 8` for Windows.

The project does not contain or redistribute Outbound, BepInEx, Nexus Mods content, or any third-party mod DLLs. At runtime, the optional **Install BepInEx** button downloads the pinned, Outbound-compatible BepInEx package directly from the official BepInEx build server:

```text
https://builds.bepinex.dev/projects/bepinex_be/755/
BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.755+3fab71a.zip
```

The only NuGet dependency used by the application is:

```text
SharpCompress 0.49.1
```

SharpCompress provides support for reading ZIP, 7z, RAR, TAR, GZip, BZip2, XZ, LZip, Zstandard, ARC, and ARJ archives.

## Source layout

```text
OutboundModManager/
├── Assets/
│   ├── OutboundModManager.ico
│   └── OutboundModManagerIcon.png
├── App.xaml
├── App.xaml.cs
├── AssemblyInfo.cs
├── MainWindow.xaml
├── MainWindow.xaml.cs
├── OutboundModManager.csproj
├── README.md
└── BUILDING.md
```

Generated `bin` and `obj` directories are not required and should not be included in a source release.

## Prerequisites

Building requires:

1. Windows 10 or Windows 11, 64-bit.
2. The .NET 8 SDK—not only the .NET Desktop Runtime.
3. Internet access during the first restore so NuGet can download SharpCompress.
4. PowerShell, Windows Terminal, or another command prompt capable of running the `dotnet` CLI.

Visual Studio is optional. If Visual Studio is used, install the **.NET desktop development** workload.

Confirm that the SDK is installed:

```powershell
dotnet --info
```

The output should list a `.NET SDK` version of `8.0` or newer. Newer SDKs can build this `net8.0-windows` project as long as the .NET 8 targeting pack is available.

## Obtain the source

Extract the source archive to a normal writable directory. Do not build directly inside a ZIP viewer.

For example:

```text
C:\Modding\OutboundModManagerSource
```

Open PowerShell in the directory containing `OutboundModManager.csproj`:

```powershell
Set-Location "C:\Modding\OutboundModManagerSource"
```

## Restore dependencies

Restore the NuGet dependency recorded in the project:

```powershell
dotnet restore .\OutboundModManager.csproj
```

This downloads SharpCompress from the configured NuGet source. No Outbound or BepInEx files are required to compile the manager.

## Build a development copy

Build the application in Debug configuration:

```powershell
dotnet build .\OutboundModManager.csproj -c Debug
```

The executable is created under:

```text
bin\Debug\net8.0-windows\OutboundModManager.exe
```

This build is framework-dependent and expects a compatible .NET Desktop Runtime on the computer where it runs.

## Run from source

Run the application through the .NET CLI:

```powershell
dotnet run --project .\OutboundModManager.csproj
```

Alternatively, start the generated executable from `bin\Debug\net8.0-windows`.

The manager can be opened without Outbound installed. Features that modify the game require selecting a valid directory containing `Outbound.exe`.

## Build a normal Release copy

For a framework-dependent Release build:

```powershell
dotnet build .\OutboundModManager.csproj -c Release
```

The output is placed under:

```text
bin\Release\net8.0-windows
```

This directory contains the application and its dependency files. Distributing only the EXE from this particular output is not sufficient.

## Publish the Nexus release

The Nexus release is published as a self-contained, Windows x64, single-file executable. This bundles the .NET runtime and managed dependencies so players do not need to install .NET separately.

From the project directory, run:

```powershell
dotnet publish .\OutboundModManager.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o .\NexusRelease
```

The distributable executable is then:

```text
NexusRelease\OutboundModManager.exe
```

A self-contained executable is substantially larger than the development EXE because it includes the Windows .NET runtime. This is expected.

The release is specific to 64-bit Windows. A different runtime identifier would be required for another operating system or processor architecture, but WPF itself is Windows-only.

## Test the published build

Before packaging:

1. Run `NexusRelease\OutboundModManager.exe`.
2. Confirm that the window icon and interface load correctly.
3. Confirm that the correct Outbound directory is detected, or select one manually.
4. Verify that the installed-mod list opens without errors.
5. Test archive installation with a harmless local test package if desired.
6. Close Outbound before testing enable, disable, update, or uninstall actions.

For the strongest reproduction test, run the published EXE on a Windows computer that does not have the .NET 8 Desktop Runtime installed. A properly self-contained publish should still start.

## Create the Nexus download ZIP

Copy the player README beside the published executable:

```powershell
Copy-Item .\README.md .\NexusRelease\README.md -Force
```

Create the upload archive:

```powershell
Compress-Archive `
  -Path .\NexusRelease\OutboundModManager.exe, .\NexusRelease\README.md `
  -DestinationPath .\OutboundModManager-v0.1.0.zip `
  -Force
```

The resulting player download contains only:

```text
OutboundModManager.exe
README.md
```

Do not put the source ZIP or another archive inside this player ZIP. Nested archives can interfere with Nexus Mods security scanning.

## Create a separate source-code ZIP

Nexus reviewers or users who want to audit the application can be given a separate source archive. From the directory above the project, include the source and documentation but exclude generated output:

```powershell
$sourceFiles = @(
  "Assets",
  "App.xaml",
  "App.xaml.cs",
  "AssemblyInfo.cs",
  "MainWindow.xaml",
  "MainWindow.xaml.cs",
  "OutboundModManager.csproj",
  "README.md",
  "BUILDING.md"
)

Compress-Archive `
  -Path $sourceFiles `
  -DestinationPath .\OutboundModManager-v0.1.0-source.zip `
  -Force
```

If this command is run outside the project directory, adjust the paths accordingly.

## Reproducibility and security notes

- The source contains no private API keys, Nexus credentials, signing certificates, or passwords.
- The application does not scrape Nexus Mods or automatically download Nexus-hosted mods.
- Players manually download mods and provide the archive or DLL to the manager.
- BepInEx is fetched only when the player selects **Install BepInEx**.
- The BepInEx URL is pinned in `MainWindow.xaml.cs` so the exact downloaded build can be reviewed.
- Mod archives are treated as untrusted input. Extracted paths are normalized and checked to prevent an archive from writing outside its assigned destination.
- Installed-file records are stored under the selected game's `BepInEx/.outbound-mod-manager` directory.
- Disabling a managed mod changes `.dll` to `.dlldisable`; enabling it restores the `.dll` extension.

## Troubleshooting build failures

### `dotnet` is not recognized

Install the .NET 8 SDK and open a new terminal window. Installing only the runtime is insufficient for building.

### SharpCompress restore fails

Confirm internet access and that NuGet is reachable, then run:

```powershell
dotnet nuget list source
dotnet restore .\OutboundModManager.csproj --force
```

### WPF or Windows targeting errors

Build on Windows and confirm that the project still targets:

```xml
<TargetFramework>net8.0-windows</TargetFramework>
<UseWPF>true</UseWPF>
```

If using Visual Studio, install the **.NET desktop development** workload.

### The published folder contains extra files

Verify that `PublishSingleFile=true` was included. The file uploaded to Nexus should be the executable under `NexusRelease`, not the ordinary `bin/Release` executable.

### Windows SmartScreen appears

An unsigned community executable may receive a SmartScreen reputation warning even when built from this source. Code signing and SmartScreen reputation are separate from whether the source builds successfully.
