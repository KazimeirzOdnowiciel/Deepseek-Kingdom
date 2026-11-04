using System;
using System.IO;
using System.Linq;
using Preview.Contract;

namespace PreviewHost;

/// <summary>
/// The golden-image gate: renders every screen of a previews assembly and compares the PNGs.
/// </summary>
/// <remarks>
/// This is the replacement for the third-party <c>glasswork-preview</c> tool. Same job, same command
/// line, no GPU, no game and no package: the plugin's UI is drawn by its own code against Dalamud's
/// ImGui binding in a context with no platform backend, and the resulting draw data is rasterised in
/// software.
///
/// Exit codes are the contract the gate depends on, and they distinguish "the UI moved" from "the
/// harness could not run": 0 every screen matched (or was written by <c>--update</c>), 1 at least one
/// screen differs, 2 bad arguments or a load failure. A gate that reported 1 for a missing DLL would
/// send a reader looking at a golden that was never rendered.
/// </remarks>
internal static class Program
{
    /// <summary>Every screen matched, or was written.</summary>
    private const int ExitOk = 0;

    /// <summary>At least one screen differs from its golden.</summary>
    private const int ExitMismatch = 1;

    /// <summary>The arguments were unusable, or the previews assembly could not be loaded.</summary>
    private const int ExitUsage = 2;

    /// <summary>How wide the screen column is in the per-screen report.</summary>
    private const int NameColumn = 14;

    private static int Main(string[] args)
    {
        if (!PreviewOptions.TryParse(args, out var options, out var error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine();
            Console.Error.WriteLine(PreviewOptions.Usage);
            return ExitUsage;
        }

        try
        {
            return Execute(options!);
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException
            or BadImageFormatException
            or FileLoadException
            or TypeLoadException
            or InvalidOperationException
            or ArgumentException)
        {
            Console.Error.WriteLine($"preview host failed: {ex.Message}");
            return ExitUsage;
        }
    }

    private static int Execute(PreviewOptions options)
    {
        using var renderer = new PreviewRenderer();

        if (options.SelfTest)
        {
            return RunSelfTest(renderer, options.OutDirectory!);
        }

        var contractDirectory = Path.GetDirectoryName(typeof(IPreviewScreen).Assembly.Location) ?? string.Empty;
        var catalog = ScreenCatalog.Load(options.AssemblyPath!, contractDirectory);

        if (catalog.Count == 0)
        {
            Console.Error.WriteLine($"no public IPreviewScreen with a parameterless constructor in '{options.AssemblyPath}'.");
            Console.Error.WriteLine("A previews project must reference Preview.Contract and implement it on a public, non-abstract type.");
            return ExitUsage;
        }

        var screens = catalog.Create().OrderBy(screen => screen.Name, StringComparer.Ordinal).ToList();
        var outputDirectory = options.OutDirectory is null ? null : PreviewOptions.FullPath(options.OutDirectory);
        var goldensDirectory = options.CompareDirectory is null ? null : PreviewOptions.FullPath(options.CompareDirectory);

        Console.WriteLine(
            $"{Path.GetFileNameWithoutExtension(options.AssemblyPath!)}: {screens.Count} screen(s)"
            + (goldensDirectory is null ? string.Empty : $", goldens in {options.CompareDirectory}")
            + (options.Update ? ", updating" : string.Empty));

        if (outputDirectory is not null)
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var written = 0;
        var failures = 0;

        foreach (var screen in screens)
        {
            var name = FileNameOf(screen);
            var frame = renderer.Render(screen);
            var renderedPath = Path.Combine(outputDirectory ?? goldensDirectory!, name + ".png");

            if (options.Update && goldensDirectory is not null)
            {
                Directory.CreateDirectory(goldensDirectory);
                var goldenPath = Path.Combine(goldensDirectory, name + ".png");
                frame.Save(goldenPath);

                if (outputDirectory is not null)
                {
                    frame.Save(Path.Combine(outputDirectory, name + ".png"));
                }

                written++;
                Console.WriteLine($"  {name,-NameColumn} {frame.Width}x{frame.Height}  UPDATED  {goldenPath}");
                continue;
            }

            frame.Save(renderedPath);
            written++;
            if (goldensDirectory is null)
            {
                Console.WriteLine($"  {name,-NameColumn} {frame.Width}x{frame.Height}  WROTE    {renderedPath}");
                continue;
            }

            var comparison = GoldenComparer.Compare(renderedPath, Path.Combine(goldensDirectory, name + ".png"));

            if (!comparison.Matches)
            {
                failures++;
            }

            Console.WriteLine($"  {name,-NameColumn} {frame.Width}x{frame.Height}  {comparison.Summary}");
        }

        Console.WriteLine();

        if (options.Update)
        {
            Console.WriteLine($"{written} golden(s) rewritten. Open each PNG before committing it.");
            return ExitOk;
        }

        if (goldensDirectory is null)
        {
            Console.WriteLine($"{written} image(s) written.");
            return ExitOk;
        }

        if (failures > 0)
        {
            Console.WriteLine($"{failures} of {screens.Count} screen(s) differ. The renders are in:");
            Console.WriteLine($"  {outputDirectory}");
            return ExitMismatch;
        }

        Console.WriteLine($"all {screens.Count} screen(s) match {options.CompareDirectory}.");
        return ExitOk;
    }

    private static int RunSelfTest(PreviewRenderer renderer, string outDirectory)
    {
        var screen = new SelfTestScreen();
        var frame = renderer.Render(screen);
        var directory = PreviewOptions.FullPath(outDirectory);
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, screen.Name + ".png");
        frame.Save(path);

        Console.WriteLine($"self-test: {path} ({new FileInfo(path).Length} bytes)");
        Console.Write(ImageReport.Describe(frame));

        return ExitOk;
    }

    /// <summary>
    /// Turns a screen's name into a file name, refusing one that would escape the output directory.
    /// </summary>
    /// <remarks>
    /// The name becomes a path segment, so a name containing a separator or an invalid character is an
    /// error rather than something to sanitise: silently renaming it would write a golden the next run
    /// could not find again.
    /// </remarks>
    private static string FileNameOf(IPreviewScreen screen)
    {
        var name = screen.Name;

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException($"{screen.GetType().FullName} has an empty Name.");
        }

        if (name.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidOperationException($"{screen.GetType().FullName} has a Name that is not a file name: '{name}'.");
        }

        return name;
    }
}
