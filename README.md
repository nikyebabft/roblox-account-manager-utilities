# Roblox Account Manager Utilities

This is a Windows fork of [Roblox Account Manager](https://github.com/ic3w0lf22/Roblox-Account-Manager). It keeps the original compact interface and adds local tools for running several Roblox accounts together.

## What changed

- Fixed authentication ticket requests after Roblox began rejecting the old request format with HTTP 415.
- Fixed multi-instance mutex handling so one failed attempt does not break later launches.
- Added Server Sync. Pick an account already in a game and send the checked accounts to the same place and job ID.
- Added Persistence Follow. A selected queen account is watched every five seconds, and checked worker accounts follow when the queen changes places or servers.
- Server Sync checks current Roblox client logs first. Authenticated Roblox Presence is used when the logs do not contain a current session.
- Worker accounts are launched in parallel with a short stagger.
- Added local process controls, instance limits, minimization, and presence-based relaunching.
- Kept the original account list, popup settings window, dark theme, and branding.
- Removed Nexus, the Lua client, executor hooks, WebSocket control, the HTTP account-control server, and remote command handling.
- Disabled automatic executable updates. Builds stay on the version the user installed.

## Privacy

Account cookies stay in `AccountData.json`. The normal storage modes encrypt that file. The application sends account cookies to Roblox domains when it needs to authenticate an account, request a ticket, or use an account feature.

The fork has no telemetry, analytics, remote-control listener, or cookie export API. Server Sync reads Roblox log files on the same PC and uses Roblox Presence. It does not upload Roblox logs.

Personal runtime files are excluded by `.gitignore`, including account data, settings, recent games, browser configuration, proxies, dumps, logs, and local backups. Do not add those files to a release archive.

See [PRIVACY.md](PRIVACY.md) for the full data and network list.

## Features

- Launch several managed accounts with configurable timing.
- Join a place, public server job, private server, or followed user.
- Send selected accounts to the server used by another managed account.
- Follow a queen account across place and job changes.
- Minimize or close local Roblox processes.
- Set a local instance limit and automatically minimize new clients.
- Relaunch selected accounts after they leave a game.
- Store account data with Windows or password-based encryption.

## Don't trust us? Build it yourself

Building from source is the best way to know which code produced the executable.

### Requirements

- Windows 10 or 11
- [Visual Studio 2022 Community](https://visualstudio.microsoft.com/vs/community/)
- The **.NET desktop development** workload
- The **.NET Framework 4.7.2 targeting pack** individual component
- Git

### Visual Studio steps

1. Clone your fork or download the source ZIP from GitHub.
2. Open `RBX Alt Manager.sln` in Visual Studio 2022.
3. Allow Visual Studio to restore the NuGet packages. If restore does not start, right-click the solution and select **Restore NuGet Packages**.
4. Set **Solution Configuration** to `Release`.
5. Set **Solution Platform** to `x86`.
6. Open the **Build** menu and select **Rebuild Solution**.
7. Find the executable at `build\Release\Roblox Account Manager.exe`.

### Command-line build

Open **Developer PowerShell for VS 2022** in the repository folder and run:

```powershell
nuget restore "RBX Alt Manager.sln"
msbuild "RBX Alt Manager.sln" /t:Rebuild /p:Configuration=Release /p:Platform=x86 /m
```

If `nuget` is unavailable, open the solution once in Visual Studio and restore packages there. The same output path is used for both build methods.

### Clean-build check

Use a fresh clone for a trust check. Confirm that it contains no `AccountData.json`, `RAMSettings.ini`, `AccountDumps`, log files, or prebuilt executable copied from another installation. Build the `Release | x86` target and run the executable from `build\Release`.

## Usage notes

Enable Multi Roblox and start Account Manager before Roblox. Roblox can hold the singleton mutex if a player or tray process is already running.

For Server Sync, open Account Control, select the account already in the destination server, check the target accounts, and press the join button. Persistence Follow uses the same queen and worker selection.

## Attribution and license

This project is based on Roblox Account Manager by ic3w0lf22 and its contributors. The original Git history is kept so authorship remains visible.

The project is licensed under GNU GPL v3.0. See [LICENSE](LICENSE).

Roblox is a trademark of Roblox Corporation. This project is independent from Roblox Corporation.

## Support

Use the Discord button in the application or join [the support server](https://discord.gg/pccY2JkndT).
