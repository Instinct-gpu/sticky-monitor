# Sticky Monitor

Sticky Monitor is a native Windows desktop utility that lets you mark specific displays as "sticky" so windows on those displays stay visible across virtual desktop switches.

Windows does not support true per-monitor virtual desktops, so this app simulates the behavior by pinning windows and reapplying sticky state when needed.

## Who this is for

Sticky Monitor is useful if you:

- keep chat, dashboards, docs, or media on one display
- switch virtual desktops often
- want one monitor to stay constant while other monitors follow normal desktop behavior

## What it does

- shows your monitor layout in the same relative arrangement as Windows
- lets you mark monitors as pinned/sticky
- keeps eligible windows on those monitors visible across desktops
- supports automatic mode and manual apply mode
- runs as a tray app with optional launch at login

## Requirements

- Windows 10 version 2004 or newer
- multiple monitors recommended
- works best with normal desktop applications

## Build requirements

To compile from source on another Windows PC, install:

- .NET 8 SDK

Then make sure this command works in a normal terminal:

- `dotnet --version`

Node.js is only needed if you want to regenerate the icon assets locally.

## Compatibility

The package includes helper support for current mainstream Windows desktop builds:

- `VirtualDesktop.exe` for Windows 10 2004 through 22H2
- `VirtualDesktop11.exe` for earlier Windows 11 builds
- `VirtualDesktop11-24H2.exe` for Windows 11 24H2 and newer

This improves compatibility across current Windows 10 and Windows 11 builds, but it is still not possible to guarantee identical behavior on every machine or future Windows update. Virtual desktop behavior depends on Windows internals and some apps resist manipulation.

## Quick Start

### Option 1: Portable

Use this if you want to run it without installing:

- open `packages\StickyMonitor-Portable\`
- run `StickyMonitor.App.exe`

Or share:

- `packages\StickyMonitor-Portable.zip`

### Option 2: Per-user install

Use this if you want a Start Menu shortcut and a normal installed location:

- open `packages\StickyMonitor-Installer\`
- right-click `install-package.ps1`
- run with PowerShell

This installs to:

- `%LocalAppData%\Programs\StickyMonitor`

And creates:

- a Start Menu shortcut for `Sticky Monitor`

No admin rights are required.

## How to use

1. Start the app.
2. Select a monitor in the layout.
3. Turn the monitor on as pinned/sticky.
4. Use either:
   - `Auto` mode to keep sticky monitors enforced automatically
   - `Manual` mode to apply sticky behavior only when you press `Apply Now`

## Launch At Login

If enabled, Sticky Monitor starts minimized to the tray when you sign in.

## What counts as a sticky monitor

When a monitor is marked sticky:

- windows on that monitor are pinned across virtual desktops when possible
- windows moved onto that monitor inherit sticky behavior
- windows moved off that monitor return to normal behavior

## Known limitations

- Windows does not expose true per-monitor virtual desktops
- elevated apps may not be controllable from a non-elevated app
- fullscreen, cloaked, shell-managed, or protected windows may be ignored
- some applications behave differently from normal desktop windows
- behavior can vary across Windows 10 and Windows 11 builds

## If something looks wrong

Try this first:

- close and reopen the app
- toggle the affected monitor off and back on
- switch between `Auto` and `Manual`
- in `Manual` mode, press `Apply Now`

If the app starts but appears slow right after sign-in, wait a moment and reopen it from the tray. Monitor and desktop state are now loaded in a more startup-safe way, but Windows sign-in timing can still vary by machine.

## Build from source

```powershell
cd sticky-monitor
dotnet publish src/StickyMonitor.App/StickyMonitor.App.csproj -c Release -r win-x64 --self-contained true -o dist/app
```

Or, if you prefer the npm wrapper:

```powershell
cd sticky-monitor
npm run build
```

## Create packages

```powershell
cd sticky-monitor
npm run package
```

This creates:

- `packages\StickyMonitor-Portable\`
- `packages\StickyMonitor-Portable.zip`
- `packages\StickyMonitor-Installer\`

## Regenerate icons

Only needed if you want to rebuild the packaged icon assets:

```powershell
cd sticky-monitor
npm install
npm run build:with-icons
```

## Source layout

- `src\StickyMonitor.App\` - native WPF app
- `vendor\` - virtual desktop helper binaries
- `scripts\` - build and packaging scripts
- `packages\` - generated distributable outputs
