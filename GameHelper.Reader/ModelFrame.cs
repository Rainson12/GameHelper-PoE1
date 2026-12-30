namespace GameHelper;

using System;
using System.Collections.Generic;
using GameHelper.RemoteObjects;

// Only the reader owner publishes these callbacks. An address or area hash can stay
// unchanged even when a coroutine died and its cached model has stopped refreshing.
internal sealed class ModelFrame
{
    private readonly HashSet<RemoteObjectBase> refreshed = new(ReferenceEqualityComparer.Instance);
    private long frameId;

    internal Exception Failure { get; private set; }

    internal void Begin(long id)
    {
        this.frameId = id;
        this.Failure = null;
        this.refreshed.Clear();
    }

    internal void Refresh(RemoteObjectBase model, Action<bool> update)
    {
        if (this.Failure != null)
            return;

        try
        {
            update(false);
            this.refreshed.Add(model);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Escaping MoveNext permanently ends the iterator, even across a detach.
            // Report the error to the session after the scheduler releases the event.
            this.Failure = ex;
        }
    }

    internal bool IsComplete(long id)
    {
        var states = Core.States;
        var game = states.InGameStateObject;
        return id == this.frameId && this.Failure == null &&
            this.refreshed.Contains(states) && this.refreshed.Contains(states.AreaLoading) &&
            this.refreshed.Contains(game) && this.refreshed.Contains(game.GameUi) &&
            this.refreshed.Contains(game.CurrentAreaInstance) && this.refreshed.Contains(game.CurrentWorldInstance);
    }
}
