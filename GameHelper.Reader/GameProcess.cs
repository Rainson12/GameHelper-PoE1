namespace GameHelper;

using System;
using System.Diagnostics;
using GameHelper.Utils;
using GameOffsets;

public partial class GameProcess
{
    internal const string AmbiguousClient = "Multiple PoE1 clients found. Specify a process ID.";

    internal string TryAttach(int? processId)
    {
        Process match = null;
        try
        {
            foreach (var (name, title) in GameProcessDetails.ProcessName)
            {
                var candidates = Process.GetProcessesByName(name);
                try
                {
                    foreach (var candidate in candidates)
                    {
                        if ((processId.HasValue && candidate.Id != processId) ||
                            !title.Equals(candidate.MainWindowTitle, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (match != null)
                        {
                            return AmbiguousClient;
                        }

                        match = candidate;
                    }
                }
                finally
                {
                    foreach (var candidate in candidates)
                    {
                        if (candidate != match)
                        {
                            candidate.Dispose();
                        }
                    }
                }
            }

            if (match == null)
            {
                return processId.HasValue
                    ? $"No supported PoE1 client at PID {processId}."
                    : "Waiting for a supported PoE1 client.";
            }

            this.Information = match;
            match = null;
            this.Handle = new SafeMemoryHandle(this.Information.Id);
            if (this.Handle.IsInvalid || this.Address == 0)
            {
                return "Could not open the PoE1 client for reading.";
            }

            this.ResolveStaticAddresses(this.Address);
            Coroutine.CoroutineHandler.RaiseEvent(CoroutineEvents.GameHelperEvents.OnOpened);
            return null;
        }
        finally
        {
            match?.Dispose();
        }
    }

    internal bool RefreshWindow()
    {
        if (this.Information == null || this.Information.MainWindowHandle == 0 ||
            !GetClientRect(this.Information.MainWindowHandle, out _))
        {
            return false;
        }

        this.UpdateIsForeground();
        this.UpdateWindowRectangle();
        return true;
    }
}
