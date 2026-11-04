namespace TerritoryCard.UI;

/// <summary>How a line of text reads: the size and colour it is drawn at.</summary>
internal enum TextRole
{
    /// <summary>Ordinary body text.</summary>
    Body,

    /// <summary>A value the eye should find first: a timer, a name.</summary>
    Title2,

    /// <summary>The largest text in a pane: the readout at the top of a card.</summary>
    LargeTitle,

    /// <summary>A note under a control, drawn faint.</summary>
    Footnote,

    /// <summary>A number in a table cell: same size, slightly tighter colour.</summary>
    Mono,
}

/// <summary>How much a button should stand out.</summary>
internal enum ButtonStyle
{
    /// <summary>The default raised control.</summary>
    Default,

    /// <summary>The pane's primary action, filled with the accent.</summary>
    Prominent,

    /// <summary>A secondary action that should read as part of the accent family.</summary>
    Tinted,

    /// <summary>An action that clears or drops something; drawn in the error colour.</summary>
    Destructive,
}

/// <summary>The kind of a transient message, which decides its colour.</summary>
internal enum ToastKind
{
    /// <summary>Neutral information.</summary>
    Info,

    /// <summary>The action succeeded.</summary>
    Success,

    /// <summary>The action failed; the details belong in the log, not the toast.</summary>
    Error,
}

/// <summary>The table decorations a caller can ask for.</summary>
[System.Flags]
internal enum KitTableFlags
{
    /// <summary>No decoration: fixed columns, outer border only.</summary>
    None = 0,

    /// <summary>Alternate row shading.</summary>
    Zebra = 1,

    /// <summary>Drop the outer border, for a table that sits inside a card.</summary>
    Borderless = 2,

    /// <summary>Let the user drag the column edges.</summary>
    Resizable = 4,

    /// <summary>Size rows to their content and scroll the body.</summary>
    ScrollY = 8,
}
