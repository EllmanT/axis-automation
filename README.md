# axis-automations

## RevAccountingLauncher

Small **.NET console** utility that:

1. Starts **revAccounting** from a configured `.exe` path using **Run as administrator** (UAC prompt).
2. Uses **FlaUI (UIA3)** to wait for a login window and fill **email** and **password**, then submits (Login button or Enter).

### Prerequisites

- Windows and [.NET SDK](https://dotnet.microsoft.com/download) **7.0 or later** (projects target **`net7.0-windows`** so they build with Visual Studio / the SDK that ships .NET 7, avoiding NETSDK1045 if you do not have the .NET 10 SDK). Optional: install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and change all `TargetFramework` values back to `net10.0-windows` if you prefer.
- revAccounting installed locally; you need the **full path** to its executable.

### Configuration

1. Copy [`RevAccountingLauncher/appsettings.local.example.json`](RevAccountingLauncher/appsettings.local.example.json) to `RevAccountingLauncher/appsettings.local.json` (same folder as `appsettings.json`).
2. Edit `appsettings.local.json`:
   - Set **`ExecutablePath`** to your real revAccounting `.exe`.
   - Set **`Email`** and **`Password`** (your login).
3. **`appsettings.local.json` is gitignored** — do not commit secrets.

You can put **`Email`** and **`Password`** in `appsettings.json` instead if you prefer; avoid committing real passwords to a shared repo.

**Important:** **`Email`** / **`Password`** are what get typed into the app. **`EmailFieldName`** / **`PasswordFieldName`** are optional UI Automation labels from Inspect (to find controls)—they are **not** your account credentials.

### Side-by-side layout

When **`ArrangeSideBySide`** is `true` (default), the launcher tries to put your **console on the left half** of the monitor and **revAccounting on the right half** once its login window appears (uses the monitor nearest the console). Set it to **`false`** to skip resizing.

### Projects

| Project | Role |
|--------|------|
| **`RevAccountingLauncher.Core`** | Shared logic: options, elevated start, FlaUI login automation, window helpers. |
| **`RevAccountingLauncher`** | Console app that reads **email/password from configuration** only. |
| **`Launcher`** (`Launcher/Launcher/Launcher/`) | Visual Studio console app: **prompts for email and password**, tiles console left / app right, same automation as above. Open [`Launcher/Launcher/Launcher.sln`](Launcher/Launcher/Launcher.sln). |

### Launcher (interactive Visual Studio project)

1. Open [`Launcher/Launcher/Launcher.sln`](Launcher/Launcher/Launcher.sln) in Visual Studio.
2. Edit [`Launcher/Launcher/Launcher/appsettings.json`](Launcher/Launcher/Launcher/appsettings.json) — set **`ExecutablePath`** (and optional UIA field hints). Leave **`Email`** / **`Password`** empty to force typing at the prompt, or set defaults (Enter accepts default).
3. Run **Launcher** (prefer **Run as administrator** if revAccounting is elevated). After launch, watch **revAccounting on the right** while the console logs each step on the left.

```powershell
cd "Launcher\Launcher\Launcher"
dotnet run
```

### Visible automation

**`PauseBetweenUiStepsMilliseconds`** (default `1000` in code; sample uses `1200` in `appsettings.json`) adds pauses after launch and between bringing the window forward, typing email, typing password, and submitting—so you can watch revAccounting while it runs. Set it to **`0`** when you want the fastest path.

Optional keys (see [`RevAccountingLauncher/appsettings.json`](RevAccountingLauncher/appsettings.json)):

- **`EmailFieldAutomationId` / `PasswordFieldAutomationId`** — from Inspect.exe or **Accessibility Insights for Windows** when automatic field detection fails.
- **`EmailFieldName` / `PasswordFieldName`** — UIA **Name** property match.
- **`LoginWindowTitleContains`** — substring of the login window title if it is not picked automatically.
- **`LaunchElevated`** — when `true`, starts with UAC (`runas`). Set `false` if the app does not require Administrator or for easier testing (see troubleshooting below).

### UI Automation discovery

If the app logs that it could not find login fields:

1. Open revAccounting manually.
2. Run **Accessibility Insights** or **Inspect.exe** (Windows SDK) and hover the email/password boxes.
3. Note **AutomationId** or **Name** and add them to `appsettings.local.json`.

### App never appears / timeout waiting for process

If the console moves left but revAccounting never shows:

1. **Approve UAC** when `LaunchElevated` is `true`.
2. Confirm **`ExecutablePath`** is the real `.exe` (check the shortcut target in Start Menu).
3. Set **`LaunchElevated`** to **`false`** in `appsettings.json` if the product does not need Administrator — avoids UAC and fixes cases where listing elevated processes failed before (now improved; non-elevated launch is still useful for testing).

### Elevation and automation

revAccounting is often started **elevated**. Windows usually blocks a **non-elevated** process from driving an elevated window with UI Automation. If typing does not appear in the app:

- Run **RevAccountingLauncher** from an elevated command prompt / Visual Studio **as Administrator**, or  
- Right‑click your terminal → **Run as administrator**, then `dotnet run`.

### Run

```powershell
cd RevAccountingLauncher
dotnet run
```

### Publish (optional)

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

Output is under `bin/Release/net7.0-windows/win-x64/publish/`. Copy `appsettings.json` and your **`appsettings.local.json`** next to `RevAccountingLauncher.exe`.

