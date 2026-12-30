// <copyright file="RemoteObjectPropertyDetail.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.Utils
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using GameHelper.RemoteObjects;

    /// <summary>Desktop-only traversal of the reader model tree and the static overlay facade.</summary>
    internal readonly record struct RemoteObjectPropertyDetail(string Name, RemoteObjectBase Value)
    {
        internal static IEnumerable<RemoteObjectPropertyDetail> Enumerate(Type type, RemoteObjectBase instance)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic |
                (instance == null ? BindingFlags.Static : BindingFlags.Instance);
            foreach (var property in type.GetProperties(flags))
            {
                // Check the declaration first. Evaluating unrelated getters can initiate game reads.
                if (property.GetMethod == null || property.GetIndexParameters().Length != 0 ||
                    !typeof(RemoteObjectBase).IsAssignableFrom(property.PropertyType) ||
                    property.IsDefined(typeof(RemoteObjectBase.SkipImGuiReflection), true))
                    continue;

                if (property.GetValue(instance) is RemoteObjectBase child)
                    yield return new(property.Name, child);
            }
        }
    }
}
