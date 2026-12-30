namespace GameHelper;

using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Coroutine;
using GameHelper.CoroutineEvents;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.Components;
using GameOffsets.Objects;
using GameOffsets.Objects.States;
using GameOffsets.Objects.States.InGameState;

/// <summary>
/// Owns the process-wide GameHelper models on a single thread. Copy values from ReaderCore after a
/// successful Advance, then use IsCurrent to discard observations spanning a state transition.
/// </summary>
public sealed class ReaderSession : IDisposable
{
    internal static ModelFrame Updates { get; } = new();
    internal static Detections.GroundTables Ground { get; } = new();
    private static int active;
    private static bool initialized;
    private readonly int owner = Environment.CurrentManagedThreadId;
    private readonly int? processId;
    private int? selectedClient;
    internal bool ClientExited { get; private set; }
    internal bool NeedsClientSelection { get; private set; }

    internal void SelectClient(int pid)
    {
        this.VerifyOwner();
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (!this.NeedsClientSelection || pid <= 0) throw new InvalidOperationException("No client choice is pending.");
        this.selectedClient = pid;
        this.NeedsClientSelection = false;
        this.nextAttach = 0;
    }
    private long previousTick;
    private long nextAttach;
    private Identity current;
    private bool disposed;

    public ReaderOptions Options { get; }

    public ReaderSession(int? processId = null, bool includeVisuals = true)
        : this(processId, new ReaderOptions(IncludeVisuals: includeVisuals))
    {
    }

    public ReaderSession(int? processId, ReaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.MaxParallelism is 0 or < -1)
            throw new ArgumentOutOfRangeException(nameof(options.MaxParallelism));
        if (processId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(processId));
        }

        if (Interlocked.CompareExchange(ref active, 1, 0) != 0)
        {
            throw new InvalidOperationException("A GameHelper reader is already active.");
        }

        try
        {
            this.processId = processId;
            this.Options = options;
            Core.GHSettings = new Settings.ReaderSettings();
            Core.GHSettings.ProcessAllRenderableEntities = options.IncludeVisuals;
            Core.GHSettings.EntityReaderMaxDegreeOfParallelism = options.MaxParallelism;
            Core.GHSettings.IsTaiwanClient = options.TaiwanClient;
            Core.GHSettings.EnableControllerMode = options.ControllerMode;
            Core.GHSettings.SkipPreloadedFilesInHideout = options.SkipPreloadsInHideout;
            if (!initialized)
            {
                // Core and the coroutine handler are singletons. Register event handlers once
                // for this process, even if the client restarts or the session is disposed.
                Core.InitializeCororutines();
                initialized = true;
            }

            this.previousTick = Stopwatch.GetTimestamp();
        }
        catch
        {
            Volatile.Write(ref active, 0);
            throw;
        }
    }

    // The overlay edits this object in its settings window. Headless sessions always start with
    // fresh settings and never read the overlay's JSON or reference the desktop assembly.
    internal static ReaderSession CreateDesktopSession(Settings.ReaderSettings settings)
    {
        var session = new ReaderSession(null, new ReaderOptions(settings.ProcessAllRenderableEntities,
            settings.EntityReaderMaxDegreeOfParallelism, settings.IsTaiwanClient, settings.EnableControllerMode,
            settings.SkipPreloadedFilesInHideout));
        Core.GHSettings = settings;
        return session;
    }

    public long FrameId { get; private set; }
    public long AreaEpoch { get; private set; }
    public uint AreaHash => this.IsValid ? this.current.Hash : 0;
    public int AreaChangeCounter => this.IsValid ? this.current.Counter : 0;
    public nint WindowHandle => this.disposed ? 0 : Core.Process.Information?.MainWindowHandle ?? 0;
    public string Status { get; private set; } = "Waiting for first frame.";
    public bool IsValid { get; private set; }
    public TimeSpan LastAdvanceDuration { get; private set; }
    public long Timestamp { get; private set; }

    /// <summary>Advance the model once. Rendering and input stay with the host.</summary>
    public bool Advance()
    {
        this.VerifyOwner();
        ObjectDisposedException.ThrowIf(this.disposed, this);
        this.Timestamp = Stopwatch.GetTimestamp();
        this.FrameId = ++Core.FrameId;
        Updates.Begin(this.FrameId);
        this.IsValid = false;
        this.ClientExited = false;
        var elapsed = Stopwatch.GetElapsedTime(this.previousTick, this.Timestamp).TotalSeconds;
        this.previousTick = this.Timestamp;
        try
        {
            // Keep the scheduler alive while waiting for a client. Only the owner raises the data events.
            CoroutineHandler.Tick(elapsed);
            if (Core.Process.Information == null)
            {
                if (this.Timestamp < this.nextAttach)
                {
                    return false;
                }

                var message = Core.Process.TryAttach(this.processId ?? this.selectedClient);
                this.selectedClient = null;
                this.NeedsClientSelection = message == GameProcess.AmbiguousClient;
                if (message != null)
                {
                    return this.Detach(message);
                }
            }

            // A lost window or a temporary read failure can also detach the reader.
            // Only a confirmed process exit should trigger the desktop host's auto-close.
            if (Core.Process.Information.HasExited)
            {
                this.ClientExited = true;
                return this.Detach("PoE1 client exited.");
            }

            if (!Core.Process.RefreshWindow())
            {
                return this.Detach("PoE1 client disconnected.");
            }

            var ready = TryReadIdentity(out var before);
            var game = Core.States.InGameStateObject;
            if (ready && before != this.current)
            {
                // The client may reuse addresses after a portal or a change of character.
                game.CurrentAreaInstance.Address = 0;
                game.CurrentWorldInstance.Address = 0;
                game.GameUi.Address = 0;
            }

            CoroutineHandler.RaiseEvent(GameHelperEvents.PerFrameDataUpdate);
            if (Updates.Failure == null)
                CoroutineHandler.RaiseEvent(GameHelperEvents.PostPerFrameDataUpdate);

            if (Updates.Failure is { } failure)
                return this.Detach($"Reader error: {failure.GetBaseException().Message}");

            if (Core.States.GameCurrentState != GameStateTypes.InGameState || Core.States.AreaLoading.IsLoading)
            {
                this.Status = Core.States.AreaLoading.IsLoading ? "Loading" : Core.States.GameCurrentState.ToString();
                return false;
            }

            var area = game.CurrentAreaInstance;
            if (!Updates.IsComplete(this.FrameId))
            {
                this.Status = "Incomplete frame. A required model did not refresh.";
                return false;
            }

            if (!area.EntitySnapshotComplete)
            {
                this.Status = "Incomplete frame. The entity tree changed during capture.";
                return false;
            }

            if (!ready || area.Address != before.Area || area.Player.Address != before.Player ||
                area.ServerDataObject.Address != before.Server ||
                !area.Player.IsValid || area.Player.Id != before.PlayerId ||
                !uint.TryParse(area.AreaHash, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hash) ||
                hash != before.Hash || string.IsNullOrEmpty(game.CurrentWorldInstance.AreaDetails.Id) ||
                !area.Player.TryGetComponent<Render>(out var render) || !render.IsParentValid(before.Player) ||
                !area.Player.TryGetComponent<Life>(out var life) || !life.IsParentValid(before.Player) ||
                !TryReadIdentity(out var after) || before != after)
            {
                this.Status = "Incomplete frame or area changed during capture.";
                return false;
            }

            if (this.current != before)
            {
                this.AreaEpoch++;
                this.current = before;
            }

            Ground.Refresh();
            this.Status = "Ready";
            this.IsValid = true;
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return this.Detach($"Reader error: {ex.GetBaseException().Message}");
        }
        finally
        {
            this.LastAdvanceDuration = Stopwatch.GetElapsedTime(this.Timestamp);
        }
    }

    /// <summary>Re-read identity after copying data. This does not advance the model.</summary>
    public bool IsCurrent()
    {
        this.VerifyOwner();
        return this.IsValid && Updates.IsComplete(this.FrameId) && TryReadIdentity(out var live) && live == this.current;
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        this.VerifyOwner();
        this.disposed = true;
        try
        {
            this.Detach("Disposed");
        }
        finally
        {
            Volatile.Write(ref active, 0);
        }
    }

    private bool Detach(string message)
    {
        Ground.Clear();
        this.Status = message;
        this.IsValid = false;
        this.current = default;
        this.nextAttach = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        if (Core.Process.Information != null)
        {
            Core.Dispose();
        }

        return false;
    }

    private void VerifyOwner()
    {
        if (Environment.CurrentManagedThreadId != this.owner)
        {
            throw new InvalidOperationException("Use the reader on the thread that created it.");
        }
    }

    private static bool TryReadIdentity(out Identity identity)
    {
        identity = default;
        var reader = Core.Process.Handle;
        var states = Core.States;
        if (reader == null ||
            !reader.TryReadMemory<GameStateStaticOffset>(states.Address, out var root) ||
            !reader.TryReadMemory<GameStateOffset>(root.GameState, out var data) ||
            !reader.TryReadMemory<nint>(data.CurrentStatePtr.Last - 0x10, out var activeState) ||
            activeState != states.InGameStateObject.Address ||
            !reader.TryReadMemory<AreaLoadingStateOffset>(states.AreaLoading.Address, out var loading) ||
            loading.IsLoading != 0 ||
            !reader.TryReadMemory<InGameStateOffset>(activeState, out var game) ||
            !reader.TryReadMemory<AreaInstanceOffsets>(game.AreaInstanceData, out var area) ||
            area.CurrentAreaHash == 0 ||
            !reader.TryReadMemory<EntityOffsets>(area.PlayerInfo.LocalPlayerPtr, out var player) ||
            !EntityHelper.IsValidEntity(player.IsValid) ||
            !reader.TryReadMemory<AreaChangeOffset>(Core.AreaChangeCounter.Address, out var change))
        {
            return false;
        }

        identity = new Identity(game.AreaInstanceData, area.CurrentAreaHash, change.counter,
            area.PlayerInfo.LocalPlayerPtr, player.Id, area.PlayerInfo.ServerDataPtr, game.WorldData, loading.TotalLoadingScreenTimeMs);
        return true;
    }

    private readonly record struct Identity(
        nint Area, uint Hash, int Counter, nint Player, uint PlayerId, nint Server, nint World, uint LoadingTime);
}
