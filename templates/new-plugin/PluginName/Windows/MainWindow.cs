using System;
using System.Linq;
using System.Numerics;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;
using PluginName.UI;
using PluginName.Views;

namespace PluginName.Windows;

public sealed class MainWindow : KitWindow, IDisposable
{
    private readonly Plugin plugin;
    private readonly MainView view = new();
    private readonly MainViewState state = new();
    private readonly string configPath;

    /// <summary>
    /// The <c>###</c> suffix is the stable ImGui id, so renaming the visible title never
    /// resets a user's window position (N6). The window is background-free because the kit
    /// paints the pane behind it.
    /// </summary>
    public MainWindow(Plugin plugin)
        : base("Plugin Name###PluginNameMain", 22f)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(380, 240),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        this.plugin = plugin;
        configPath = Plugin.PluginInterface.ConfigDirectory.FullName;
        IsOpen = plugin.Configuration.MainWindowOpen;
    }

    public void Dispose()
    {
    }

    public override void OnOpen()
    {
        plugin.Configuration.MainWindowOpen = true;
        Plugin.SaveConfigSafe(plugin.Configuration);
        base.OnOpen();
    }

    public override void OnClose()
    {
        plugin.Configuration.MainWindowOpen = false;
        Plugin.SaveConfigSafe(plugin.Configuration);
        base.OnClose();
    }

    /// <summary>
    /// Gathers the game's state into <see cref="MainViewState"/>, draws the view, then applies
    /// what the view reported. The view never reads the config or a service, which is what makes
    /// it previewable (T7).
    /// </summary>
    protected override void DrawBody()
    {
        PaintPane();

        var config = plugin.Configuration;

        state.LoggedIn = Plugin.ClientState.IsLoggedIn;
        state.Enabled = config.Enabled;
        state.Volume = config.Volume;
        state.ConfigPath = configPath;
        state.Committed = false;
        state.SettingsRequested = false;
        state.ProbeRequested = false;

        view.Draw(state);

        var changed = state.Enabled != config.Enabled || Math.Abs(state.Volume - config.Volume) > 0.0001f;

        if (changed)
        {
            config.Enabled = state.Enabled;
            config.Volume = state.Volume;
        }

        if (changed || state.Committed)
        {
            config.Save();
        }

        if (state.SettingsRequested)
        {
            plugin.ToggleConfigUi();
        }

        if (state.ProbeRequested)
        {
            ProbeItemSheet();
        }

        FlushToasts();
    }

    /// <summary>
    /// Game data always comes from Lumina via IDataManager, never from an HTTP API.
    /// Inside a duty a sheet read can still throw, so it fails soft and logs.
    /// </summary>
    private void ProbeItemSheet()
    {
        try
        {
            var rows = Plugin.Data.GetExcelSheet<Item>().Count();
            Plugin.ChatGui.Print($"[{Plugin.DisplayName}] Item sheet: {rows} rows.");
            Kit.Toast("Item sheet read", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Item sheet probe failed.");
            Kit.Toast("Item sheet read failed - see the log", ToastKind.Error);
        }
    }
}
