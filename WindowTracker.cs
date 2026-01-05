using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace WindowRestore
{
    /// <summary>
    /// Tracks window z-order history and manages snapshots
    /// </summary>
    public class WindowTracker
    {
        private readonly int _maxSnapshots;
        private readonly List<WindowSnapshot> _snapshotStack;
        private readonly HashSet<string> _excludedClasses;
        private readonly uint _currentProcessId;
        private readonly Logger _logger;

        public bool IsRestoring { get; set; }

        public WindowTracker(int maxSnapshots, Logger logger)
        {
            _maxSnapshots = maxSnapshots;
            _snapshotStack = new List<WindowSnapshot>();
            _logger = logger;
            _currentProcessId = NativeMethods.GetCurrentProcessId();

            // Window classes to exclude from tracking
            _excludedClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Shell_TrayWnd",
                "DV2ControlHost",
                "MsgrIMEWindowClass",
                "SysShadow",
                "Button",
                "Windows.UI.Core.CoreWindow",
                "tooltips_class32",
                "IME",
                "MSCTFIME UI",
                "EdgeUiInputTopWndClass",
                "EdgeUiInputWndClass"
            };

            _logger.Log("WindowTracker initialized");
        }

        /// <summary>
        /// Capture the current z-order of all relevant windows
        /// </summary>
        public void CaptureSnapshot()
        {
            if (IsRestoring)
            {
                _logger.Log("CaptureSnapshot: Skipped (IsRestoring=true)");
                return;
            }

            _logger.Log("CaptureSnapshot: Starting capture");

            var windowHandles = GetCurrentZOrder();

            _logger.Log($"CaptureSnapshot: Found {windowHandles.Count} windows");

            if (windowHandles.Count == 0)
            {
                _logger.Log("CaptureSnapshot: No windows found, skipping");
                return;
            }

            var newSnapshot = new WindowSnapshot(windowHandles);

            // Check if this is different from the last snapshot
            if (_snapshotStack.Count > 0 && newSnapshot.IsIdenticalTo(_snapshotStack[0]))
            {
                _logger.Log("CaptureSnapshot: Duplicate snapshot, skipping");
                return;
            }

            // Log the snapshot details
            _logger.Log("CaptureSnapshot: NEW snapshot detected");
            for (int i = 0; i < windowHandles.Count && i < 10; i++) // Log first 10
            {
                string title = GetWindowTitle(windowHandles[i]);
                string className = GetWindowClassName(windowHandles[i]);
                _logger.Log($"  [{i + 1}] HWND={windowHandles[i]} | {title} ({className})");
            }
            if (windowHandles.Count > 10)
            {
                _logger.Log($"  ... and {windowHandles.Count - 10} more windows");
            }

            // PUSH to stack (insert at position 0 = top of stack)
            _snapshotStack.Insert(0, newSnapshot);
            _logger.Log($"CaptureSnapshot: PUSHED new snapshot to top of stack");

            // Limit stack size (remove oldest from bottom)
            while (_snapshotStack.Count > _maxSnapshots)
            {
                _snapshotStack.RemoveAt(_snapshotStack.Count - 1);
                _logger.Log($"CaptureSnapshot: Removed oldest snapshot (stack limit)");
            }

            _logger.Log($"CaptureSnapshot: Stack now has {_snapshotStack.Count} snapshots");
        }

        /// <summary>
        /// Restore the previous window z-order
        /// </summary>
        public int RestorePreviousZOrder()
        {
            _logger.Log("=== RESTORE TRIGGERED ===");
            _logger.Log($"Stack size BEFORE: {_snapshotStack.Count}");

            // Need at least 2 snapshots to pop current and restore to previous
            if (_snapshotStack.Count < 2)
            {
                _logger.Log("Restore: Need at least 2 snapshots (current + previous)");
                return 0;
            }

            IsRestoring = true;
            _logger.Log("Restore: IsRestoring set to true");

            // PROPER STACK OPERATION: Pop the current state (discard it)
            var currentState = _snapshotStack[0];
            _snapshotStack.RemoveAt(0);  // POP current
            _logger.Log($"Restore: POPPED current state from stack");
            _logger.Log($"Stack size AFTER POP: {_snapshotStack.Count}");

            // Now top of stack (index 0) IS the previous state - restore to it
            var snapshot = _snapshotStack[0];
            _logger.Log($"Restore: Restoring to NEW stack top (was previous, now current) with {snapshot.WindowHandles.Count} windows");

            // Log what we're about to restore
            for (int i = 0; i < snapshot.WindowHandles.Count && i < 10; i++)
            {
                string title = GetWindowTitle(snapshot.WindowHandles[i]);
                _logger.Log($"  Target [{i + 1}] HWND={snapshot.WindowHandles[i]} | {title}");
            }

            const uint flags = NativeMethods.SWP_NOSIZE |
                              NativeMethods.SWP_NOMOVE |
                              NativeMethods.SWP_NOACTIVATE |
                              NativeMethods.SWP_NOSENDCHANGING;

            _logger.Log("Restore: NEW ALGORITHM - Position windows relative to each other");

            int restoredCount = 0;
            IntPtr previousHwnd = NativeMethods.HWND_TOP;

            // NEW ALGORITHM: Position each window AFTER the previous one
            // This maintains relative order regardless of other windows
            for (int i = 0; i < snapshot.WindowHandles.Count; i++)
            {
                IntPtr hwnd = snapshot.WindowHandles[i];
                string title = GetWindowTitle(hwnd);

                // Check if window still exists
                if (!NativeMethods.IsWindow(hwnd))
                {
                    _logger.Log($"  [{i + 1}] Skipped (window no longer exists): {title}");
                    continue;
                }

                // Check if window is still visible
                if (!NativeMethods.IsWindowVisible(hwnd))
                {
                    _logger.Log($"  [{i + 1}] Skipped (window not visible): {title}");
                    continue;
                }

                // Place this window AFTER the previous window in z-order
                // First window goes at HWND_TOP, each subsequent window goes below the previous
                bool result = NativeMethods.SetWindowPos(
                    hwnd,
                    previousHwnd,  // Place after this window
                    0, 0, 0, 0,
                    flags);

                _logger.Log($"  [{i + 1}] SetWindowPos HWND={hwnd} after {previousHwnd} | {title} | Result={result}");

                if (result)
                {
                    restoredCount++;
                    previousHwnd = hwnd;  // Next window will be placed after this one
                }
            }

            _logger.Log($"Restore: Completed. Restored {restoredCount} windows");
            _logger.Log($"Stack size FINAL: {_snapshotStack.Count}");

            // Stack now has the restored state at top (index 0)
            // Next restore will pop this and go back further

            IsRestoring = false;
            _logger.Log("Restore: IsRestoring set to false");

            return restoredCount;
        }

        /// <summary>
        /// Get current z-order of all relevant windows
        /// </summary>
        private List<IntPtr> GetCurrentZOrder()
        {
            var windows = new List<IntPtr>();

            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                if (IsRelevantWindow(hWnd))
                {
                    windows.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);

            return windows;
        }

        /// <summary>
        /// Check if a window should be tracked
        /// </summary>
        private bool IsRelevantWindow(IntPtr hWnd)
        {
            // Must be visible
            if (!NativeMethods.IsWindowVisible(hWnd))
                return false;

            // Must have a title
            string title = GetWindowTitle(hWnd);
            if (string.IsNullOrWhiteSpace(title))
                return false;

            // Get window class
            string className = GetWindowClassName(hWnd);

            // Exclude specific classes
            if (_excludedClasses.Contains(className))
                return false;

            // Exclude windows from this process
            NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
            if (processId == _currentProcessId)
                return false;

            // Get window styles
            uint exStyle = NativeMethods.GetWindowExStyles(hWnd);
            uint style = NativeMethods.GetWindowStyles(hWnd);

            // Exclude tool windows
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
                return false;

            // Exclude no-activate windows
            if ((exStyle & NativeMethods.WS_EX_NOACTIVATE) != 0)
                return false;

            // Exclude child windows
            if ((style & NativeMethods.WS_CHILD) != 0)
                return false;

            return true;
        }

        /// <summary>
        /// Get window title
        /// </summary>
        private string GetWindowTitle(IntPtr hWnd)
        {
            int length = NativeMethods.GetWindowTextLength(hWnd);
            if (length == 0)
                return string.Empty;

            var sb = new StringBuilder(length + 1);
            NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>
        /// Get window class name
        /// </summary>
        private string GetWindowClassName(IntPtr hWnd)
        {
            var sb = new StringBuilder(256);
            NativeMethods.GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public int GetSnapshotCount() => _snapshotStack.Count;

        public List<string> GetCurrentSnapshotInfo()
        {
            var info = new List<string>();

            if (_snapshotStack.Count == 0)
            {
                info.Add("No snapshots captured yet.");
                return info;
            }

            var snapshot = _snapshotStack[0];
            info.Add($"Current snapshot has {snapshot.WindowHandles.Count} windows:");

            int displayCount = Math.Min(10, snapshot.WindowHandles.Count);
            for (int i = 0; i < displayCount; i++)
            {
                string title = GetWindowTitle(snapshot.WindowHandles[i]);
                info.Add($"  {i + 1}. {title}");
            }

            if (snapshot.WindowHandles.Count > displayCount)
            {
                info.Add($"  ... and {snapshot.WindowHandles.Count - displayCount} more");
            }

            return info;
        }
    }
}
