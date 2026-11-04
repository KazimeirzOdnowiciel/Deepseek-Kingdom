namespace PreviewHost;

/// <summary>
/// Parses the harness's command line.
/// </summary>
/// <remarks>
/// Hand-rolled rather than a package: seven switches do not justify a dependency in a tool whose
/// whole point is that the gate needs nothing installed. Parsing is strict on purpose — an unknown
/// switch exits 2 instead of being ignored, because a typo like <c>--compare</c> spelled
/// <c>--compair</c> would otherwise render every screen and report a pass that compared nothing.
/// </remarks>
internal sealed class PreviewOptions
{
    /// <summary>The text printed when the arguments are unusable.</summary>
    internal const string Usage = """
        usage: PreviewHost --assembly <dll> --compare <goldensDir> --out <dir> [--update] [--warp] [--nologo]
               PreviewHost --self-test --out <dir>

          --assembly   the plugin's <Name>.Previews.dll
          --compare    directory of <Name>.png goldens; required by --update, optional otherwise
          --out        where this run writes <Name>.png (required with --compare)
          --update     write the renders over the goldens instead of comparing them
          --warp       accepted and ignored; the rasteriser is software, so there is no adapter
          --nologo     accepted and ignored; `dotnet run` forwards it from the gate scripts
          --self-test  render one built-in screen and print stats plus an ASCII thumbnail

        exit codes: 0 every screen matched (or was written), 1 a mismatch, 2 bad arguments or load failure
        """;

    private PreviewOptions(string? assembly, string? compare, string? output, bool update, bool selfTest)
    {
        AssemblyPath = assembly;
        CompareDirectory = compare;
        OutDirectory = output;
        Update = update;
        SelfTest = selfTest;
    }

    /// <summary>The previews assembly to load; null in self-test mode.</summary>
    internal string? AssemblyPath { get; }

    /// <summary>The goldens directory; null when the caller only wants renders.</summary>
    internal string? CompareDirectory { get; }

    /// <summary>Where this run writes its PNGs; null when <c>--update</c> writes straight to the goldens.</summary>
    internal string? OutDirectory { get; }

    /// <summary>True to overwrite the goldens instead of comparing against them.</summary>
    internal bool Update { get; }

    /// <summary>True to render the built-in screen instead of a previews assembly.</summary>
    internal bool SelfTest { get; }

    /// <summary>
    /// Parses <paramref name="args"/>.
    /// </summary>
    /// <param name="args">The process arguments.</param>
    /// <param name="options">The parsed options when this returns true.</param>
    /// <param name="error">Why the arguments were rejected when this returns false.</param>
    /// <returns>True when the arguments describe a runnable job.</returns>
    internal static bool TryParse(string[] args, out PreviewOptions? options, out string? error)
    {
        options = null;
        error = null;

        string? assembly = null;
        string? compare = null;
        string? output = null;
        var update = false;
        var selfTest = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            switch (arg)
            {
                case "--update":
                    update = true;
                    continue;
                case "--warp":
                    // check.ps1 used to pass this to the Direct3D renderer. Accepting it keeps old
                    // invocations working; the software rasteriser has no adapter to choose.
                    continue;
                case "--nologo":
                    // `dotnet run` hands unknown switches through to the application, and both
                    // scripts/check.ps1 and scripts/render-goldens.ps1 write `-c Release --nologo --`.
                    // Ignoring it here is what keeps the gate's own command line valid.
                    continue;
                case "--self-test":
                    selfTest = true;
                    continue;
            }

            if (arg is not ("--assembly" or "--compare" or "--out"))
            {
                error = $"unknown argument '{arg}'";
                return false;
            }

            if (i + 1 >= args.Length)
            {
                error = $"{arg} needs a value";
                return false;
            }

            var value = args[++i];

            switch (arg)
            {
                case "--assembly":
                    assembly = value;
                    break;
                case "--compare":
                    compare = value;
                    break;
                default:
                    output = value;
                    break;
            }
        }

        if (selfTest)
        {
            if (assembly is not null || compare is not null || update)
            {
                error = "--self-test renders the built-in screen and takes only --out";
                return false;
            }

            if (output is null)
            {
                error = "--self-test needs --out <dir>";
                return false;
            }

            options = new PreviewOptions(null, null, output, false, true);
            return true;
        }

        if (assembly is null)
        {
            error = "--assembly <dll> is required";
            return false;
        }

        if (update && compare is null)
        {
            error = "--update rewrites the goldens, so it needs --compare <goldensDir>";
            return false;
        }

        if (compare is not null && output is null && !update)
        {
            // Deliberately the same wording the old tool used: a missing --out renders nothing, and
            // without saying so a broken gate looks like a broken build.
            error = "--compare needs --out <dir>";
            return false;
        }

        if (output is null && compare is null)
        {
            error = "nothing to do: pass --out <dir>, --compare <goldensDir> or --self-test";
            return false;
        }

        options = new PreviewOptions(assembly, compare, output, update, false);
        return true;
    }

    /// <summary>
    /// Expands a path to an absolute one, so later messages and comparisons do not depend on the
    /// working directory the gate happened to use.
    /// </summary>
    /// <param name="path">The path as typed.</param>
    /// <returns>The absolute path.</returns>
    internal static string FullPath(string path) => System.IO.Path.GetFullPath(path);
}
