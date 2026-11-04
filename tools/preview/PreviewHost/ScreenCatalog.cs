using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Preview.Contract;

namespace PreviewHost;

/// <summary>
/// Loads a previews assembly and finds the screens it offers.
/// </summary>
/// <remarks>
/// A plugin's previews assembly is not self-contained: it references its own plugin assembly, this
/// repository's <c>Preview.Contract</c>, and the Dalamud assemblies it was built against. The context
/// below resolves those from three places — the assembly's own directory (where its build copied them),
/// the same <c>Hooks\dev</c> folder the reference came from, and whatever the harness already loaded —
/// which is what lets the renderer live outside the game.
///
/// Anything already loaded by the default context is deliberately left to it. Loading a second copy of
/// <c>Preview.Contract.dll</c> would give the harness a different <c>IPreviewScreen</c> type from the
/// one the previews implement, and every screen would silently disappear instead of being found.
/// </remarks>
internal sealed class ScreenCatalog
{
    private readonly List<ScreenFactory> factories = [];

    private ScreenCatalog()
    {
    }

    /// <summary>How many screens were discovered.</summary>
    internal int Count => factories.Count;

    /// <summary>Discovers the screens in <paramref name="assemblyPath"/>, ordered by name.</summary>
    /// <param name="assemblyPath">The previews assembly to load.</param>
    /// <param name="contractDirectory">Where <c>Preview.Contract.dll</c> lives, as a last resort.</param>
    /// <returns>The catalog, which may be empty.</returns>
    internal static ScreenCatalog Load(string assemblyPath, string contractDirectory)
    {
        var fullPath = Path.GetFullPath(assemblyPath);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"no previews assembly at '{fullPath}'.", fullPath);
        }

        var directories = new List<string> { Path.GetDirectoryName(fullPath)! };

        foreach (var extra in new[] { DalamudHooks.Directory, contractDirectory })
        {
            if (!string.IsNullOrEmpty(extra) && !directories.Contains(extra, StringComparer.OrdinalIgnoreCase))
            {
                directories.Add(extra);
            }
        }

        var context = new PreviewLoadContext(directories);
        var assembly = context.LoadFromAssemblyPath(fullPath);
        var catalog = new ScreenCatalog();

        foreach (var type in Types(assembly).Where(IsScreen).OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            catalog.factories.Add(new ScreenFactory(type));
        }

        return catalog;
    }

    /// <summary>Creates every discovered screen, so the caller can render them in name order.</summary>
    /// <returns>One instance per screen.</returns>
    internal IEnumerable<IPreviewScreen> Create() => factories.Select(f => f.Create());

    /// <summary>True when a type is a screen the renderer can instantiate.</summary>
    private static bool IsScreen(Type type)
        => type.IsVisible
            && !type.IsAbstract
            && !type.IsInterface
            && typeof(IPreviewScreen).IsAssignableFrom(type)
            && type.GetConstructor(Type.EmptyTypes) is not null;

    /// <summary>
    /// Every loadable type of <paramref name="assembly"/>, tolerating the types that did not load.
    /// </summary>
    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            // A previews assembly can legitimately fail to load a type whose Dalamud dependency is
            // newer than the installed one. The screens that did load are still worth rendering, so
            // report the rest and carry on rather than failing the gate with no image at all.
            Console.Error.WriteLine($"warning: {ex.LoaderExceptions.Length} type(s) failed to load from {assembly.GetName().Name}:");

            foreach (var message in ex.LoaderExceptions.Where(e => e is not null).Select(e => e!.Message).Distinct(StringComparer.Ordinal))
            {
                Console.Error.WriteLine($"         {message}");
            }

            return ex.Types.Where(t => t is not null)!;
        }
    }

    /// <summary>Resolves a previews assembly's dependencies without shadowing what is already loaded.</summary>
    private sealed class PreviewLoadContext : AssemblyLoadContext
    {
        private readonly List<string> directories;

        internal PreviewLoadContext(List<string> directories)
            : base("previews")
        {
            this.directories = directories;
        }

        /// <inheritdoc/>
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var name = assemblyName.Name;

            if (name is null)
            {
                return null;
            }

            // Returning null hands resolution to the default context, which is where the contract and
            // the ImGui binding must come from so the types unify.
            if (Default.Assemblies.Any(loaded => string.Equals(loaded.GetName().Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            foreach (var directory in directories)
            {
                var candidate = Path.Combine(directory, name + ".dll");

                if (File.Exists(candidate))
                {
                    return LoadFromAssemblyPath(candidate);
                }
            }

            return null;
        }
    }

    /// <summary>A screen type, constructed once per render so no state leaks between screens.</summary>
    private sealed class ScreenFactory
    {
        private readonly Type type;

        internal ScreenFactory(Type type) => this.type = type;

        internal IPreviewScreen Create()
        {
            try
            {
                return (IPreviewScreen)Activator.CreateInstance(type)!;
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                // A constructor that throws is a preview bug, and the inner exception is the only
                // thing that says why.
                throw new InvalidOperationException($"{type.FullName} could not be created: {ex.InnerException.Message}", ex.InnerException);
            }
        }
    }
}
