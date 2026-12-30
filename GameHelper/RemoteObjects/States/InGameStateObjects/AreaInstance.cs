// <copyright file="AreaInstance.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.States.InGameStateObjects
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Numerics;
    using System.Threading;
    using System.Threading.Tasks;
    using Components;
    using Coroutine;
    using CoroutineEvents;
    using GameHelper.Cache;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteEnums.Entity;
    using GameOffsets.Natives;
    using GameOffsets.Objects.Components;
    using GameOffsets.Objects.States.InGameState;
    using Utils;

    /// <summary>
    ///     Points to the InGameState -> AreaInstanceData Object.
    /// </summary>
    public class AreaInstance : RemoteObjectBase
    {
        private int uselesssEntities;
        private int totalEntityRemoved;

        private StdVector environmentPtr;
        private readonly List<int> environments;
        private readonly Dictionary<int, int> areaStats = new();
        private long areaStatsFrame = -1;

        /// <summary>
        ///     Initializes a new instance of the <see cref="AreaInstance" /> class.
        /// </summary>
        /// <param name="address">address of the remote memory object.</param>
        internal AreaInstance(IntPtr address)
            : base(address)
        {

            this.environmentPtr = default;
            this.environments = new();

            this.CurrentAreaLevel = 0;
            this.AreaHash = string.Empty;

            this.ServerDataObject = new(IntPtr.Zero);
            this.Player = new();
            this.AwakeEntities = new();
            this.EntityCaches = new()
            {
                new("/LeagueAffliction/", 1145, 1145, this.AwakeEntities), // always keep this at index 0.
                new("Breach", 1135, 1139, this.AwakeEntities),
            };

            this.NetworkBubbleEntityCount = 0;
            this.TerrainMetadata = default;
            this.GridHeightData = Array.Empty<float[]>();
            this.GridWalkableData = Array.Empty<byte>();
            this.TgtTilesLocations = new();

            Core.CoroutinesRegistrar.Add(CoroutineHandler.Start(
                this.OnPerFrame(), "[AreaInstance] Update Area Data", int.MaxValue - 4));
        }

        /// <summary>
        ///     Gets the level of the current Area.
        /// </summary>
        public int CurrentAreaLevel { get; private set; }

        /// <summary>
        ///     Gets the Hash of the current Area/Zone.
        ///     This value is sent to the client from the server.
        /// </summary>
        public string AreaHash { get; private set; }

        /// <summary>
        ///     Gets the data related to the player the user is playing.
        /// </summary>
        public ServerData ServerDataObject { get; }

        /// <summary>
        ///     Gets the player Entity.
        /// </summary>
        public Entity Player { get; }

        /// <summary>
        ///     Gets the Awake Entities of the current Area/Zone.
        ///     Awake Entities are the ones which player can interact with
        ///     e.g. Monsters, Players, NPC, Chests and etc. Sleeping entities
        ///     are opposite of awake entities e.g. Decorations, Effects, particles and etc.
        /// </summary>
        public ConcurrentDictionary<EntityNodeKey, Entity> AwakeEntities { get; }

        /// <summary>
        ///     Gets important environments entity caches. This only contain awake entities.
        /// </summary>
        public List<DisappearingEntity> EntityCaches { get; }

        /// <summary>
        ///     Gets the total number of entities (awake as well as sleeping) in the network bubble.
        /// </summary>
        public int NetworkBubbleEntityCount { get; private set; }

        /// <summary>Expected number of awake entries before filtering, or zero when unavailable.</summary>
        public int ExpectedEntityCount { get; private set; }

        /// <summary>
        ///     Gets the total number of useless entities in the gamehelper cache that are in the network bubble.
        /// </summary>
        public int UselessAwakeEntities => this.uselesssEntities;

        /// <summary>
        ///     Gets the terrain metadata data of the current Area/Zone instance.
        /// </summary>
        public TerrainStruct TerrainMetadata { get; private set; }

        /// <summary>
        ///     Gets the terrain height data.
        /// </summary>
        public float[][] GridHeightData { get; private set; }

        /// <summary>
        ///     Gets the terrain data of the current Area/Zone instance.
        /// </summary>
        public byte[] GridWalkableData { get; private set; }

        /// <summary>
        ///     Gets the Disctionary of Lists containing only the named tgt tiles locations.
        /// </summary>
        public Dictionary<string, List<Vector2>> TgtTilesLocations { get; private set; }

        /// <summary>
        ///     Gets a value that can convert World coordinate to Grid coordinate.
        /// </summary>
        public float WorldToGridConvertor => TileStructure.TileToWorldConversion / TileStructure.TileToGridConversion;

        /// <summary>
        ///     Gets area stat values by ID. The first request each frame refreshes the dictionary.
        /// </summary>
        public IReadOnlyDictionary<int, int> AreaStats
        {
            get
            {
                if (Core.FrameId != this.areaStatsFrame)
                {
                    this.areaStatsFrame = Core.FrameId;
                    this.areaStats.Clear();
                    if (this.Address != IntPtr.Zero)
                    {
                        var reader = Core.Process.Handle;
                        var stats = reader.ReadMemory<AreaStatsOffsets>(this.Address).Stats;
                        var bytes = stats.Last.ToInt64() - stats.First.ToInt64();
                        // Limit reads to 5,000 pairs of 32-bit stat IDs and values.
                        if (bytes > 0 && bytes <= 40000)
                        {
                            foreach (var stat in reader.ReadStdVector<StatArrayStruct>(stats))
                            {
                                this.areaStats[stat.key] = stat.value;
                            }
                        }
                    }
                }

                return this.areaStats;
            }
        }

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            this.Cleanup(false);
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<AreaInstanceOffsets>(this.Address);

            if (hasAddressChanged)
            {
                this.Cleanup(true);
                this.TerrainMetadata = data.TerrainMetadata;
                var tiles = this.TerrainMetadata.TotalTiles;
                if (tiles.X is <= 0 or > 2048 || tiles.Y is <= 0 or > 2048 ||
                    tiles.X * tiles.Y * TileStructure.TileToGridConversion * TileStructure.TileToGridConversion > 64L * 1024 * 1024)
                {
                    this.TerrainMetadata = default;
                }
                this.CurrentAreaLevel = data.CurrentAreaLevel;
                this.AreaHash = $"{data.CurrentAreaHash:X}";
                this.GridWalkableData = reader.ReadStdVector<byte>(
                    this.TerrainMetadata.GridWalkableData);
                this.GridHeightData = this.GetTerrainHeight();
                this.TgtTilesLocations = this.GetTgtFileData();
            }

            this.UpdateEnvironmentAndCaches(data.Environments);
            this.ServerDataObject.Address = data.PlayerInfo.ServerDataPtr;
            this.Player.Address = data.PlayerInfo.LocalPlayerPtr;
            this.ExpectedEntityCount = data.Entities.AwakeEntities.Size;
            this.EntitySnapshotComplete = this.UpdateEntities(in data, this.AwakeEntities, true);
        }

        private void UpdateEnvironmentAndCaches(StdVector environments)
        {
            this.environments.Clear();
            var reader = Core.Process.Handle;
            this.environmentPtr = environments;
            var envData = reader.ReadStdVector<EnvironmentStruct>(environments);
            for (var i = 0; i < envData.Length; i++)
            {
                this.environments.Add(envData[i].Key);
            }

            this.EntityCaches.ForEach((eCache) => eCache.UpdateState(this.environments));
        }

        private void AddToCacheParallel(EntityNodeKey key, string path)
        {
            for (var i = 0; i < this.EntityCaches.Count; i++)
            {
                if (Core.GHSettings.UsingUnendingNightmareDeliriumKeystone && i == 0)
                {
                    continue;
                }

                if (this.EntityCaches[i].TryAddParallel(key, path))
                {
                    break;
                }
            }
        }

        // The native tree may rotate during a parallel read. EntityNodeKey equality uses only
        // the ID, so two callbacks for that ID would mutate the same cached component objects.
        internal sealed class EntityVisits
        {
            internal ConcurrentDictionary<EntityNodeKey, EntityNodeValue> Nodes { get; } = new();
            private int invalid;

            internal bool TryVisit(EntityNodeKey key, EntityNodeValue value)
            {
                if (value.EntityPtr != IntPtr.Zero && this.Nodes.TryAdd(key, value))
                    return true;

                Interlocked.Exchange(ref this.invalid, 1);
                return false;
            }

            internal bool IsComplete(int expected) =>
                Volatile.Read(ref this.invalid) == 0 && expected > 0 && this.Nodes.Count == expected;
        }

        // A tree can change while the player is moving. Discard the failed copy in full.
        // Only two new, complete traversals of the same stable list may replace it.
        internal static bool TryRecoverEntities(AreaInstanceOffsets original,
            Func<AreaInstanceOffsets> readArea, Func<StdMap, EntityVisits> copy, out EntityVisits result)
        {
            result = null;
            var tree = original.Entities.AwakeEntities;
            if (original.CurrentAreaHash == 0 || original.PlayerInfo.LocalPlayerPtr <= 0 ||
                original.PlayerInfo.ServerDataPtr <= 0 || tree.Head <= 0 || tree.Size is <= 0 or > 100000)
                return false;

            bool SameOwner(AreaInstanceOffsets sample) =>
                sample.CurrentAreaHash == original.CurrentAreaHash &&
                sample.PlayerInfo.LocalPlayerPtr == original.PlayerInfo.LocalPlayerPtr &&
                sample.PlayerInfo.ServerDataPtr == original.PlayerInfo.ServerDataPtr &&
                sample.Entities.AwakeEntities.Head == tree.Head;

            var start = readArea();
            var fresh = start.Entities.AwakeEntities;
            if (!SameOwner(start) || fresh.Size is <= 0 or > 100000) return false;
            var first = copy(fresh);
            if (!first.IsComplete(fresh.Size)) return false;

            var middle = readArea();
            if (!SameOwner(middle) || middle.Entities.AwakeEntities.Size != fresh.Size) return false;
            var second = copy(fresh);
            if (!second.IsComplete(fresh.Size)) return false;
            foreach (var (key, value) in first.Nodes)
                if (!second.Nodes.TryGetValue(key, out var other) || other.EntityPtr != value.EntityPtr)
                    return false;

            var end = readArea();
            if (!SameOwner(end) || end.Entities.AwakeEntities.Size != fresh.Size) return false;
            result = second;
            return true;
        }

        internal bool EntitySnapshotComplete { get; private set; }

        private bool UpdateEntities(
            in AreaInstanceOffsets area,
            ConcurrentDictionary<EntityNodeKey, Entity> data,
            bool addToCache)
        {
            var reader = Core.Process.Handle;
            var dc = Core.GHSettings.DisableAllCounters;
            var areaDetails = Core.States.InGameStateObject.CurrentWorldInstance.AreaDetails;
            if (Core.GHSettings.DisableEntityProcessingInTownOrHideout &&
                (areaDetails.IsHideout || areaDetails.IsTown))
            {
                this.NetworkBubbleEntityCount = 0;
                return true;
            }

            // Finish validating the native tree before touching any cached entity.
            EntityVisits Copy(StdMap tree)
            {
                var snapshot = new EntityVisits();
                reader.ReadStdMap<EntityNodeKey, EntityNodeValue>(tree, 100000, false, snapshot.TryVisit);
                return snapshot;
            }

            var visits = Copy(area.Entities.AwakeEntities);
            if (!visits.IsComplete(this.ExpectedEntityCount))
            {
                var address = this.Address;
                AreaInstanceOffsets ReadArea() => address == this.Address &&
                    reader.TryReadMemory(address, out AreaInstanceOffsets sample) ? sample : default;
                if (!TryRecoverEntities(area, ReadArea, Copy, out visits)) return false;
                this.ExpectedEntityCount = visits.Nodes.Count;
            }

            this.uselesssEntities = 0;
            Parallel.ForEach(data, (kv) =>
            {
                if (kv.Value.IsValid)
                {
                    if (dc == false && kv.Value.EntityState == EntityStates.Useless)
                    {
                        Interlocked.Increment(ref this.uselesssEntities);
                    }
                }
                else
                {
                    if (kv.Value.EntityState == EntityStates.MonsterFriendly ||
                        (kv.Value.CanExplodeOrRemovedFromGame &&
                        this.Player.DistanceFrom(kv.Value) < AreaInstanceConstants.NETWORK_BUBBLE_RADIUS))
                    {
                        // This logic isn't perfect in case something happens to the entity before
                        // we can cache the location of that entity. In that case we will just
                        // delete that entity anyway. This activity is fine as long as it doesn't
                        // crash the GameHelper. This logic is to detect if entity exploded due to
                        // explodi-chest or just left the network bubble since entity leaving network
                        // bubble is same as entity exploded.
                        data.TryRemove(kv.Key, out _);
                        if (dc == false)
                        {
                            Interlocked.Increment(ref this.totalEntityRemoved);
                        }
                    }
                }

                kv.Value.IsValid = false;
            });

            var options = new ParallelOptions { MaxDegreeOfParallelism = Core.GHSettings.EntityReaderMaxDegreeOfParallelism };
            Parallel.ForEach(visits.Nodes, options, entry =>
            {
                var (key, value) = entry;

                if (!Core.GHSettings.ProcessAllRenderableEntities && !EntityFilter.IgnoreVisualsAndDecorations(key))
                {
                    return;
                }

                if (data.TryGetValue(key, out var entity))
                {
                    entity.Address = value.EntityPtr;
                }
                else
                {
                    entity = new Entity(value.EntityPtr);
                    if (!string.IsNullOrEmpty(entity.Path))
                    {
                        data[key] = entity;
                        if (addToCache)
                        {
                            this.AddToCacheParallel(key, entity.Path);
                        }
                    }
                    else
                    {
                        entity = null;
                    }
                }

                entity?.UpdateNearby(this.Player);
            });

            this.NetworkBubbleEntityCount = dc ? 0 : this.ExpectedEntityCount;
            return true;
        }

        private Dictionary<string, List<Vector2>> GetTgtFileData()
        {
            var reader = Core.Process.Handle;
            var tileData = reader.ReadStdVector<TileStructure>(this.TerrainMetadata.TileDetailsPtr);
            var ret = new Dictionary<string, List<Vector2>>();
            object mylock = new();
            Parallel.For(
                0,
                tileData.Length,
                // happens on every thread, rather than every iteration.
                () => new Dictionary<string, List<Vector2>>(),
                // happens on every iteration.
                (tileNumber, _, localstate) =>
                {
                    var tile = tileData[tileNumber];
                    var tgtFile = reader.ReadMemory<TgtFileStruct>(tile.TgtFilePtr);
                    var tgtName = reader.ReadStdWString(tgtFile.TgtPath);
                    if (string.IsNullOrEmpty(tgtName))
                    {
                        return localstate;
                    }

                    if (tile.RotationSelector % 2 == 0)
                    {
                        tgtName += $"x:{tile.tileIdX}-y:{tile.tileIdY}";
                    }
                    else
                    {
                        tgtName += $"x:{tile.tileIdY}-y:{tile.tileIdX}";
                    }

                    var loc = new Vector2
                    {
                        Y = (tileNumber / this.TerrainMetadata.TotalTiles.X) * TileStructure.TileToGridConversion,
                        X = (tileNumber % this.TerrainMetadata.TotalTiles.X) * TileStructure.TileToGridConversion
                    };

                    if (localstate.ContainsKey(tgtName))
                    {
                        localstate[tgtName].Add(loc);
                    }
                    else
                    {
                        localstate[tgtName] = new() { loc };
                    }

                    return localstate;
                },
                finalresult => // happens on every thread, rather than every iteration.
                {
                    lock (mylock)
                    {
                        foreach (var kv in finalresult)
                        {
                            if (!ret.TryGetValue(kv.Key, out var value))
                            {
                                value = new();
                                ret[kv.Key] = value;
                            }

                            value.AddRange(kv.Value);
                        }
                    }
                });

            return ret;
        }

        private float[][] GetTerrainHeight()
        {
            var rotationHelper = Core.RotationSelector.Values;
            var rotatorMetrixHelper = Core.RotatorHelper.Values;
            var reader = Core.Process.Handle;
            var tileData = reader.ReadStdVector<TileStructure>(this.TerrainMetadata.TileDetailsPtr);
            var subTileHeightCache = new ConcurrentDictionary<IntPtr, sbyte[]>();
            Parallel.For(0, tileData.Length, index =>
            {
                var val = tileData[index];
                subTileHeightCache.AddOrUpdate(
                    val.SubTileDetailsPtr,
                    addr =>
                    {
                        var subTileData = reader.ReadMemory<SubTileStruct>(addr);
                        var subTileHeightData = reader.ReadStdVector<sbyte>(subTileData.SubTileHeight);
                        return subTileHeightData;
                    },
                    (addr, data) => data);
            });

            var gridSizeX = (int)this.TerrainMetadata.TotalTiles.X * TileStructure.TileToGridConversion;
            var gridSizeY = (int)this.TerrainMetadata.TotalTiles.Y * TileStructure.TileToGridConversion;
            var result = new float[gridSizeY][];
            Parallel.For(0, gridSizeY, y =>
            {
                result[y] = new float[gridSizeX];
                for (var x = 0; x < gridSizeX; x++)
                {
                    var tileDataIndex = (y / TileStructure.TileToGridConversion) * ((int)this.TerrainMetadata.TotalTiles.X);
                    tileDataIndex += x / TileStructure.TileToGridConversion;
                    var subTileHeight = 0;
                    if (tileDataIndex < tileData.Length)
                    {
                        var mytiledata = tileData[tileDataIndex];
                        if (subTileHeightCache.TryGetValue(mytiledata.SubTileDetailsPtr, out var subTileHeightsArray))
                        {
                            var gridXremaining = x % TileStructure.TileToGridConversion;
                            var gridYremaining = y % TileStructure.TileToGridConversion;

                            var (finalRotatedX, finalRotatedY) = RotateGridCell(
                                gridXremaining, gridYremaining, mytiledata.RotationSelector, rotationHelper, rotatorMetrixHelper);
                            subTileHeight = this.GetSubTerrainHeight(subTileHeightsArray, finalRotatedY, finalRotatedX);
                            result[y][x] = mytiledata.TileHeight * (float)this.TerrainMetadata.TileHeightMultiplier + subTileHeight;
                            result[y][x] = result[y][x] * TerrainStruct.TileHeightFinalMultiplier * -1;
                        }
                    }
                }
            });

            return result;
        }

        private static (int X, int Y) RotateGridCell(int x, int y, byte selector, byte[] selectors, byte[] rotations)
        {
            // Each rotation needs three bytes. Leave the cell unrotated on an incomplete read.
            if (selector >= selectors.Length)
            {
                return (x, y);
            }

            var start = selectors[selector] * 3;
            if (start + 2 >= rotations.Length)
            {
                return (x, y);
            }

            var axis = rotations[start];
            var xIndex = axis * 2 + rotations[start + 1];
            var yIndex = (axis == 0 ? 2 : 0) + rotations[start + 2];
            var last = TileStructure.TileToGridConversion - 1;
            ReadOnlySpan<int> coordinates = [last - x, x, last - y, y];
            return xIndex < coordinates.Length && yIndex < coordinates.Length
                ? (coordinates[xIndex], coordinates[yIndex])
                : (x, y);
        }

        private int GetSubTerrainHeight(sbyte[] subterrainheightarray, int y, int x)
        {
            if (x < 0 || y < 0 || x >= TileStructure.TileToGridConversion || y >= TileStructure.TileToGridConversion)
            {
                return 0;
            }

            var index = y * TileStructure.TileToGridConversion + x;
            if (subterrainheightarray.Length == 0)
            {
                return 0;
            }

#if true
            var arrayLength = subterrainheightarray.Length;
            switch (arrayLength)
            {
                case 0x01:
                    return subterrainheightarray[0];
                case 0x45:
                    return subterrainheightarray[(byte)subterrainheightarray[(index >> 3) + 2] >> ((index & 7) << 0) & 0x01];
                case 0x89:
                    return subterrainheightarray[(byte)subterrainheightarray[(index >> 2) + 4] >> ((index & 3) << 1) & 0x03];
                case 0x119:
                    return subterrainheightarray[(byte)subterrainheightarray[(index >> 1) + 16] >> ((index & 1) << 2) & 0xF];
                default:
                    if (arrayLength > index)
                    {
                        return subterrainheightarray[index];
                    }
                    else
                    {
                        throw new Exception($"SubterrainHeightArray Length {arrayLength} less-than index {index}");
                    }
            }
#else
            return 0;
#endif
        }

        /// <summary>
        ///     knows how to clean up the <see cref="AreaInstance"/> class.
        /// </summary>
        /// <param name="isAreaChange">
        ///     true in case it's a cleanup due to area change otherwise false.
        /// </param>
        private void Cleanup(bool isAreaChange)
        {
            this.totalEntityRemoved = 0;
            this.uselesssEntities = 0;
            this.AwakeEntities.Clear();
            this.EntityCaches.ForEach((e) => e.Clear());

            if (!isAreaChange)
            {
                this.environmentPtr = default;
                this.environments.Clear();
                this.CurrentAreaLevel = 0;
                this.AreaHash = string.Empty;
                this.ServerDataObject.Address = IntPtr.Zero;
                this.Player.Address = IntPtr.Zero;
                this.EntitySnapshotComplete = false;
                this.ExpectedEntityCount = 0;
                this.NetworkBubbleEntityCount = 0;
                this.TerrainMetadata = default;
                this.GridHeightData = Array.Empty<float[]>();
                this.GridWalkableData = Array.Empty<byte>();
                this.TgtTilesLocations.Clear();
            }
        }

        private IEnumerator<Wait> OnPerFrame()
        {
            while (true)
            {
                yield return new Wait(GameHelperEvents.PerFrameDataUpdate);
                if (this.Address != IntPtr.Zero)
                {
                    ReaderSession.Updates.Refresh(this, this.UpdateData);
                }
            }
        }

        internal IntPtr EnvironmentAddress => this.environmentPtr.First;
        internal IReadOnlyList<int> Environments => this.environments;
        internal int TotalEntityRemoved => this.totalEntityRemoved;
    }
}
