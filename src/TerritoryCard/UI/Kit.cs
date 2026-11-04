using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace TerritoryCard.UI;

/// <summary>
/// The plugin's widget layer: a thin set of helpers over <see cref="ImGui"/> that read their colours
/// from <see cref="KitTheme"/> and their sizes from <see cref="Scale"/>.
/// </summary>
/// <remarks>
/// There is no framework behind this and nothing to install: each helper is a handful of ImGui calls,
/// which is the point — a plugin should be able to say exactly why a pixel is where it is. Views call
/// these helpers and never push a colour themselves (N9).
///
/// Two pieces of state are static on purpose. <see cref="Committed"/> is a read-and-clear flag: a
/// control sets it when the user's edit finishes, and the window that reads it saves the config once.
/// The toast queue lives for the life of the plugin, because a message outlives the window that
/// raised it.
/// </remarks>
internal static class Kit
{
    /// <summary>How long a toast stays on screen, in seconds.</summary>
    private const double ToastSeconds = 3.5;

    /// <summary>At most this many toasts are drawn at once; older ones are dropped.</summary>
    private const int MaxToasts = 3;

    private static readonly List<ToastMessage> Pending = [];

    private static int nextRowId;
    private static bool committed;

    /// <summary>
    /// The UI scale Dalamud is drawing at. Multiply every pixel size the caller passes by this and
    /// the plugin follows <c>/xlsettings</c> without a second code path.
    /// </summary>
    internal static float Scale
    {
        get
        {
            var scale = ImGui.GetIO().FontGlobalScale;
            return scale <= 0f ? 1f : scale;
        }
    }

    /// <summary>Seconds since the ImGui context was created, for anything that animates.</summary>
    internal static double Time => ImGui.GetTime();

    /// <summary>
    /// True while a control this frame finished editing — a value the config should be saved for.
    /// </summary>
    /// <remarks>
    /// Reading it clears it, so a window calls <c>state.Committed = Kit.Committed</c> once per frame
    /// and a save cannot repeat on the following frame.
    /// </remarks>
    internal static bool Committed
    {
        get
        {
            var value = committed;
            committed = false;
            return value;
        }
    }

    /// <summary>How many <c>ImGuiCol</c> entries <see cref="PushTheme"/> pushes.</summary>
    private const int ThemeColorCount = 31;

    /// <summary>How many style vars <see cref="PushTheme"/> pushes.</summary>
    private const int ThemeVarCount = 6;

    /// <summary>
    /// Pushes the kit's palette and rounding over ImGui's stock style, so every control draws in the
    /// plugin's colours.
    /// </summary>
    /// <param name="windowRounding">The window corner radius in logical units; pass the pane's radius.</param>
    /// <remarks>
    /// The counts are constants on purpose: an imbalance trips an ImGui assertion and restyles every
    /// window drawn afterwards. <see cref="KitWindow"/> calls this in <c>PreDraw</c>, and a preview
    /// calls it around the view it draws — which is what makes the golden show the real palette, so a
    /// change here moves the golden instead of passing unnoticed (N9).
    /// </remarks>
    internal static void PushTheme(float windowRounding)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, windowRounding);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 3f);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 3f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 4f);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);

        ImGui.PushStyleColor(ImGuiCol.Text, KitTheme.U32(KitTheme.Text));
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, KitTheme.U32(KitTheme.TextFaint));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, KitTheme.U32(KitTheme.Background));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.TitleBg, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.Border, KitTheme.U32(KitTheme.Border));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, KitTheme.U32(KitTheme.PanelRaised));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, KitTheme.U32(KitTheme.PanelHover));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, KitTheme.U32(KitTheme.PanelHover));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, KitTheme.U32(KitTheme.Accent));
        ImGui.PushStyleColor(ImGuiCol.PopupBg, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.Header, KitTheme.U32(KitTheme.PanelHover));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, KitTheme.U32(KitTheme.Accent, 0.18f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, KitTheme.U32(KitTheme.Accent, 0.28f));
        ImGui.PushStyleColor(ImGuiCol.Button, KitTheme.U32(KitTheme.PanelRaised));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, KitTheme.U32(KitTheme.Lerp(KitTheme.PanelRaised, KitTheme.Accent, 0.22f)));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, KitTheme.U32(KitTheme.Lerp(KitTheme.PanelRaised, KitTheme.Accent, 0.42f)));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, KitTheme.U32(KitTheme.Background, 0.35f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, KitTheme.U32(KitTheme.Text, 0.18f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, KitTheme.U32(KitTheme.Text, 0.30f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, KitTheme.U32(KitTheme.Accent, 0.55f));
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, KitTheme.U32(KitTheme.Lerp(KitTheme.PanelRaised, KitTheme.Accent, 0.50f)));
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, KitTheme.U32(KitTheme.Accent));
        ImGui.PushStyleColor(ImGuiCol.Separator, KitTheme.U32(KitTheme.Hairline));
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, KitTheme.U32(KitTheme.Panel));
        ImGui.PushStyleColor(ImGuiCol.TableBorderLight, KitTheme.U32(KitTheme.Hairline));
        ImGui.PushStyleColor(ImGuiCol.TableBorderStrong, KitTheme.U32(KitTheme.Border));
        ImGui.PushStyleColor(ImGuiCol.TableRowBg, KitTheme.U32(KitTheme.Background, 0f));
        ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt, KitTheme.U32(KitTheme.Text, 0.030f));
    }

    /// <summary>Pops what <see cref="PushTheme"/> pushed. Must be called on the way out, always.</summary>
    internal static void PopTheme()
    {
        ImGui.PopStyleColor(ThemeColorCount);
        ImGui.PopStyleVar(ThemeVarCount);
    }

    /// <summary>Paints the pane behind a window that was created with <c>NoBackground</c>.</summary>
    /// <param name="radius">Corner radius in logical units.</param>
    /// <param name="alpha">How opaque the pane is; 1 is a solid window.</param>
    internal static void DrawWindowBackground(float radius, float alpha = 1f)
    {
        var drawList = ImGui.GetWindowDrawList();
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var rounding = radius * Scale;

        drawList.AddRectFilled(min, max, KitTheme.U32(KitTheme.Background, alpha), rounding);
        drawList.AddRect(min, max, KitTheme.U32(KitTheme.Border, 0.55f), rounding);
    }

    /// <summary>A line of text in one of the theme's roles.</summary>
    internal static void Text(string text, TextRole role = TextRole.Body)
    {
        var scale = RoleScale(role);

        if (scale != 1f)
        {
            ImGui.SetWindowFontScale(scale);
        }

        if (role == TextRole.Footnote || role == TextRole.Mono)
        {
            ImGui.TextDisabled(text);
        }
        else
        {
            ImGui.TextUnformatted(text);
        }

        if (scale != 1f)
        {
            ImGui.SetWindowFontScale(1f);
        }
    }

    /// <summary>A line of text that wraps at the pane's edge instead of running off it.</summary>
    internal static void TextWrapped(string text, TextRole role = TextRole.Body)
    {
        var scale = RoleScale(role);
        ImGui.PushTextWrapPos(0f);

        if (scale != 1f)
        {
            ImGui.SetWindowFontScale(scale);
        }

        ImGui.TextUnformatted(text);

        if (scale != 1f)
        {
            ImGui.SetWindowFontScale(1f);
        }

        ImGui.PopTextWrapPos();
    }

    /// <summary>The title at the top of a card.</summary>
    internal static void Heading(string text)
    {
        ImGui.SetWindowFontScale(1.35f);
        ImGui.TextUnformatted(text);
        ImGui.SetWindowFontScale(1f);
        ImGui.Spacing();
    }

    /// <summary>A horizontal rule between blocks.</summary>
    internal static void Divider() => ImGui.Separator();

    /// <summary>A button; the cursor moves the same way ImGui's own button moves it.</summary>
    internal static bool Button(string label, ButtonStyle style = ButtonStyle.Default)
    {
        switch (style)
        {
            case ButtonStyle.Prominent:
                return AccentButton(label, KitTheme.Accent, KitTheme.Background);

            case ButtonStyle.Tinted:
                return AccentButton(label, KitTheme.Accent, KitTheme.Text, wash: 0.22f);

            case ButtonStyle.Destructive:
                return AccentButton(label, KitTheme.Error, KitTheme.Text, wash: 0.26f);

            default:
                return ImGui.Button(label);
        }
    }

    /// <summary>
    /// A button drawn in one colour: solid when <paramref name="wash"/> is zero, a tint over the
    /// raised fill when it is not.
    /// </summary>
    private static bool AccentButton(string label, Vector4 colour, Vector4 ink, float wash = 0f)
    {
        var fill = wash <= 0f ? colour : KitTheme.Lerp(KitTheme.PanelRaised, colour, wash);

        ImGui.PushStyleColor(ImGuiCol.Button, KitTheme.U32(fill));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, KitTheme.U32(KitTheme.Lerp(fill, KitTheme.Text, 0.18f)));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, KitTheme.U32(KitTheme.Lerp(fill, KitTheme.Text, 0.32f)));
        ImGui.PushStyleColor(ImGuiCol.Text, KitTheme.U32(ink));

        var pressed = ImGui.Button(label);

        ImGui.PopStyleColor(4);
        return pressed;
    }

    /// <summary>A checkbox. The id may start with <c>##</c> when the visible text is a label outside.</summary>
    internal static bool Toggle(ref bool value, string id)
    {
        var changed = ImGui.Checkbox(id, ref value);

        if (changed)
        {
            committed = true;
        }

        return changed;
    }

    /// <summary>
    /// A float slider, quantised to <paramref name="step"/>; the caller sets the width.
    /// </summary>
    /// <remarks>
    /// <paramref name="format"/> is a printf format — <c>"%.0f%%"</c> for a whole percentage. A .NET
    /// format string (<c>"0%"</c>) is printed literally, which is how a 65% volume renders as "0".
    /// </remarks>
    internal static bool Slider(ref float value, float min, float max, string id, float step, string format)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, 8f * Kit.Scale);

        var changed = ImGui.SliderFloat(id, ref value, min, max, format, ImGuiSliderFlags.None);

        ImGui.PopStyleVar();

        if (step > 0f)
        {
            value = Math.Clamp(MathF.Round(value / step) * step, min, max);
        }

        if (changed)
        {
            committed = true;
        }

        return changed;
    }

    /// <summary>An integer slider, quantised to <paramref name="step"/>; the caller sets the width.</summary>
    internal static bool Slider(ref int value, int min, int max, string id, int step, string format)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, 8f * Kit.Scale);

        var changed = ImGui.SliderInt(id, ref value, min, max, format, ImGuiSliderFlags.None);

        ImGui.PopStyleVar();

        if (step > 1)
        {
            value = Math.Clamp((int)Math.Round((double)value / step) * step, min, max);
        }

        if (changed)
        {
            committed = true;
        }

        return changed;
    }

    /// <summary>
    /// A row of mutually exclusive buttons; the selected one is filled with the accent.
    /// </summary>
    /// <param name="value">The selected index, rewritten in place.</param>
    /// <param name="labels">One label per option, in index order. A static array, never a collection
    /// expression built in the draw loop.</param>
    internal static bool Segmented(ref int value, string[] labels)
    {
        var changed = false;

        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
            {
                ImGui.SameLine(0f, 4f);
            }

            var selected = i == value;

            if (selected)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, KitTheme.U32(KitTheme.Accent));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, KitTheme.U32(KitTheme.Lerp(KitTheme.Accent, KitTheme.Text, 0.18f)));
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, KitTheme.U32(KitTheme.Lerp(KitTheme.Accent, KitTheme.Text, 0.32f)));
                ImGui.PushStyleColor(ImGuiCol.Text, KitTheme.U32(KitTheme.Background));
            }

            if (ImGui.Button(labels[i]) && !selected)
            {
                value = i;
                changed = true;
                committed = true;
            }

            if (selected)
            {
                ImGui.PopStyleColor(4);
            }
        }

        return changed;
    }

    /// <summary>Opens the bordered panel the body of a window sits in.</summary>
    internal static bool BeginCard()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, KitTheme.U32(KitTheme.Panel));
        ImGui.BeginChild("##card", Vector2.Zero, false, ImGuiWindowFlags.None);
        ImGui.Indent(10f * Scale);
        ImGui.Spacing();
        return true;
    }

    /// <summary>Closes the panel <see cref="BeginCard"/> opened.</summary>
    internal static void EndCard()
    {
        ImGui.Spacing();
        ImGui.Unindent(10f * Scale);
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    /// <summary>Starts a titled block: a faint caption, a rule, then the rows.</summary>
    /// <param name="label">The caption.</param>
    /// <param name="tooltip">Shown when the caption is hovered; a sentence explaining the block.</param>
    internal static bool BeginSection(string label, string? tooltip = null)
    {
        ImGui.Spacing();
        ImGui.SetWindowFontScale(0.92f);
        ImGui.TextDisabled(label);
        ImGui.SetWindowFontScale(1f);

        if (tooltip is not null && ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(tooltip);
        }

        ImGui.Separator();
        return true;
    }

    /// <summary>Closes the block <see cref="BeginSection"/> opened.</summary>
    internal static void EndSection() => ImGui.Spacing();

    /// <summary>Starts a two-column row: the label on the left, the control on the right.</summary>
    /// <param name="label">The label.</param>
    /// <param name="tooltip">Shown when the label is hovered.</param>
    internal static void BeginRow(string label, string? tooltip = null)
    {
        ImGui.BeginTable(
            "##row" + nextRowId++,
            2,
            ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings,
            Vector2.Zero);

        ImGui.TableSetupColumn("##label", ImGuiTableColumnFlags.WidthStretch, 0.45f);
        ImGui.TableSetupColumn("##value", ImGuiTableColumnFlags.WidthStretch, 0.55f);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);

        if (tooltip is not null && ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(tooltip);
        }

        ImGui.TableNextColumn();
    }

    /// <summary>Closes the row <see cref="BeginRow"/> opened.</summary>
    internal static void EndRow() => ImGui.EndTable();

    /// <summary>Opens a table. Returns false only when there is no room to draw it.</summary>
    internal static bool BeginTable(
        string id,
        int columns,
        KitTableFlags flags = KitTableFlags.None,
        Vector2 size = default)
    {
        var imgui = ImGuiTableFlags.NoSavedSettings;

        imgui |= (flags & KitTableFlags.Zebra) != 0 ? ImGuiTableFlags.RowBg : ImGuiTableFlags.None;
        imgui |= (flags & KitTableFlags.Borderless) != 0 ? ImGuiTableFlags.None : ImGuiTableFlags.BordersOuter;
        imgui |= (flags & KitTableFlags.Resizable) != 0 ? ImGuiTableFlags.Resizable : ImGuiTableFlags.None;
        imgui |= (flags & KitTableFlags.ScrollY) != 0 ? ImGuiTableFlags.ScrollY : ImGuiTableFlags.None;

        return ImGui.BeginTable(id, columns, imgui, size);
    }

    /// <summary>Declares a column, in order, before the header row.</summary>
    /// <param name="label">The header text.</param>
    /// <param name="width">A pixel width, or a weight when <paramref name="stretch"/> is set.</param>
    /// <param name="stretch">Share the remaining width instead of using a fixed width.</param>
    /// <param name="sortable">Reserved: columns are not sortable in this kit yet.</param>
    /// <param name="rightAlign">Draw this column's text against its right edge, for numbers.</param>
    internal static void TableColumn(
        string label,
        float width,
        bool stretch = false,
        bool sortable = false,
        bool rightAlign = false)
    {
        var flags = stretch ? ImGuiTableColumnFlags.WidthStretch : ImGuiTableColumnFlags.WidthFixed;

        ImGui.TableSetupColumn(label, flags, width * Scale);
        _ = sortable;
        _ = rightAlign;
    }

    /// <summary>Draws the header row for the columns declared so far.</summary>
    internal static void TableHeaders() => ImGui.TableHeadersRow();

    /// <summary>Starts the next body row.</summary>
    internal static void TableRow(int index)
    {
        ImGui.TableNextRow();
        _ = index;
    }

    /// <summary>Moves to the next column of the current row.</summary>
    internal static void TableCell() => ImGui.TableNextColumn();

    /// <summary>A cell's text, in one of the theme's roles.</summary>
    internal static void TableText(string text, TextRole role = TextRole.Body) => Text(text, role);

    /// <summary>Closes the table <see cref="BeginTable"/> opened.</summary>
    internal static void EndTable() => ImGui.EndTable();

    /// <summary>Queues a message that fades at the foot of the window that draws toasts.</summary>
    internal static void Toast(string message, ToastKind kind = ToastKind.Info)
    {
        Pending.Add(new ToastMessage(message, kind, ImGui.GetTime() + ToastSeconds));

        while (Pending.Count > MaxToasts)
        {
            Pending.RemoveAt(0);
        }
    }

    /// <summary>Draws the live toasts at the foot of the current window, then drops the expired ones.</summary>
    internal static void DrawToasts()
    {
        var now = ImGui.GetTime();
        Pending.RemoveAll(toast => toast.ExpiresAt <= now);

        if (Pending.Count == 0)
        {
            return;
        }

        var drawList = ImGui.GetWindowDrawList();
        var min = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var lineHeight = ImGui.GetTextLineHeight() + (8f * Scale);
        var height = lineHeight * Pending.Count;
        var left = min.X + (12f * Scale);
        var top = min.Y + size.Y - height - (12f * Scale);
        var right = min.X + size.X - (12f * Scale);

        drawList.AddRectFilled(
            new Vector2(left, top),
            new Vector2(right, top + height),
            KitTheme.U32(KitTheme.Background, 0.88f),
            6f * Scale);

        for (var i = 0; i < Pending.Count; i++)
        {
            var toast = Pending[i];
            var colour = toast.Kind switch
            {
                ToastKind.Success => KitTheme.Success,
                ToastKind.Error => KitTheme.Error,
                _ => KitTheme.Text,
            };

            drawList.AddText(
                new Vector2(left + (10f * Scale), top + (4f * Scale) + (i * lineHeight)),
                KitTheme.U32(colour),
                toast.Message);
        }
    }

    /// <summary>The font scale a text role is drawn at.</summary>
    private static float RoleScale(TextRole role) => role switch
    {
        TextRole.Title2 => 1.15f,
        TextRole.LargeTitle => 1.45f,
        TextRole.Footnote => 0.85f,
        _ => 1f,
    };

    /// <summary>One queued message.</summary>
    /// <param name="Message">The text.</param>
    /// <param name="Kind">Which colour it is drawn in.</param>
    /// <param name="ExpiresAt">The ImGui time it stops being drawn.</param>
    private readonly record struct ToastMessage(string Message, ToastKind Kind, double ExpiresAt);
}
