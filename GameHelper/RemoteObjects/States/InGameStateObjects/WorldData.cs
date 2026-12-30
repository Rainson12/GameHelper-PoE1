// <copyright file="WorldData.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.States.InGameStateObjects
{
    using System;
    using System.Collections.Generic;
    using System.Numerics;
    using Coroutine;
    using GameHelper.CoroutineEvents;
    using GameHelper.RemoteObjects.FilesStructures;
    using GameOffsets.Natives;
    using GameOffsets.Objects.States.InGameState;

    /// <summary>
    ///     Points to InGameState -> WorldData object.
    /// </summary>
    public class WorldData : RemoteObjectBase
    {
        private IntPtr areaDetailsPtrCache = IntPtr.Zero;
        /// <summary>
        ///     Gets the World to Screen Matrix.
        /// </summary>
        public Matrix4x4 Projection { get; private set; } = Matrix4x4.Identity;

        /// <summary>
        ///     Gets the Area Details.
        /// </summary>
        public WorldAreaDat AreaDetails { get; } = new(IntPtr.Zero);

        /// <summary>
        ///     Converts the World position to Screen location.
        /// </summary>
        /// <param name="worldPosition">3D world position of the entity.</param>
        /// <returns>screen location of the entity.</returns>
        public Vector2 WorldToScreen(StdTuple3D<float> worldPosition) =>
            this.WorldToScreen(worldPosition, worldPosition.Z);

        /// <summary>
        ///     Converts the World position to Screen location.
        /// </summary>
        /// <param name="worldPosition">3D world position of the entity.</param>
        /// <param name="height">height value (e.g. terrain heigh or entity Z axis)</param>
        /// <returns>screen location of the entity.</returns>
        public Vector2 WorldToScreen(StdTuple3D<float> worldPosition, float height)
        {
            var result = Vector2.Zero;
            if (this.Address == IntPtr.Zero)
            {
                return result;
            }

            Vector4 temp0 = new(worldPosition.X, worldPosition.Y, height, 1.0f);
            temp0 = Vector4.Transform(temp0, this.Projection);
            temp0 /= temp0.W;
            result.X = (temp0.X + 1.0f) * (Core.Process.WindowArea.Width / 2.0f);
            result.Y = (1.0f - temp0.Y) * (Core.Process.WindowArea.Height / 2.0f);
            return result;
        }

        /// <summary>
        ///     Converts the World position to Screen location.
        /// </summary>
        /// <param name="worldPosition">3D world position of the entity.</param>
        /// <param name="height">height value (e.g. terrain heigh or entity Z axis)</param>
        /// <returns>screen location of the entity.</returns>
        public Vector2 WorldToScreen(Vector2 worldPosition, float height)
        {
            var result = Vector2.Zero;
            if (this.Address == IntPtr.Zero)
            {
                return result;
            }

            Vector4 temp0 = new(worldPosition.X, worldPosition.Y, height, 1.0f);
            temp0 = Vector4.Transform(temp0, this.Projection);
            temp0 /= temp0.W;
            result.X = (temp0.X + 1.0f) * (Core.Process.WindowArea.Width / 2.0f);
            result.Y = (1.0f - temp0.Y) * (Core.Process.WindowArea.Height / 2.0f);
            return result;
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="WorldData" /> class.
        /// </summary>
        /// <param name="address">address of the remote memory object.</param>
        internal WorldData(IntPtr address)
            : base(address)
        {
            Core.CoroutinesRegistrar.Add(CoroutineHandler.Start(
                this.OnPerFrame(), "[AreaInstance] Update World Data"));
        }

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            this.areaDetailsPtrCache = IntPtr.Zero;
            this.AreaDetails.Address = IntPtr.Zero;
            this.Projection = Matrix4x4.Identity;
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<WorldDataOffset>(this.Address);
            if (this.areaDetailsPtrCache != data.WorldAreaDetailsPtr || this.AreaDetails.Address == IntPtr.Zero)
            {
                var areaInfo = reader.ReadMemory<WorldAreaDetailsStruct>(data.WorldAreaDetailsPtr);
                this.AreaDetails.Address = areaInfo.WorldAreaDetailsRowPtr;
                this.areaDetailsPtrCache = data.WorldAreaDetailsPtr;
            }

            this.Projection = data.CameraStructurePtr.WorldToScreenMatrix;
        }

        private IEnumerator<Wait> OnPerFrame()
        {
            while (true)
            {
                yield return new Wait(GameHelperEvents.PostPerFrameDataUpdate);
                if (this.Address != IntPtr.Zero)
                {
                    ReaderSession.Updates.Refresh(this, this.UpdateData);
                }
            }
        }
    }
}
