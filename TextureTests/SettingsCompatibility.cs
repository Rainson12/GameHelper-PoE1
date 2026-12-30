using System.Text.Json;

internal static class SettingsCompatibility
{
    internal static void Check()
    {
        // Exercise the real desktop state type, including its inherited reader fields.
        // Use a private file so this check never opens or changes the user's settings.
        var host = typeof(GameHelper.Core).Assembly;
        var helper = host.GetType("GameHelper.Utils.JsonHelper", throwOnError: true);
        var state = host.GetType("GameHelper.Settings.State", throwOnError: true);
        var load = helper.GetMethod("CreateOrLoadJsonFile").MakeGenericMethod(state);
        var save = helper.GetMethod("SafeToFile");
        var file = new FileInfo(Path.GetTempFileName());
        try
        {
            File.WriteAllText(file.FullName, """
                {
                  "PoiMonstersCategories": [
                    {"Item1":"PATHANDRARITY", "Item2":"Metadata/Test", "Item3":"Rare", "Item4":7}
                  ],
                  "PoiMonstersCategories2": [
                    {"Item1":"PATHANDSTAT", "Item2":"Metadata/Test", "Item3":"Unique", "Item4":741, "Item5":3},
                    {"Item1":3, "Item2":"TestMod", "Item3":1, "Item4":741, "Item5":2}
                  ]
                }
                """);

            var settings = load.Invoke(null, [file]);
            save.Invoke(null, [settings, file]);
            using var json = JsonDocument.Parse(File.ReadAllText(file.FullName));
            var legacy = json.RootElement.GetProperty("PoiMonstersCategories")[0];
            var current = json.RootElement.GetProperty("PoiMonstersCategories2");
            VerifyNames(legacy, "PATHANDRARITY", "Rare");
            VerifyNames(current[0], "PATHANDSTAT", "Unique");
            VerifyNames(current[1], "MODANDRARITY", "Magic");
            // GameStats 741 is a defined member. A blanket enum converter would write its name.
            if (current[0].GetProperty("Item4").GetInt32() != 741 || current[1].GetProperty("Item4").GetInt32() != 741)
                throw new InvalidOperationException("The GameStats field must stay numeric.");

            if (typeof(GameHelper.RemoteEnums.Rarity).Assembly.GetReferencedAssemblies().Any(a => a.Name == "Newtonsoft.Json"))
                throw new InvalidOperationException("The reader must remain independent of Newtonsoft.Json.");
            Console.WriteLine("Verified legacy and current monster-filter settings formats.");
        }
        finally
        {
            file.Delete();
        }
    }

    private static void VerifyNames(JsonElement row, string filter, string rarity)
    {
        if (row.GetProperty("Item1").GetString() != filter || row.GetProperty("Item3").GetString() != rarity)
            throw new InvalidOperationException("The monster filter type and rarity must retain their original names.");
    }
}
