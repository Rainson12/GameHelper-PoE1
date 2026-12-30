// <copyright file="JsonHelper.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.Utils
{
    using System;
    using System.IO;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteEnums.Entity;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Converters;

    /// <summary>
    ///     Utility functions to help read/write to Json files.
    /// </summary>
    internal static class JsonHelper
    {
        // These two enums used to carry StringEnumConverter attributes in the overlay.
        // Keep their wire format here so the shared models require no JSON library.
        private sealed class FilterEnumConverter : StringEnumConverter
        {
            public override bool CanConvert(Type objectType)
            {
                var type = Nullable.GetUnderlyingType(objectType) ?? objectType;
                return type == typeof(EntityFilterType) || type == typeof(Rarity);
            }
        }

        private static readonly JsonSerializerSettings Settings = new()
        {
            Converters = { new FilterEnumConverter() },
        };

        /// <summary>
        ///     Creates new instance or load from the file if file exists.
        /// </summary>
        /// <typeparam name="T">Class name to (De)serialize.</typeparam>
        /// <param name="file">file to load from.</param>
        /// <returns>class objecting containing the data (if data exits).</returns>
        public static T CreateOrLoadJsonFile<T>(FileInfo file)
            where T : new()
        {
            file.Refresh();
            file.Directory.Create();
            if (file.Exists)
            {
                var content = File.ReadAllText(file.FullName);
                return JsonConvert.DeserializeObject<T>(content, Settings);
            }

            T obj = new();
            SafeToFile(obj, file);
            return obj;
        }

        /// <summary>
        ///     Save the class object into the file.
        /// </summary>
        /// <param name="classObject">class object to save in the file.</param>
        /// <param name="file">file to save in.</param>
        public static void SafeToFile(object classObject, FileInfo file)
        {
            var content = JsonConvert.SerializeObject(classObject, Formatting.Indented, Settings);
            File.WriteAllText(file.FullName, content);
        }
    }
}