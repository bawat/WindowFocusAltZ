# WindowRestore

**Restore previous window z-order states with a single hotkey.**

A lightweight C# system tray application that continuously tracks window stacking order and allows you to undo accidental focus changes.

## Features

- 🔄 **Instant window order restoration** - Press Alt+Z to undo window focus changes
- 📚 **History tracking** - Maintains up to 20 previous window states
- ⚡ **No flicker** - Windows reorder smoothly without refocusing
- 🎯 **Smart filtering** - Ignores system windows, tooltips, and menus
- 🪶 **Lightweight** - Runs silently in system tray

## Quick Start

### 1. Install .NET 8.0 SDK
Download and install: https://dotnet.microsoft.com/download/dotnet/8.0

### 2. Build
- **Easy way:** Double-click `build.bat`
- **Command line:** `dotnet build -c Release`

### 3. Run
- **Easy way:** Double-click `run.bat`
- **Direct:** `bin\Release\net8.0-windows\WindowRestore.exe`

The app runs in your system tray (bottom-right taskbar).

### 4. Test
1. Open 3 windows (Notepad, Chrome, File Explorer)
2. Click between them to change order
3. Press **Alt+Z** to restore previous order ✨

## Usage

### Example Scenario

You have 3 File Explorer windows carefully arranged in front of Chrome. You accidentally click Chrome, bringing it to the front.

**Solution:** Press **Alt+Z** and all 3 Explorer windows instantly return to their exact previous positions in front of Chrome.

### Hotkeys

| Hotkey | Action |
|--------|--------|
| **Alt+Z** | Restore previous window order |
| **Ctrl+Shift+Z** | Show debug information |
| **Ctrl+Alt+D** | Toggle debug logging |

### System Tray Menu

Right-click the tray icon to access:
- Restore Previous Order
- Show Debug Info
- Turn Logging On/Off (disabled by default)
- Open Log File
- About
- Exit

## How It Works

1. **Continuous Tracking**: Monitors window focus changes via Windows event hooks
2. **Snapshot Capture**: Saves window z-order whenever focus changes
3. **Stack-Based History**: Maintains chronological history (newest first)
4. **Smart Restore**: Uses `SetWindowPos` to reorder windows relative to each other

## Technical Details

- **Language**: C# (.NET 8.0)
- **Architecture**: Windows Forms with P/Invoke for Win32 APIs
- **Window APIs**: `SetWinEventHook`, `EnumWindows`, `SetWindowPos`
- **Max History**: 20 snapshots (configurable)
- **Logging**: Disabled by default for performance

## Requirements

- Windows 10 or later
- .NET 8.0 Runtime (or SDK for building)

## Run on Startup

To start WindowRestore automatically with Windows:

1. Press `Win+R`, type `shell:startup`, press Enter
2. Create a shortcut to `WindowRestore.exe` in this folder
3. Done! ✅

## Building from Source

```bash
# Clone or download the project
cd WindowRestore

# Build release version
dotnet build -c Release

# Output location
bin\Release\net8.0-windows\WindowRestore.exe
```

## Configuration

Edit `WindowRestoreApp.cs` to customize:

```csharp
// Maximum snapshots to keep
maxSnapshots: 20

// Logging enabled by default
enabled: false

// Cooldown after tray interaction (milliseconds)
5000
```

## Troubleshooting

### Application won't start
- Ensure .NET 8.0 Runtime is installed
- Check Task Manager for existing `WindowRestore.exe` processes

### Hotkeys not working
- Check if another application is using Alt+Z
- Use the right-click menu as an alternative

### Restore doesn't work
- Enable logging via tray menu: "Turn Logging On"
- Open log file and check for SetWindowPos results
- Ensure windows haven't been closed since snapshot

## Known Limitations

- Only tracks top-level application windows
- Doesn't restore minimized/maximized states
- Requires windows to still exist for restore
- 5-second cooldown after restore to prevent capture loops

## License

Free to use and modify.

## Credits

Built with:
- C# and .NET 8.0
- Windows Forms
- Win32 API via P/Invoke
