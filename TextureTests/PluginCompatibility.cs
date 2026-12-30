using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;

internal static class PluginCompatibility
{
    internal static void Check(Assembly host, Type loader, string root, string legacyRoot)
    {
        var reader = typeof(GameHelper.RemoteObjects.GameStates).Assembly;
        Require(reader.GetName().Name == "GameHelper.Reader" && reader != host, "Duplicate game model in overlay.");
        Require(typeof(GameHelper.GameProcess).Assembly == reader &&
            typeof(GameHelper.CoroutineEvents.RemoteEvents).Assembly == reader &&
            typeof(GameHelper.Utils.MathHelper).Assembly == reader, "Unexpected shared model assembly.");
        var forwarded = host.GetForwardedTypes();
        Require(forwarded.Length > 0 && forwarded.All(t => t.Assembly == reader), "Invalid host type forwarders.");

        // Resolve against a directory that actually contains copies of the shared assemblies.
        // Using only the usual sparse plugin directory would pass even with an unguarded loader.
        string component = Path.Combine(root, "GameHelper.dll");
        var resolver = new AssemblyDependencyResolver(component);
        var probe = (AssemblyLoadContext)Activator.CreateInstance(loader, component);
        foreach (var name in new[] { "GameHelper", "GameHelper.Reader", "GameOffsets", "Coroutine",
                     "ImGui.NET", "ClickableTransparentOverlay", "SkiaSharp" })
        {
            var id = new AssemblyName(name);
            Require(resolver.ResolveAssemblyToPath(id) != null, $"Missing local test copy of {name}.");
            Require(probe.LoadFromAssemblyName(id) == AssemblyLoadContext.Default.LoadFromAssemblyName(id),
                $"{name} loaded a private copy of a shared dependency.");
        }

        var local = new AssemblyName("Newtonsoft.Json");
        Require(AssemblyLoadContext.GetLoadContext(probe.LoadFromAssemblyName(local)) == probe,
            "Private dependencies must continue to resolve in their own plugin context.");
        Console.WriteLine($"Verified shared plugin dependencies and {forwarded.Length} forwarded types.");
        if (legacyRoot == null) return;

        // Only read metadata from the old host. It must never enter the default context.
        using var baseline = new PEReader(File.OpenRead(Path.Combine(legacyRoot, "GameHelper.dll")));
        var original = baseline.GetMetadataReader();
        var publicModels = new HashSet<string>();
        foreach (var handle in original.TypeDefinitions)
        {
            var type = original.GetTypeDefinition(handle);
            if ((type.Attributes & TypeAttributes.VisibilityMask) != TypeAttributes.Public) continue;
            string ns = original.GetString(type.Namespace);
            string fullName = ns + "." + original.GetString(type.Name);
            if (ns.StartsWith("GameHelper.Remote", StringComparison.Ordinal) ||
                ns is "GameHelper.Cache" or "GameHelper.CoroutineEvents" ||
                fullName is "GameHelper.GameProcess" or "GameHelper.Utils.MathHelper")
                publicModels.Add(fullName);
        }
        Require(publicModels.Count > 0 && publicModels.IsSubsetOf(forwarded.Select(t => t.FullName)),
            "A public model from the original host has no forwarder.");
        foreach (string name in publicModels)
            Require(host.GetType(name, throwOnError: true).Assembly == reader, $"Missing reader identity for {name}.");

        var radar = Path.GetFullPath(Path.Combine(legacyRoot, "Plugins", "Radar", "Radar.dll"));
        var context = (AssemblyLoadContext)Activator.CreateInstance(loader, radar);
        var plugin = context.LoadFromAssemblyPath(radar);
        Require(plugin.GetReferencedAssemblies().All(a => a.Name != reader.GetName().Name),
            "Use a Radar binary built before GameHelper.Reader was shared.");
        Require(plugin.GetTypes().Any(t => t.BaseType?.IsGenericType == true &&
            t.BaseType.GetGenericTypeDefinition() == typeof(GameHelper.Plugin.PCore<>)), "Old plugin base type mismatch.");

        // Resolve the original IL tokens, including method signatures on the Core facade,
        // without executing any plugin callbacks, starting the game or scheduling a coroutine.
        using var pe = new PEReader(File.OpenRead(radar));
        var metadata = pe.GetMetadataReader();
        var contracts = new HashSet<EntityHandle>();
        int models = 0, coroutines = 0, members = 0;
        foreach (var handle in metadata.TypeReferences)
        {
            var reference = metadata.GetTypeReference(handle);
            if (reference.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
            var scope = metadata.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope);
            string source = metadata.GetString(scope.Name);
            if (source is not ("GameHelper" or "Coroutine" or "GameOffsets")) continue;
            var resolved = plugin.ManifestModule.ResolveType(MetadataTokens.GetToken(handle));
            Require(AssemblyLoadContext.GetLoadContext(resolved.Assembly) == AssemblyLoadContext.Default,
                $"{resolved.FullName} escaped the default load context.");
            if (source == "GameHelper" && resolved.Assembly == reader) models++;
            if (source == "Coroutine" && resolved.Assembly == typeof(Coroutine.CoroutineHandler).Assembly) coroutines++;
            contracts.Add(handle);
        }
        foreach (var handle in metadata.MemberReferences)
        {
            if (!contracts.Contains(metadata.GetMemberReference(handle).Parent)) continue;
            Require(plugin.ManifestModule.ResolveMember(MetadataTokens.GetToken(handle)) != null, "Missing legacy member.");
            members++;
        }
        Require(models > 0 && coroutines > 0 && members > 0, "Legacy plugin did not exercise the migrated contracts.");
        Console.WriteLine($"Original Radar linked {models} reader types, {coroutines} Coroutine types and {members} members.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
