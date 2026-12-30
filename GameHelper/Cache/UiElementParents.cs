// <copyright file="UiElementParents.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.Cache
{
    using System;
    using System.Collections.Generic;
    using Coroutine;
    using GameHelper.RemoteObjects.UiElement;
    using GameHelper.CoroutineEvents;
    using GameHelper.RemoteEnums;

    internal class UiElementParents
    {
        private readonly UiElementParents grandparent;
        private readonly GameStateTypes ownerState1;
        private readonly GameStateTypes ownerState2;
        private readonly Dictionary<IntPtr, UiElementBase> cache;
        private readonly List<KeyValuePair<IntPtr, UiElementBase>> refreshBatch = new();

        /// <summary>
        ///     Initializes a new instance of the <see cref="UiElementParents" /> class.
        /// </summary>
        /// <param name="grandparent">other Ui Element cache to check</param>
        /// <param name="ownerStateA"><see cref="GameStateTypes"/> on which cache shouldn't be cleaned</param>
        /// <param name="ownerStateB"><see cref="GameStateTypes"/> on which cache shouldn't be cleaned</param>
        public UiElementParents(UiElementParents grandparent, GameStateTypes ownerStateA, GameStateTypes ownerStateB)
        {
            this.ownerState1 = ownerStateA;
            this.ownerState2 = ownerStateB;
            this.cache = new();
            this.grandparent = grandparent;
            CoroutineHandler.Start(this.OnGameClose());
            CoroutineHandler.Start(this.OnStateChange());
        }

        /// <summary>
        ///     Adds a Parent UiElement to the cache if the key doesn't already exist.
        /// </summary>
        /// <param name="address">address pointing to the parent UiElement.</param>
        public void AddIfNotExists(IntPtr address)
        {
            if (address != IntPtr.Zero)
            {
                if (this.grandparent != null && this.grandparent.cache.ContainsKey(address))
                {
                }
                else if (!this.cache.ContainsKey(address))
                {
                    try
                    {
                        this.cache.Add(address, new(address, this));
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"Failed to add the UiElement Parent in the cache. 0x{address.ToInt64():X} due to {e}");
                    }
                }
            }
        }

        public UiElementBase GetParent(IntPtr address)
        {
            if (this.cache.TryGetValue(address, out var parent))
            {
                return parent;
            }
            else if (this.grandparent.cache.TryGetValue(address, out var gParent))
            {
                return gParent;
            }
            else
            {
                throw new Exception($"UiElementBase with adress {address.ToInt64():X} not found.");
            }
        }

        public void UpdateAllParentsParallel()
        {
            // Keep the existing UI explorer entry point. Setting Address can discover and
            // insert new parents, so refresh a snapshot on the reader's owner thread.
            this.refreshBatch.AddRange(this.cache);
            try
            {
                foreach (var data in this.refreshBatch)
                {
                    try
                    {
                        data.Value.Address = data.Key;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"Failed to update the UiElement Parent in the cache. 0x{data.Key.ToInt64():X} due to {e}");
                    }
                }
            }
            finally
            {
                this.refreshBatch.Clear();
            }
        }

        public void Clear() => this.cache.Clear();

        private IEnumerable<Wait> OnGameClose()
        {
            while (true)
            {
                yield return new(GameHelperEvents.OnClose);
                this.cache.Clear();
            }
        }

        private IEnumerable<Wait> OnStateChange()
        {
            while (true)
            {
                yield return new(RemoteEvents.StateChanged);
                if (Core.States.GameCurrentState != this.ownerState1 &&
                    Core.States.GameCurrentState != this.ownerState2)
                {
                    this.cache.Clear();
                }
            }
        }

        internal IReadOnlyDictionary<IntPtr, UiElementBase> Entries => this.cache;
    }
}
