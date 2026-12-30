namespace GameHelper.Ui;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using GameOffsets;
using ImGuiNET;

/// <summary>Render-thread picker used only while the shared reader reports multiple clients.</summary>
internal static class ClientSelection
{
    private const string Popup = "Select PoE1 client##GameHelperClientSelection";
    private static Client[] clients = [];
    private static Client? selected;
    private static long refreshAt;
    private static long deferredUntil;
    private static bool changed;

    // Retain only copied values. An index or PID alone can refer to a different process after a restart.
    private readonly record struct Client(int Pid, string Name, nint Window, long Started);

    internal static void Reset()
    {
        clients = [];
        selected = null;
        refreshAt = deferredUntil = 0;
        changed = false;
    }

    internal static int? Choose()
    {
        long now = Environment.TickCount64;
        if (now < deferredUntil) return null;
        if (now >= refreshAt) Refresh();
        if (clients.Length < 2) return null; // The reader handles zero or one matching client.

        if (!ImGui.IsPopupOpen(Popup)) ImGui.OpenPopup(Popup);
        if (!ImGui.BeginPopup(Popup)) return null;

        try
        {
            ImGui.TextUnformatted("Select a Path of Exile client");
            ImGui.Separator();
            var foreground = GetForegroundWindow();
            foreach (var client in clients)
            {
                if (ImGui.RadioButton($"{client.Name}   PID {client.Pid}", selected == client))
                {
                    selected = client;
                    changed = false;
                }

                if (client.Window == foreground)
                {
                    ImGui.SameLine();
                    ImGui.TextColored(new Vector4(0.45f, 0.9f, 0.7f, 1f), "Foreground");
                }
            }

            if (changed) ImGui.TextUnformatted("The selected client changed. Select again.");
            ImGui.Separator();
            ImGui.BeginDisabled(!selected.HasValue);
            bool confirm = ImGui.Button("Use client");
            ImGui.EndDisabled();
            if (confirm && selected.HasValue)
            {
                // Recheck the exact process, start time, window, name and title at confirmation.
                Refresh();
                if (clients.Length > 1 && selected is { } verified)
                {
                    ImGui.CloseCurrentPopup();
                    Reset();
                    return verified.Pid;
                }
            }

            ImGui.SameLine();
            if (ImGui.Button("Retry"))
            {
                selected = null;
                changed = false;
                Refresh();
            }

            ImGui.SameLine();
            if (ImGui.Button("Later (10s)"))
            {
                ImGui.CloseCurrentPopup();
                Reset();
                deferredUntil = Environment.TickCount64 + 10_000;
            }

            return null;
        }
        finally
        {
            ImGui.EndPopup();
        }
    }

    private static void Refresh()
    {
        var matches = new List<Client>();
        foreach (var (name, title) in GameProcessDetails.ProcessName)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(name);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                // An incomplete enumeration cannot establish that the choice is unique.
                matches.Clear();
                break;
            }

            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        if (!name.Equals(process.ProcessName, StringComparison.OrdinalIgnoreCase) ||
                            !title.Equals(process.MainWindowTitle, StringComparison.OrdinalIgnoreCase))
                            continue;

                        var window = process.MainWindowHandle;
                        if (window == 0 || process.HasExited) continue;
                        matches.Add(new(process.Id, name, window, process.StartTime.ToUniversalTime().Ticks));
                    }
                    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                    {
                        // An inaccessible or disappearing process cannot be offered.
                    }
                }
            }
            finally
            {
                foreach (var process in processes) process.Dispose();
            }
        }

        clients = matches.GroupBy(c => c.Pid).Where(group => group.Count() == 1)
            .Select(group => group.Single()).OrderBy(c => c.Pid).ToArray();
        if (selected is { } previous && !clients.Contains(previous))
        {
            selected = null;
            changed = true;
        }

        refreshAt = Environment.TickCount64 + 1000;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
}
