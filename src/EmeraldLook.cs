using ADMG101.MenuThemes;
using Godot;

namespace HoennChrome;

/// <summary>
/// The menus in the game's windows. Every page but the wiki is laid out in the game's own pixels, 240 by 160, and enlarged a whole number
/// of times.
/// </summary>
public sealed class EmeraldLook(MenuArt art) : MenuLook
{
    private const int Width = 240;
    private const int Height = 160;
    private const int Line = 16;
    private const int RowWidth = 208;

    // Where a setting's value starts, as in the OPTION menu
    private const int ValueColumn = 104;

    public override MenuColors Colors { get; } = new()
    {
        Panel = Godot.Colors.White,
        Surface = Godot.Colors.White,
        Line = art.Dark.Shadow,
        Text = art.Dark.Letter,
        Secondary = art.Dark.Letter,
        Muted = art.Dark.Letter,
        Accent = art.Red.Letter,
        Name = art.Blue.Letter,
        // Emerald's own text colours, shadowed by the font; red is the accent, kept for the player's own lines
        NameColors = [art.Blue.Letter, art.Green.Letter],
        Heading = art.Red.Letter,
        OnAccent = Godot.Colors.White,
        IsLight = true,
    };

    public override string Layout => MenuLayouts.SidePanel;

    public override Color Dim => Godot.Colors.Transparent;

    public override IReadOnlyDictionary<string, string> Choices { get; } = new Dictionary<string, string>();

    public override bool IsPixelArt => true;

    // About half as big as the menus' text: chat and notifications cover less of the game, and more of a wiki page fits
    public override int TextSize(Vector2 window, int standard) => Line * Math.Max(1, Scale(window) / 2);

    public override Theme CreateTheme(int fontSize)
    {
        int scale = Math.Max(1, fontSize / Line);
        var font = art.TextFont("Normal", scale);
        var theme = new Theme { DefaultFont = font, DefaultFontSize = fontSize };
        theme.SetColor("font_color", "Label", art.Dark.Letter);
        theme.SetTypeVariation("Hint", "Label");
        theme.SetFont("font", "Hint", art.TextFont("Small", scale));
        theme.SetColor("default_color", "RichTextLabel", art.Dark.Letter);
        theme.SetFont("bold_font", "RichTextLabel", font);
        theme.SetFont("mono_font", "RichTextLabel", font);
        theme.SetConstant("line_separation", "RichTextLabel", 0);
        theme.SetStylebox("focus", "RichTextLabel", new StyleBoxEmpty());
        theme.SetConstant("line_spacing", "Label", 0);
        theme.SetColor("caret_color", "LineEdit", art.Dark.Letter);
        theme.SetConstant("caret_width", "LineEdit", fontSize / Line);
        theme.SetConstant("separation", "VBoxContainer", 0);
        theme.SetConstant("separation", "HBoxContainer", fontSize / 4);
        var bar = new StyleBoxFlat { BgColor = art.Dark.Shadow };
        bar.SetContentMarginAll(fontSize / Line);
        foreach (string part in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            theme.SetStylebox(part, "VScrollBar", bar);
        theme.SetStylebox("scroll", "VScrollBar", new StyleBoxEmpty());
        return theme;
    }

    public override StyleBox? CreateSurface(MenuSurface surface, int textSize)
    {
        int scale = Math.Max(1, textSize / Line);
        switch (surface)
        {
            case MenuSurface.ButtonName:
                return new StyleBoxEmpty();
            case MenuSurface.Key:
                // As much room as the selected key's edge takes
                var plain = new StyleBoxEmpty();
                plain.SetContentMarginAll(scale);
                return plain;
            case MenuSurface.SelectedKey:
                var key = new StyleBoxFlat { DrawCenter = false, BorderColor = art.Red.Letter };
                key.SetBorderWidthAll(scale);
                return key;
            case MenuSurface.ChatTab:
            case MenuSurface.SelectedChatTab:
                // Words in the chat's window, as the game's own menus write their choices; the shown tab is in red
                var tab = new StyleBoxEmpty();
                tab.ContentMarginLeft = tab.ContentMarginRight = 4 * scale;
                return tab;
            default:
                var window = art.Frame(scale);
                // The text starts a little inside the window, as the game's does
                window.ContentMarginLeft = window.ContentMarginRight = 12 * scale;
                return window;
        }
    }

    public override Control CreatePanel(float radius)
    {
        var panel = new Panel { TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        panel.AddThemeStyleboxOverride("panel", art.Frame());
        return panel;
    }

    public override Control? CreatePage(IMenuPage page, Vector2 window) => page.Kind switch
    {
        MenuPageKind.Pause => Pause(page, window),
        MenuPageKind.Question => Question(page, window),
        MenuPageKind.Reader => Reader(page, window),
        _ => Screen(page, window),
    };

    public override Control? CreateRow(IMenuRow row)
    {
        if (row.Page == MenuPageKind.Reader)
            return PageName(row);
        bool over = row.Page is MenuPageKind.Pause or MenuPageKind.Question;
        // Only explanations, and names too long to have their value beside them, take more than a line
        var lines = row.Kind == MenuRowKind.Note ? art.Wrap(row.Text, RowWidth - 16) : [row.Text];
        // A setting's height is the page's for good, so its lines are settled here, even if its value comes later
        bool below = row.Page == MenuPageKind.List && !FitsBeside(row) || row.Page == MenuPageKind.Settings && IsValueBelow(row);
        int height = below ? 2 : lines.Count;
        var face = new Control { CustomMinimumSize = new Vector2(over ? 8 + art.Width(MenuArt.Capitals(row.Text)) : 0, height * Line), ClipContents = true };
        face.Draw += () =>
        {
            if (row.Kind == MenuRowKind.Note)
                DrawNote(face, lines);
            else if (row.Text.Length == 0)
                DrawSwitch(face, row);
            else if (row.Page == MenuPageKind.Settings)
                DrawSetting(face, row, below);
            else
                DrawChoice(face, row, over ? 0 : 2);
        };
        row.Changed += face.QueueRedraw;
        return face;
    }

    // The Start menu's window, at the top right of the game's picture
    private Control Pause(IMenuPage page, Vector2 window)
    {
        var view = View();
        var stage = Stage(view, window, new Vector2(1, 0));
        var rows = Window(72);
        rows.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        rows.GrowHorizontal = Control.GrowDirection.Begin;
        rows.AddChild(page.Content);
        stage.AddChild(rows);
        AddStatus(page, Stage(view, window, new Vector2(0.5f, 1)));
        return view;
    }

    // The message box asks, and a small window above it has the answers
    private Control Question(IMenuPage page, Vector2 window)
    {
        var view = View();
        var stage = Stage(view, window, new Vector2(0.5f, 1));
        var message = AddMessage(page, stage, () => [Sentence(page.Title), .. page.Status.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Short)]);
        var answers = Window(40);
        answers.AnchorLeft = answers.AnchorRight = 1;
        answers.OffsetTop = answers.OffsetBottom = message.Position.Y;
        answers.OffsetRight = -8;
        answers.GrowHorizontal = Control.GrowDirection.Begin;
        answers.GrowVertical = Control.GrowDirection.Begin;
        answers.AddChild(page.Content);
        stage.AddChild(answers);
        return view;
    }

    // The message box speaks in sentences, but some titles have no full stop
    private static string Sentence(string title) => title.Length == 0 || ".!?…".Contains(title[^1]) ? title : title + ".";

    // A web address takes at most two lines, so the rest of the message stays in view. The end of the site's name says whose it is,
    // so that is never cut.
    private string Short(string line)
    {
        const int room = RowWidth * 2 - Line;
        if (line.Contains(' ') || art.Width(line) <= room || !Uri.TryCreate(line, UriKind.Absolute, out var address))
            return line;
        string site = address.GetLeftPart(UriPartial.Authority);
        if (art.Width(site + "…") <= room)
            return art.Fit(line, room);
        while (art.Width("…" + site) > room)
            site = site[1..];
        return "…" + site;
    }

    // The OPTION menu's two windows: the title, then the rows
    private Control Screen(IMenuPage page, Vector2 window)
    {
        var view = View();
        view.AddChild(new ColorRect { Color = art.Background, AnchorRight = 1, AnchorBottom = 1 });
        var stage = Stage(view, window, new Vector2(0.5f, 0.5f));
        var title = Window(0);
        (title.Position, title.Size) = (new Vector2(8, 0), new Vector2(224, 32));
        var text = new Control();
        text.Draw += () =>
        {
            art.Write(text, 8, 1, MenuArt.Capitals(page.Title), art.OptionValue);
            if (page.Header is null)
                art.Write(text, RowWidth - 8 - art.Width(page.Status), 1, page.Status, art.OptionValue);
        };
        page.StatusChanged += text.QueueRedraw;
        text.TreeExiting += () => page.StatusChanged -= text.QueueRedraw;
        title.AddChild(text);
        stage.AddChild(title);
        if (page.Header is { } header)
        {
            header.GetParent()?.RemoveChild(header);
            (header.Position, header.Size) = (new Vector2(16 + 80, 8), new Vector2(RowWidth - 80, Line));
            stage.AddChild(header);
        }

        var body = Window(0);
        (body.Position, body.Size) = (new Vector2(8, 32), new Vector2(224, 128));
        var scroll = new ScrollContainer
        {
            FollowFocus = true,
            FocusMode = Control.FocusModeEnum.None,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
        };
        page.Content.SizeFlagsHorizontal = page.Content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        scroll.AddChild(page.Content);
        body.AddChild(scroll);
        stage.AddChild(body);
        AddArrows(page, scroll, stage);
        if (page.Header is not null)
            AddStatus(page, stage);
        return view;
    }

    // The red arrows that say there is more above or below
    private static void AddArrows(IMenuPage page, ScrollContainer scroll, Control stage)
    {
        var arrows = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        arrows.Draw += () =>
        {
            // The message box covers them
            if (page.Header is not null && page.Status.Length > 0)
                return;
            var bar = scroll.GetVScrollBar();
            if (bar.Value + bar.Page < bar.MaxValue)
                DrawArrow(arrows, Height - 1, -1);
            if (bar.Value > 0)
                DrawArrow(arrows, 33, 1);
        };
        scroll.GetVScrollBar().ValueChanged += _ => arrows.QueueRedraw();
        scroll.GetVScrollBar().Changed += arrows.QueueRedraw;
        page.StatusChanged += arrows.QueueRedraw;
        arrows.TreeExiting += () => page.StatusChanged -= arrows.QueueRedraw;
        stage.AddChild(arrows);
    }

    // A chevron whose tip is at tip, opening upward (-1) or downward (1)
    private static void DrawArrow(Control on, int tip, int open)
    {
        var edge = new Color("#BD2010");
        var fill = new Color("#FF5A20");
        for (int row = 0; row < 8; row++)
        {
            int half = row + 1, notch = Math.Max(0, row - 4) * 2, y = tip + row * open;
            foreach (int side in new[] { -1, 1 })
            {
                for (int x = notch; x < half; x++)
                {
                    bool outline = x == half - 1 || x == notch && notch > 0 || row == 7;
                    on.DrawRect(new Rect2(Width / 2 + (side > 0 ? x : -x - 1), y, 1, 1), outline ? edge : fill);
                }
            }
        }
    }

    // A wiki: its title in a window, over the windows of the page list and the page
    private Control Reader(IMenuPage page, Vector2 window)
    {
        int size = TextSize(window, Line), scale = size / Line;
        var view = new MarginContainer { TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Theme = CreateTheme(size) };
        foreach (string state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
            view.Theme.SetStylebox(state, "Button", new StyleBoxEmpty());
        view.Theme.SetConstant("separation", "HBoxContainer", 0);
        foreach (string side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" })
            view.AddThemeConstantOverride(side, 8 * scale);
        var column = new VBoxContainer();
        var title = new PanelContainer();
        title.AddThemeStyleboxOverride("panel", CreateSurface(MenuSurface.WikiPage, size));
        title.AddChild(new Label { Text = page.Title });
        column.AddChild(title);
        page.Content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        column.AddChild(page.Content);
        view.AddChild(column);
        return view;
    }

    private Control PageName(IMenuRow row)
    {
        int scale = TextSize(((SceneTree)Engine.GetMainLoop()).Root.Size, Line) / Line;
        var face = new Control { ClipContents = true, CustomMinimumSize = new Vector2(row.IsName ? 0 : (12 + art.Width(MenuArt.Capitals(row.Text))) * scale, Line * scale) };
        face.Draw += () =>
        {
            face.DrawSetTransform(Vector2.Zero, 0, new Vector2(scale, scale));
            if (row.HasFocus)
                art.Write(face, 0, 0, "▶", art.Dark);
            string text = row.IsName ? row.Text : MenuArt.Capitals(row.Text);
            art.Write(face, 8, 0, art.Fit(text, (int)face.Size.X / scale - 8), row.IsOn ? art.Red : art.Dark);
        };
        row.Changed += face.QueueRedraw;
        return face;
    }

    private void AddStatus(IMenuPage page, Control stage)
    {
        var box = AddMessage(page, stage, () => [page.Status]);
        void Update() => box.Visible = page.Status.Length > 0;
        Update();
        page.StatusChanged += Update;
        box.TreeExiting += () => page.StatusChanged -= Update;
    }

    private TextureRect AddMessage(IMenuPage page, Control stage, Func<IReadOnlyList<string>> lines)
    {
        var box = new TextureRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        IReadOnlyList<string> shown = [];
        // The box grows upward when the text needs more than its two lines
        void Fill()
        {
            shown = [.. lines().SelectMany(line => art.Wrap(line, RowWidth))];
            box.Texture = art.MessageBox(shown.Count);
            box.Size = box.Texture.GetSize();
            box.Position = new Vector2(0, Height - box.Size.Y);
            box.QueueRedraw();
        }

        Fill();
        box.Draw += () =>
        {
            for (int i = 0; i < shown.Count; i++)
                art.Write(box, 16, 9 + i * Line, shown[i], art.Dark);
        };
        page.StatusChanged += Fill;
        box.TreeExiting += () => page.StatusChanged -= Fill;
        stage.AddChild(box);
        return box;
    }

    private PanelContainer Window(int width)
    {
        var window = new PanelContainer { CustomMinimumSize = new Vector2(width + 16, 0) };
        window.AddThemeStyleboxOverride("panel", art.Frame());
        return window;
    }

    /// <summary>How many times the game's size its art is drawn: the most that fits a whole number of times.</summary>
    private static int Scale(Vector2 window) => Math.Max(1, (int)Math.Min(window.X / Width, window.Y / Height));

    private static Control View() =>
        new() { MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Theme = PageTheme() };

    /// <summary>
    /// Room in <paramref name="view"/> for the game's picture in the game's own pixels. When the picture isn't a whole number of times its
    /// size, <paramref name="anchor"/> says where in it this goes: 0 is its left or top, 1 its right or bottom.
    /// </summary>
    private static Control Stage(Control view, Vector2 window, Vector2 anchor)
    {
        float picture = Math.Min(window.X / Width, window.Y / Height);
        int scale = Scale(window);
        var size = new Vector2(Width, Height);
        var stage = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Scale = new Vector2(scale, scale),
            Size = size,
            Position = ((window - size * picture) / 2 + size * (picture - scale) * anchor).Round(),
        };
        view.AddChild(stage);
        return stage;
    }

    // The rows draw themselves, so their own controls take no room
    private static Theme PageTheme()
    {
        var theme = new Theme { DefaultFontSize = 1 };
        var empty = new StyleBoxEmpty();
        foreach (string type in new[] { "Button", "CheckButton" })
        {
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
                theme.SetStylebox(state, type, empty);
            theme.SetConstant("icon_max_width", type, 1);
        }

        theme.SetStylebox("separator", "HSeparator", empty);
        theme.SetConstant("separation", "HSeparator", 0);
        theme.SetConstant("separation", "VBoxContainer", 0);
        return theme;
    }

    private void DrawChoice(Control face, IMenuRow row, int left)
    {
        if (row.HasFocus)
            art.Write(face, left, 1, "▶", art.Dark);
        string text = row.IsName ? row.Text : MenuArt.Capitals(row.Text);
        art.Write(face, left + 8, 1, art.Fit(text, (int)face.Size.X - left - 8), row.IsOn ? art.Red : art.Dark);
        if (row.Value.Length > 0)
            art.Write(face, (int)face.Size.X - 8 - art.Width(row.Value), FitsBeside(row) ? 1 : 1 + Line, row.Value, art.Dark);
    }

    // Whether a list's row has room for its value on the same line as its name
    private bool FitsBeside(IMenuRow row) =>
        row.Value.Length == 0 || 10 + art.Width(row.IsName ? row.Text : MenuArt.Capitals(row.Text)) + 8 + art.Width(row.Value) + 8 <= RowWidth;

    private void DrawNote(Control face, IReadOnlyList<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
            art.Write(face, 8, 1 + i * Line, lines[i], art.Dark);
    }

    // The values side by side, the chosen one red; the row's halves take the mouse
    private void DrawSwitch(Control face, IMenuRow row)
    {
        for (int i = 0; i < row.Choices.Count; i++)
        {
            string choice = MenuArt.Capitals(row.Choices[i]);
            int left = (int)face.Size.X / row.Choices.Count * i;
            art.Write(face, left, 1, choice, row.Choices[i] == row.Value ? art.OptionChosen : art.OptionValue);
            if (row.HasFocus && row.Choices[i] == row.Value)
                face.DrawRect(new Rect2(left, Line - 1, art.Width(choice), 1), art.OptionChosen.Letter);
        }
    }

    // Whether a setting's name leaves no gap before the column its value starts in, so the value goes on the line under it
    private bool IsValueBelow(IMenuRow row) =>
        (row.Kind is MenuRowKind.Toggle or MenuRowKind.Choice || row.Kind == MenuRowKind.Action && row.Value.Length > 0)
        && 8 + art.Width(MenuArt.Capitals(row.Text)) + 8 > ValueColumn;

    private void DrawSetting(Control face, IMenuRow row, bool below)
    {
        const int off = 152;
        int top = below ? 1 + Line : 1;
        art.Write(face, 8, 1, MenuArt.Capitals(row.Text), row.Kind == MenuRowKind.Heading ? art.OptionValue : art.OptionName);
        if (row.Kind == MenuRowKind.Toggle)
        {
            art.Write(face, ValueColumn, top, "ON", row.IsOn ? art.OptionChosen : art.OptionValue);
            art.Write(face, off, top, "OFF", row.IsOn ? art.OptionValue : art.OptionChosen);
        }
        else if (row.Kind == MenuRowKind.Binding)
        {
            art.Write(face, RowWidth - 8 - art.Width(row.Value), 1, row.Value, art.OptionValue);
        }
        else if (row.Value.Length > 0)
        {
            // "4x" keeps its small letter
            art.Write(face, ValueColumn, top, char.IsDigit(row.Value[0]) ? row.Value : MenuArt.Capitals(row.Value), art.OptionValue);
        }

        // The row the player is on is lit, as in the OPTION menu
        if (!row.HasFocus)
            face.DrawRect(new Rect2(Vector2.Zero, face.Size), new Color(0, 0, 0, 0.25f));
    }
}
