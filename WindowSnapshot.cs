using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowRestore
{
    /// <summary>
    /// Represents a snapshot of window z-order at a specific point in time
    /// </summary>
    public class WindowSnapshot
    {
        public DateTime Timestamp { get; }
        public List<IntPtr> WindowHandles { get; }

        public WindowSnapshot(List<IntPtr> windowHandles)
        {
            Timestamp = DateTime.Now;
            WindowHandles = new List<IntPtr>(windowHandles);
        }

        /// <summary>
        /// Check if this snapshot is identical to another
        /// </summary>
        public bool IsIdenticalTo(WindowSnapshot? other)
        {
            if (other == null || WindowHandles.Count != other.WindowHandles.Count)
                return false;

            return WindowHandles.SequenceEqual(other.WindowHandles);
        }

        /// <summary>
        /// Get a string representation for debugging
        /// </summary>
        public override string ToString()
        {
            return $"Snapshot({WindowHandles.Count} windows at {Timestamp:HH:mm:ss})";
        }
    }
}
