using System.Globalization;
using System.Reflection.PortableExecutable;
using Mono.Cecil;

// Inspect the binaries as data. Never load the overlay, launcher or plugins into this process.
if (args.Length != 2 || !args.All(Directory.Exists))
{
    Console.Error.WriteLine("Usage: Verification <reference release directory> <rebuilt Release directory>");
    return 2;
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var managed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "GameHelper.dll", "GameHelper.Reader.dll", "GameOffsets.dll", "Launcher.dll", "ClickableTransparentOverlay.dll"
};
foreach (var plugin in new[] { "AutoHotKeyTrigger", "HealthBars", "PreloadAlert", "Radar", "WorldDrawing" })
{
    managed.Add(Path.Combine("Plugins", plugin, plugin + ".dll"));
}

var files = Directory.EnumerateFiles(args[0], "*", SearchOption.AllDirectories)
    .Where(path => !path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
    .Select(path => Path.GetRelativePath(args[0], path))
    .Union(managed).Union(new[] { "Launcher.exe", "GameHelper.exe" }).Order();
int failures = 0, identical = 0, methods = 0, bodies = 0, fields = 0;
foreach (var file in files)
{
    var original = Path.Combine(args[0], file);
    var rebuilt = Path.Combine(args[1], file);
    if (!File.Exists(original) || !File.Exists(rebuilt))
    {
        Mismatch($"Missing file {file}");
        continue;
    }

    if (managed.Contains(file))
    {
        using var expected = ModuleDefinition.ReadModule(original);
        using var actual = ModuleDefinition.ReadModule(rebuilt);
        var left = Describe(expected);
        var right = Describe(actual);
        var before = failures;
        foreach (var member in left.Keys.Union(right.Keys))
        {
            if (left.GetValueOrDefault(member) != right.GetValueOrDefault(member))
            {
                Mismatch($"{file} {member}");
            }
        }

        var types = expected.GetTypes().ToArray();
        var count = types.Sum(t => t.Methods.Count);
        fields += types.Sum(t => t.Fields.Count);
        methods += count;
        bodies += types.Sum(t => t.Methods.Count(m => m.HasBody));
        Console.WriteLine($"{expected.Name,-24} {types.Length,4} types  {count,4} methods  {failures - before} differences");
    }
    else if (file is "Launcher.exe" or "GameHelper.exe")
    {
        using var expected = new PEReader(File.OpenRead(original));
        using var actual = new PEReader(File.OpenRead(rebuilt));
        if (expected.PEHeaders.PEHeader?.Subsystem != actual.PEHeaders.PEHeader?.Subsystem ||
            expected.PEHeaders.CoffHeader.Machine != actual.PEHeaders.CoffHeader.Machine ||
            !expected.GetSectionData(".text").GetContent().SequenceEqual(actual.GetSectionData(".text").GetContent()))
        {
            Mismatch($"{file} native apphost");
        }
    }
    else if (!File.ReadAllBytes(original).AsSpan().SequenceEqual(File.ReadAllBytes(rebuilt)))
    {
        Mismatch(file);
    }
    else
    {
        identical++;
    }
}

Console.WriteLine($"{fields} fields, {methods} methods ({bodies} IL bodies), {identical} byte-identical supporting files.");
Console.WriteLine($"{failures} differences.");
return failures == 0 ? 0 : 1;

void Mismatch(string message)
{
    failures++;
    Console.Error.WriteLine($"Mismatch: {message}");
}

static Dictionary<string, string> Describe(ModuleDefinition module)
{
    // Symbolic references keep differences in metadata token numbering out of the comparison.
    var entries = new Dictionary<string, string>
    {
        ["assembly"] = $"{module.Assembly.FullName} {module.Architecture} {module.Kind} {module.EntryPoint}",
        ["attributes"] = string.Join(",", module.Assembly.CustomAttributes
            .Where(a => a.AttributeType.FullName != "System.Reflection.AssemblyInformationalVersionAttribute")
            .Select(a => $"{a.Constructor} {Convert.ToHexString(a.GetBlob())}")),
        ["references"] = string.Join("\n", module.AssemblyReferences.Select(r => r.FullName).Order())
    };
    foreach (var type in module.GetTypes())
    {
        var interfaces = string.Join(",", type.Interfaces.Select(i => i.InterfaceType.FullName));
        entries.Add(type.FullName, $"{type.Attributes} {type.BaseType} {type.PackingSize} {type.ClassSize} {interfaces} {Attributes(type)}");
        for (var index = 0; index < type.Fields.Count; index++)
        {
            var field = type.Fields[index];
            // Field order matters even without explicit offsets on sequential structs.
            entries.Add(field.FullName, $"{index} {field.Attributes} {field.Offset} {field.HasConstant} {field.Constant} " +
                $"{Convert.ToHexString(field.InitialValue)} {Attributes(field)}");
        }

        foreach (var property in type.Properties)
        {
            entries.Add(property.FullName, $"{property.Attributes} {property.GetMethod} {property.SetMethod} {Attributes(property)}");
        }

        foreach (var evt in type.Events)
        {
            entries.Add(evt.FullName, $"{evt.Attributes} {evt.AddMethod} {evt.RemoveMethod} {Attributes(evt)}");
        }

        foreach (var method in type.Methods)
        {
            var import = method.PInvokeInfo;
            var parameters = method.Parameters.Select(p => $"{p.Name} {p.Attributes} {p.Constant} {Attributes(p)}");
            entries.Add(method.FullName, $"{method.Attributes} {method.ImplAttributes} {Attributes(method)} " +
                $"{import?.Module.Name} {import?.EntryPoint} {import?.Attributes} {string.Join(",", parameters)}");
            if (!method.HasBody)
            {
                continue;
            }

            var body = method.Body;
            var locals = string.Join(",", body.Variables.Select(v => v.VariableType.FullName));
            var handlers = body.ExceptionHandlers.Select(h =>
                $"{h.HandlerType} {h.CatchType} {h.TryStart?.Offset}-{h.TryEnd?.Offset} " +
                $"{h.HandlerStart?.Offset}-{h.HandlerEnd?.Offset} {h.FilterStart?.Offset}");
            entries.Add(method.FullName + " IL", $"{body.InitLocals} {body.MaxStackSize} {locals} {string.Join(",", handlers)}\n" +
                string.Join("\n", body.Instructions.Select(i => i.ToString())));
        }
    }

    return entries;
}

static string Attributes(ICustomAttributeProvider member) =>
    string.Join(",", member.CustomAttributes.Select(a => $"{a.Constructor} {Convert.ToHexString(a.GetBlob())}"));
