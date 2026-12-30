namespace GameHelper.Plugin
{
    using System.Reflection;
    using System.Runtime.Loader;

    internal class PluginAssemblyLoadContext : AssemblyLoadContext
    {
        private static readonly System.Collections.Generic.HashSet<string> SharedAssemblies =
            new(System.StringComparer.OrdinalIgnoreCase)
            {
                "GameHelper", "GameHelper.Reader", "GameOffsets", "Coroutine",
                "ImGui.NET", "ClickableTransparentOverlay", "SkiaSharp",
            };

        private readonly AssemblyDependencyResolver resolver;

        public PluginAssemblyLoadContext(string assemblyLocation)
        {
            this.resolver = new AssemblyDependencyResolver(assemblyLocation);
        }

        protected override Assembly Load(AssemblyName assemblyName)
        {
            // A plugin-local copy of a shared contract would split type identities and
            // Coroutine's static scheduler. Keep private dependencies local as before.
            if (SharedAssemblies.Contains(assemblyName.Name))
            {
                return Default.LoadFromAssemblyName(assemblyName);
            }

            var path = this.resolver.ResolveAssemblyToPath(assemblyName);
            if (path != null)
            {
                return this.LoadFromAssemblyPath(path);
            }

            return null;
        }
    }
}
