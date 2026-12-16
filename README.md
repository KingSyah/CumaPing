# OnlyPing

A small, portable ping monitor for Windows, with multiple targets, a live latency chart, a system tray widget, and an English / Indonesian interface. Written in C# with Windows Forms.

![ ](https://github.com/KingSyah/CumaPing/blob/14e1d676a6f72880371b354e2cb52a7d723635ed/Screenshot.png)    

## Features

- Save favorite targets and ping one or several at once, one tab per target
- Switch any tab between console output and a live latency chart
- Statistics per tab: sent, received, loss, min / avg / max
- Normal and Mini layouts, plus full screen
- System tray widget in three sizes
- English and Indonesian (Bahasa Indonesia)
- Portable: no installer, settings are stored next to the app

## Requirements

Windows 10 or 11 with .NET Framework 4.x (included with Windows).

## Getting Started

### Build from source

1. Download or clone this repository.
2. Double-click `build.bat`. It uses the C# compiler that ships with Windows, so you do not need Visual Studio or the .NET SDK.
3. Run `app\OnlyPing.exe`.

Optional: run `tools\Buat-Shortcut.bat` to create a desktop shortcut.

## How to Use

### Choose a language

Click the **flag button** in the top bar and pick **English** or **Bahasa Indonesia**. Restart the app when asked. If the tray widget is open, close and reopen it too.

### Ping a host

1. Under **ADD FAVORITE**, type a name (optional) and a host or IP address.
2. Click **Save** to keep it, or **Ping** to save it and start right away.
3. To ping saved targets, select them in the list and click **Ping**, or click **All**.
4. Click **Stop** to stop pinging.

**Packets** sets how many pings are sent per run (default 4). Tick **Repeat** to keep pinging until you stop it, like `ping -t`.

### View the chart

Click the **⌖** icon on a tab, or right-click the tab, to switch between text and chart. The chart shows the last 60 successful replies and needs at least two of them to appear.

### Work with results

Right-click the console to **Copy all**, **Clear**, **Restart ping** or **Stop**. Click **✕** on a tab to close it.

### Use the tray widget

Click **Widget** in the top bar. Right-click the tray icon to change the target, start or stop monitoring, show or hide the panel, or change the widget size.

| Status | Meaning |
|---|---|
| **GOOD** | Latency up to 100 ms |
| **SLOW** | Latency 101–250 ms, or some packet loss |
| **BAD** | Latency over 250 ms, high packet loss, or a failed ping |
| **OFFLINE** | Three or more failures in a row |

## Keyboard Shortcuts

| Key | Action |
|---|---|
| `F5` | Ping the selected favorites |
| `F10` | Show or hide the top bar (Mini layout) |
| `F11` | Toggle full screen |
| `Esc` | Exit full screen |
| `Enter` (host field) | Save and ping |
| `Delete` (favorites list) | Remove the selected favorite |

## Command Line Options

```bat
OnlyPing.exe 1.1.1.1            Ping a host right away
OnlyPing.exe --mini             Start in Mini layout
OnlyPing.exe --normal           Start in Normal layout
OnlyPing.exe --start-pings      Ping all favorites on launch
OnlyPing.exe --fullscreen       Start in full screen
OnlyPing.exe --widget [host]    Start the tray widget only
OnlyPing.exe --selftest         Run an automatic test, then close
OnlyPing.exe --help             Show help
```

## Project Structure

```
OnlyPing/
├── build.bat      Build script
├── app/           Built executable and settings files
├── src/           C# source code
├── assets/        Icon and application manifest
└── tools/         Unblock, shortcut and self-test scripts
```

## Troubleshooting

- **Windows or your antivirus blocks the app.** The executable is not code-signed. Build it yourself, or run `tools\Buka-Blokir-dan-Build.bat` to unblock the files and rebuild.
- **Requests time out.** The target or your network may block ICMP. Try another host, such as `8.8.8.8`.
- **The app closes unexpectedly.** Check `%TEMP%\onlyping-error.txt`.
- **The widget does not appear.** Look for its icon in the hidden area of the system tray.

## Author

© KingSyah. See [CHANGELOG.md](CHANGELOG.md) for version history.
