# Privacy and data handling

This page describes the data used by this fork and where it goes.

## Local files

The application can create these files beside the executable:

- `AccountData.json` contains account records and Roblox session cookies. Normal storage modes encrypt it.
- `RAMSettings.ini` and `RAMTheme.ini` contain application preferences.
- `RecentGames.json` and `FavoriteGames.json` contain place history and favorites.
- `BrowserConfig.json` and `proxies.txt` contain optional browser settings supplied by the user.
- `AccountDumps` contains account metadata only when the user runs the dump command.
- Local log files contain application events, usernames, place IDs, job IDs, process IDs, and error messages.

These paths are ignored by Git. They should also be removed from ZIP files and release folders before sharing.

## Roblox traffic

Roblox session cookies are attached to requests for Roblox account operations. The source uses Roblox-owned hosts for authentication, account settings, presence, game joining, users, friends, avatars, economy, thumbnails, and game data.

Server Sync reads current Roblox player logs from `%LOCALAPPDATA%\Roblox\logs`. It extracts a user ID, place ID, and job ID. The log files remain on the PC.

## Other network traffic

- GitHub is used for source links and optional dependency downloads. Automatic executable updates are disabled in this fork.
- `ip-api.com` is used by the server browser when region lookup is requested. It receives the Roblox server IP being looked up.
- `api.nopecha.com` is contacted only when a user configures the optional NopeCHA browser workflow. That service receives the supplied NopeCHA key and CAPTCHA task data.
- Microsoft download pages are used when a required runtime is missing.
- The Discord support button opens the invite URL in the default browser.

No analytics or telemetry service is included.

## Removed control surfaces

The Nexus subsystem, Lua control client, executor integration, WebSocket server, HTTP account-control server, external cookie endpoint, and arbitrary command bridge have been removed from the project.

## Before publishing or sharing a build

1. Build from a fresh clone.
2. Check the output folder for account data, settings, logs, dumps, browser configuration, and backup files.
3. Share the executable and required runtime files only.
4. Never post a Roblox cookie, authentication ticket, account-data file, or log that contains private account details.
