using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;

namespace WindowRestore
{
    /// <summary>
    /// Main application class with system tray and hotkey management
    /// </summary>
    public class WindowRestoreApp : Form, IDisposable
    {
        private const int HOTKEY_ID_RESTORE = 1;
        private const int HOTKEY_ID_DEBUG = 2;
        private const int HOTKEY_ID_TOGGLE_DEBUG = 3;

        private readonly NotifyIcon _trayIcon;
        private readonly WindowTracker _windowTracker;
        private readonly Logger _logger;
        private readonly Timer _captureTimer;
        private IntPtr _winEventHook;
        private NativeMethods.WinEventDelegate? _winEventDelegate;
        private DateTime _lastTrayInteraction = DateTime.MinValue;

        public WindowRestoreApp()
        {
            // Setup logger (disabled by default for performance)
            string logPath = Path.Combine(
                Path.GetDirectoryName(Application.ExecutablePath) ?? Environment.CurrentDirectory,
                "WindowRestore_Debug.log");

            _logger = new Logger(logPath, enabled: false);  // Default OFF
            _logger.Log("WindowRestoreApp: Initializing");

            // CRITICAL: Force handle creation BEFORE registering hotkeys
            // Without this, hotkey messages won't be delivered!
            var handle = this.Handle;  // Forces handle creation
            _logger.Log($"Form handle created: {handle}");

            // Initialize window tracker
            _windowTracker = new WindowTracker(maxSnapshots: 20, _logger);

            // Setup window event hook
            SetupWindowEventHook();

            // Setup backup timer (500ms)
            _captureTimer = new Timer { Interval = 500 };
            _captureTimer.Tick += (s, e) =>
            {
                try
                {
                    // Skip capture for 5 seconds after tray interaction or restore
                    if ((DateTime.Now - _lastTrayInteraction).TotalMilliseconds < 5000)
                    {
                        _logger.Log("CaptureTimer: Skipped (recent tray interaction)");
                        return;
                    }

                    _windowTracker.CaptureSnapshot();
                }
                catch (Exception ex)
                {
                    _logger.LogException("CaptureTimer", ex);
                }
            };
            _captureTimer.Start();

            // Setup system tray icon
            _trayIcon = new NotifyIcon
            {
                Text = "WindowRestore - Press Alt+Z to restore",
                Visible = true,
                ContextMenuStrip = CreateContextMenu()
            };

            // Track tray interactions to prevent snapshot capture during menu navigation
            _trayIcon.MouseDown += (s, e) =>
            {
                _lastTrayInteraction = DateTime.Now;
                _logger.Log("Tray icon clicked - pausing snapshot capture");
            };

            if (_trayIcon.ContextMenuStrip != null)
            {
                _trayIcon.ContextMenuStrip.Opening += (s, e) =>
                {
                    _lastTrayInteraction = DateTime.Now;
                    _logger.Log("Context menu opening - pausing snapshot capture");
                };

                _trayIcon.ContextMenuStrip.Closed += (s, e) =>
                {
                    _lastTrayInteraction = DateTime.Now;
                    _logger.Log("Context menu closed - snapshot capture will resume in 2 seconds");
                };
            }

            // Try to load icon, fallback to default
            try
            {
                string iconPath = Path.Combine(
                    Path.GetDirectoryName(Application.ExecutablePath) ?? Environment.CurrentDirectory,
                    "app.ico");

                if (File.Exists(iconPath))
                {
                    _trayIcon.Icon = new Icon(iconPath);
                }
                else
                {
                    _trayIcon.Icon = SystemIcons.Application;
                }
            }
            catch
            {
                _trayIcon.Icon = SystemIcons.Application;
            }

            // Make this a message-only window BUT keep it enabled for messages
            this.ShowInTaskbar = false;
            this.WindowState = FormWindowState.Minimized;

            // DON'T hide it yet - need to be visible briefly for message loop
            // this.Visible = false;  // REMOVED - try keeping visible

            _logger.Log("WindowRestoreApp: Initialization complete, hotkeys will register in OnLoad");
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // Register hotkeys AFTER form is fully loaded
            _logger.Log("OnLoad: Form fully loaded, now registering hotkeys");
            RegisterHotkeys();
        }

        private void SetupWindowEventHook()
        {
            try
            {
                _winEventDelegate = new NativeMethods.WinEventDelegate(WinEventProc);

                _winEventHook = NativeMethods.SetWinEventHook(
                    NativeMethods.EVENT_SYSTEM_FOREGROUND,
                    NativeMethods.EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _winEventDelegate,
                    0,
                    0,
                    NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);

                if (_winEventHook == IntPtr.Zero)
                {
                    _logger.Log("Warning: Failed to set window event hook");
                }
                else
                {
                    _logger.Log($"Window event hook set successfully: {_winEventHook}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogException("SetupWindowEventHook", ex);
            }
        }

        private void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
                                  int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            try
            {
                if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND && hwnd != IntPtr.Zero)
                {
                    _logger.Log($"Foreground window changed: HWND={hwnd}");

                    // Skip if recent tray interaction or restore (5 second cooldown)
                    if ((DateTime.Now - _lastTrayInteraction).TotalMilliseconds < 5000)
                    {
                        _logger.Log("  -> Skipped capture (recent tray interaction/restore)");
                        return;
                    }

                    // Delay capture slightly to let window settle
                    var captureTimer = new Timer { Interval = 50 };
                    captureTimer.Tick += (s, e) =>
                    {
                        captureTimer.Stop();
                        captureTimer.Dispose();

                        // Double-check cooldown before capturing
                        if ((DateTime.Now - _lastTrayInteraction).TotalMilliseconds < 5000)
                        {
                            _logger.Log("  -> Capture cancelled (tray interaction during delay)");
                            return;
                        }

                        _windowTracker.CaptureSnapshot();
                    };
                    captureTimer.Start();
                }
            }
            catch (Exception ex)
            {
                _logger.LogException("WinEventProc", ex);
            }
        }

        private ContextMenuStrip CreateContextMenu()
        {
            var menu = new ContextMenuStrip();

            var restoreItem = new ToolStripMenuItem("Restore Previous Order (Alt+Z)");
            restoreItem.Click += (s, e) => RestorePreviousOrder();
            menu.Items.Add(restoreItem);

            menu.Items.Add(new ToolStripSeparator());

            var debugItem = new ToolStripMenuItem("Show Debug Info (Ctrl+Shift+Z)");
            debugItem.Click += (s, e) => ShowDebugInfo();
            menu.Items.Add(debugItem);

            var toggleDebugItem = new ToolStripMenuItem();
            toggleDebugItem.Click += (s, e) => ToggleDebugMode();
            menu.Items.Add(toggleDebugItem);

            var openLogItem = new ToolStripMenuItem("Open Log File");
            openLogItem.Click += (s, e) => OpenLogFile();
            menu.Items.Add(openLogItem);

            menu.Items.Add(new ToolStripSeparator());

            var aboutItem = new ToolStripMenuItem("About");
            aboutItem.Click += (s, e) => ShowAbout();
            menu.Items.Add(aboutItem);

            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) => Application.Exit();
            menu.Items.Add(exitItem);

            // Update menu text before showing
            menu.Opening += (s, e) =>
            {
                toggleDebugItem.Text = _logger.Enabled
                    ? "Turn Logging Off (Ctrl+Alt+D)"
                    : "Turn Logging On (Ctrl+Alt+D)";
            };

            return menu;
        }

        private void RegisterHotkeys()
        {
            try
            {
                _logger.Log($"RegisterHotkeys: Window handle = {this.Handle}");
                _logger.Log($"RegisterHotkeys: Handle is zero? {this.Handle == IntPtr.Zero}");

                // Alt+Z - Restore previous z-order
                bool result1 = NativeMethods.RegisterHotKey(
                    this.Handle,
                    HOTKEY_ID_RESTORE,
                    NativeMethods.MOD_ALT,
                    (uint)Keys.Z);

                _logger.Log($"Hotkey Alt+Z registered: {result1}");
                if (!result1)
                {
                    int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    _logger.Log($"  Alt+Z registration FAILED with error code: {error}");
                    if (error == 1409) // ERROR_HOTKEY_ALREADY_REGISTERED
                    {
                        _logger.Log("  ERROR: Alt+Z is already registered by another application!");
                    }
                }

                // Ctrl+Shift+Z - Show debug info
                bool result2 = NativeMethods.RegisterHotKey(
                    this.Handle,
                    HOTKEY_ID_DEBUG,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
                    (uint)Keys.Z);

                _logger.Log($"Hotkey Ctrl+Shift+Z registered: {result2}");
                if (!result2)
                {
                    int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    _logger.Log($"  Ctrl+Shift+Z registration FAILED with error code: {error}");
                }

                // Ctrl+Alt+D - Toggle debug mode
                bool result3 = NativeMethods.RegisterHotKey(
                    this.Handle,
                    HOTKEY_ID_TOGGLE_DEBUG,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT,
                    (uint)Keys.D);

                _logger.Log($"Hotkey Ctrl+Alt+D registered: {result3}");
                if (!result3)
                {
                    int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    _logger.Log($"  Ctrl+Alt+D registration FAILED with error code: {error}");
                }

                // Show warning if any hotkey failed
                if (!result1 || !result2 || !result3)
                {
                    string failedKeys = "";
                    if (!result1) failedKeys += "Win+Z ";
                    if (!result2) failedKeys += "Win+Shift+Z ";
                    if (!result3) failedKeys += "Ctrl+Win+D ";

                    _logger.Log($"Warning: Some hotkeys failed to register: {failedKeys}");

                    ShowTrayNotification(
                        $"Some hotkeys failed to register: {failedKeys}\nUse the tray menu instead.",
                        ToolTipIcon.Warning);
                }
                else
                {
                    _logger.Log("All hotkeys registered successfully!");
                }
            }
            catch (Exception ex)
            {
                _logger.LogException("RegisterHotkeys", ex);
                MessageBox.Show(
                    "Failed to register hotkeys. The application may already be running.\n" +
                    "You can still use the right-click menu.",
                    "WindowRestore",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int hotkeyId = m.WParam.ToInt32();
                _logger.Log($"WndProc: WM_HOTKEY received! HotkeyId={hotkeyId}");

                switch (hotkeyId)
                {
                    case HOTKEY_ID_RESTORE:
                        _logger.Log("WndProc: Calling RestorePreviousOrder()");
                        RestorePreviousOrder();
                        break;
                    case HOTKEY_ID_DEBUG:
                        _logger.Log("WndProc: Calling ShowDebugInfo()");
                        ShowDebugInfo();
                        break;
                    case HOTKEY_ID_TOGGLE_DEBUG:
                        _logger.Log("WndProc: Calling ToggleDebugMode()");
                        ToggleDebugMode();
                        break;
                    default:
                        _logger.Log($"WndProc: Unknown hotkey ID: {hotkeyId}");
                        break;
                }
            }

            base.WndProc(ref m);
        }

        private void RestorePreviousOrder()
        {
            try
            {
                // Set timestamp to prevent capture during and after restore
                _lastTrayInteraction = DateTime.Now;
                _logger.Log("RestorePreviousOrder: Starting restore, pausing capture for 5 seconds");

                int count = _windowTracker.RestorePreviousZOrder();

                if (count > 0)
                {
                    ShowTrayNotification($"Restored {count} windows to previous state",
                                       ToolTipIcon.Info);
                }
                else
                {
                    ShowTrayNotification("No previous window state to restore",
                                       ToolTipIcon.Warning);
                }

                // Refresh timestamp after restore completes
                _lastTrayInteraction = DateTime.Now;
            }
            catch (Exception ex)
            {
                _logger.LogException("RestorePreviousOrder", ex);
                ShowTrayNotification("Error during restore operation",
                                   ToolTipIcon.Error);
            }
        }

        private void ShowDebugInfo()
        {
            try
            {
                var info = _windowTracker.GetCurrentSnapshotInfo();
                string message = string.Join("\n", info);

                string fullMessage = $"WindowRestore Debug Info\n\n" +
                                   $"Debug Logging: {(_logger.Enabled ? "ON" : "OFF")}\n" +
                                   $"IsRestoring: {_windowTracker.IsRestoring}\n" +
                                   $"Stack Size: {_windowTracker.GetSnapshotCount()}/20\n" +
                                   $"Log File: {_logger.GetLogFilePath()}\n\n" +
                                   message;

                MessageBox.Show(fullMessage, "WindowRestore Debug",
                              MessageBoxButtons.OK, MessageBoxIcon.Information);

                _logger.Log("ShowDebugInfo: Debug info displayed to user");
            }
            catch (Exception ex)
            {
                _logger.LogException("ShowDebugInfo", ex);
            }
        }

        private void ToggleDebugMode()
        {
            try
            {
                _logger.Enabled = !_logger.Enabled;
                string status = _logger.Enabled ? "ENABLED" : "DISABLED";

                _logger.Log($"ToggleDebugMode: Debug mode {status}");

                ShowTrayNotification($"Debug Mode {status}",
                                   ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                _logger.LogException("ToggleDebugMode", ex);
            }
        }

        private void OpenLogFile()
        {
            try
            {
                string logPath = _logger.GetLogFilePath();
                if (File.Exists(logPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = logPath,
                        UseShellExecute = true
                    });
                }
                else
                {
                    MessageBox.Show("Log file does not exist yet.",
                                  "WindowRestore",
                                  MessageBoxButtons.OK,
                                  MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                _logger.LogException("OpenLogFile", ex);
                MessageBox.Show($"Error opening log file: {ex.Message}",
                              "WindowRestore",
                              MessageBoxButtons.OK,
                              MessageBoxIcon.Error);
            }
        }

        private void ShowAbout()
        {
            string about = "WindowRestore v1.0\n\n" +
                          "Restore previous window z-order states with a single hotkey.\n\n" +
                          "Hotkeys:\n" +
                          "  Alt+Z - Restore previous window order\n" +
                          "  Ctrl+Shift+Z - Show debug info\n" +
                          "  Ctrl+Alt+D - Toggle debug logging\n\n" +
                          "Built with C# and .NET 8.0\n" +
                          "Free to use and modify";

            MessageBox.Show(about, "About WindowRestore",
                          MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowTrayNotification(string message, ToolTipIcon icon)
        {
            _trayIcon.ShowBalloonTip(1500, "WindowRestore", message, icon);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logger.Log("WindowRestoreApp: Disposing");

                // Unregister hotkeys
                NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_ID_RESTORE);
                NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_ID_DEBUG);
                NativeMethods.UnregisterHotKey(this.Handle, HOTKEY_ID_TOGGLE_DEBUG);

                // Unhook window events
                if (_winEventHook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWinEvent(_winEventHook);
                }

                // Cleanup resources
                _captureTimer?.Dispose();
                _trayIcon?.Dispose();

                _logger.Log("=== WindowRestore Exiting ===");
            }

            base.Dispose(disposing);
        }
    }
}
