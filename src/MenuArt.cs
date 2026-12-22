using System.Text;
using Godot;
using HoennChrome.Art;

namespace HoennChrome;

/// <summary>A letter's color and its shadow's.</summary>
public readonly record struct Ink(Color Letter, Color Shadow);

/// <summary>The game's art as Godot draws it, at the game's own pixel size.</summary>
public sealed class MenuArt
{
    private readonly GameArt _art;
    private readonly GameFont _font;
    private readonly Dictionary<Ink, Texture2D> _letters = [];
    private readonly Dictionary<int, ImageTexture> _frames = [];
    private readonly Dictionary<(string Name, int Scale), FontFile> _fonts = [];
    private readonly Font _other = new SystemFont { FontNames = ["Segoe UI", "Segoe UI Emoji", "Noto Sans", "sans-serif"] };
    private readonly Dictionary<int, Texture2D> _messageBoxes = [];
    private int _frame;

    public MenuArt(GameArt art)
    {
        _art = art;
        _font = art.Font("Normal");
        uint[] menu = art.Palette("gStandardMenuPalette"), option = art.Palette("sOptionMenuText_Pal");
        Dark = Pair(menu, 2);
        Red = Pair(menu, 4);
        Green = Pair(menu, 6);
        Blue = Pair(menu, 8);
        OptionName = Pair(option, 2);
        OptionChosen = Pair(option, 4);
        OptionValue = Pair(option, 6);
        Background = ToColor(art.Color("sOptionMenuBg_Pal"));
    }

    public Ink Dark { get; }

    public Ink Red { get; }

    public Ink Green { get; }

    public Ink Blue { get; }

    public Ink OptionName { get; }

    public Ink OptionChosen { get; }

    public Ink OptionValue { get; }

    /// <summary>The OPTION menu's background.</summary>
    public Color Background { get; }

    /// <summary>Text as the game's menus write it: in capitals, except "é".</summary>
    public static string Capitals(string text) => text.ToUpperInvariant().Replace('É', 'é');

    /// <summary>How wide <paramref name="text"/> is, in the game's pixels.</summary>
    public int Width(string text) => text.EnumerateRunes().Sum(Width);

    /// <summary><paramref name="text"/>, cut short with "…" if it is wider than <paramref name="width"/> pixels.</summary>
    public string Fit(string text, int width)
    {
        if (Width(text) <= width)
            return text;
        var letters = text.EnumerateRunes().ToList();
        while (letters.Count > 0 && letters.Sum(Width) + Width("…") > width)
            letters.RemoveAt(letters.Count - 1);
        return string.Concat(letters) + "…";
    }

    /// <summary>Breaks <paramref name="text"/> into lines of at most <paramref name="width"/> pixels: between words, or inside one longer than a line.</summary>
    public IReadOnlyList<string> Wrap(string text, int width)
    {
        var lines = new List<string> { "" };
        foreach (string word in text.Split(' '))
        {
            string longer = lines[^1].Length == 0 ? word : $"{lines[^1]} {word}";
            if (Width(longer) <= width)
            {
                lines[^1] = longer;
                continue;
            }

            if (lines[^1].Length > 0)
                lines.Add("");
            foreach (var letter in word.EnumerateRunes())
            {
                if (lines[^1].Length > 0 && Width(lines[^1]) + Width(letter) > width)
                    lines.Add("");
                lines[^1] += letter;
            }
        }

        return lines;
    }

    /// <summary>Draws <paramref name="text"/> on <paramref name="canvas"/> from its top left corner; gives back where it ends.</summary>
    public int Write(CanvasItem canvas, int x, int y, string text, Ink ink)
    {
        var letters = Letters(ink);
        foreach (var letter in text.EnumerateRunes())
        {
            if (TryGlyph(letter, out int glyph))
            {
                // Some letters' shadows reach past their width
                var cell = new Rect2(glyph % GameFont.Columns * GameFont.Cell, glyph / GameFont.Columns * GameFont.Cell, GameFont.Cell, GameFont.Cell);
                canvas.DrawTextureRectRegion(letters, new Rect2(x, y, GameFont.Cell, GameFont.Cell), cell);
            }
            else
            {
                canvas.DrawString(_other, new Vector2(x, y + 12), letter.ToString(), fontSize: 11, modulate: ink.Letter);
            }

            x += Width(letter);
        }

        return x;
    }

    /// <summary>
    /// The game's font called <paramref name="name"/> for Godot's own text, <paramref name="scale"/> times its size. Its letters take the text's
    /// color, and their shadows are the same color, fainter: over white that is close to the pairs of colors the game uses. Characters the
    /// game doesn't have come from a system font.
    /// </summary>
    public FontFile TextFont(string name, int scale)
    {
        if (_fonts.TryGetValue((name, scale), out var made))
            return made;
        var from = _art.Font(name);
        int cell = GameFont.Cell * scale;
        var size = new Vector2I(cell, 0);
        // One more row of glyphs, for the arrows
        var image = Image.CreateEmpty(GameFont.Columns * GameFont.Cell, from.Height + GameFont.Cell, false, Image.Format.Rgba8);
        for (int i = 0; i < from.Pixels.Length; i++)
        {
            if (from.Pixels[i] is 1 or 2)
                image.SetPixel(i % image.GetWidth(), i / image.GetWidth(), new Color(1, 1, 1, from.Pixels[i] == 1 ? 1 : 0.27f));
        }

        var glyphs = new Dictionary<char, (Vector2I At, int Width)>();
        for (char letter = ' '; letter < 0x2FFF; letter++)
        {
            if (_art.TryGlyph(letter, out int glyph))
                glyphs[letter] = (new Vector2I(glyph % GameFont.Columns, glyph / GameFont.Columns), from.Widths[glyph]);
        }

        AddArrows(image, glyphs, from.Height / GameFont.Cell);
        image.Resize(image.GetWidth() * scale, image.GetHeight() * scale, Image.Interpolation.Nearest);

        var font = new FontFile
        {
            FixedSize = cell,
            FixedSizeScaleMode = TextServer.FixedSizeScaleMode.IntegerOnly,
            Antialiasing = TextServer.FontAntialiasing.None,
            Hinting = TextServer.Hinting.None,
            AllowSystemFallback = true,
        };
        font.SetTextureImage(0, size, 0, image);
        font.SetCacheAscent(0, cell, 12 * scale);
        font.SetCacheDescent(0, cell, 4 * scale);
        foreach (var (letter, (at, width)) in glyphs)
        {
            int glyph = font.GetGlyphIndex(cell, letter, 0);
            font.SetGlyphTextureIdx(0, size, glyph, 0);
            font.SetGlyphUVRect(0, size, glyph, new Rect2(at * cell, new Vector2(cell, cell)));
            font.SetGlyphSize(0, size, glyph, new Vector2(cell, cell));
            font.SetGlyphOffset(0, size, glyph, new Vector2(0, -12 * scale));
            font.SetGlyphAdvance(0, cell, glyph, new Vector2(width * scale, 0));
        }

        return _fonts[(name, scale)] = font;
    }

    // The game has no up or down triangle, so its cursor is turned
    private static void AddArrows(Image sheet, Dictionary<char, (Vector2I At, int Width)> glyphs, int row)
    {
        if (!glyphs.TryGetValue('▶', out var cursor))
            return;
        foreach (var (letter, column, turn) in new[] { ('▲', 0, ClockDirection.Counterclockwise), ('▼', 1, ClockDirection.Clockwise) })
        {
            var arrow = sheet.GetRegion(new Rect2I(cursor.At * GameFont.Cell, new Vector2I(GameFont.Cell, GameFont.Cell)));
            arrow.Rotate90(turn);
            var used = arrow.GetUsedRect();
            var at = new Vector2I(column, row);
            sheet.BlitRect(arrow, used, at * GameFont.Cell + new Vector2I(0, (GameFont.Cell - used.Size.Y) / 2 - 1));
            glyphs[letter] = (at, used.Size.X);
        }

        // The chat's channel button ends in a small down arrow; another font's would sit the button's words lower
        glyphs['▾'] = glyphs['▼'];
    }

    /// <summary>Changes every window, those on screen included, to the game's frame <paramref name="index"/>, from 0.</summary>
    public void ChooseFrame(int index)
    {
        _frame = index;
        foreach (var (scale, texture) in _frames)
            texture.Update(FrameImage(scale));
    }

    /// <summary>The player's window frame, filled white, as a background of any size that repeats the frame's edges, <paramref name="scale"/> times their size.</summary>
    public StyleBoxTexture Frame(int scale = 1)
    {
        if (!_frames.TryGetValue(scale, out var texture))
            _frames[scale] = texture = ImageTexture.CreateFromImage(FrameImage(scale));
        var box = new StyleBoxTexture
        {
            Texture = texture,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile,
        };
        box.SetTextureMarginAll(8 * scale);
        box.SetContentMarginAll(8 * scale);
        return box;
    }

    private Image FrameImage(int scale)
    {
        var filled = Image.CreateEmpty(24, 24, false, Image.Format.Rgba8);
        filled.BlendRect(ToImage(_art.Frame(_frame)), new Rect2I(0, 0, 24, 24), Vector2I.Zero);
        filled.FillRect(new Rect2I(8, 8, 8, 8), Colors.White);
        filled.Resize(24 * scale, 24 * scale, Image.Interpolation.Nearest);
        return filled;
    }

    /// <summary>The message box as the game draws it across the bottom of its picture, 240 by 48 pixels, or taller for more than two lines.</summary>
    public Texture2D MessageBox(int lines)
    {
        int rows = 2 + Math.Max(2, lines) * 2;
        if (_messageBoxes.TryGetValue(rows, out var made))
            return made;
        var tiles = ToImage(_art.MessageBox());
        var box = Image.CreateEmpty(240, rows * 8, false, Image.Format.Rgba8);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < 30; column++)
            {
                int tile = row == 0 || row == rows - 1
                    ? column switch { 0 => 1, 1 => 3, 28 => 5, 29 => 6, _ => 4 }
                    : column switch { 0 => 7, 29 => 10, _ => 9 };
                var image = tiles.GetRegion(new Rect2I(tile * 8, 0, 8, 8));
                if (row == rows - 1)
                    image.FlipY();
                box.BlitRect(image, new Rect2I(0, 0, 8, 8), new Vector2I(column * 8, row * 8));
            }
        }

        box.FillRect(new Rect2I(16, 8, 216, (rows - 2) * 8), Colors.White);
        return _messageBoxes[rows] = ImageTexture.CreateFromImage(box);
    }

    private bool TryGlyph(Rune letter, out int glyph)
    {
        glyph = 0;
        return letter.IsBmp && _art.TryGlyph((char)letter.Value, out glyph);
    }

    private int Width(Rune letter) =>
        TryGlyph(letter, out int glyph) ? _font.Widths[glyph] : (int)Math.Ceiling(_other.GetStringSize(letter.ToString(), fontSize: 11).X);

    private Texture2D Letters(Ink ink)
    {
        if (_letters.TryGetValue(ink, out var texture))
            return texture;
        var pixels = new byte[_font.Pixels.Length * 4];
        for (int i = 0; i < _font.Pixels.Length; i++)
        {
            if (_font.Pixels[i] is not (1 or 2))
                continue;
            var color = _font.Pixels[i] == 1 ? ink.Letter : ink.Shadow;
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = ((byte)color.R8, (byte)color.G8, (byte)color.B8, 255);
        }

        var image = Image.CreateFromData(GameFont.Columns * GameFont.Cell, _font.Height, false, Image.Format.Rgba8, pixels);
        return _letters[ink] = ImageTexture.CreateFromImage(image);
    }

    private static Image ToImage(GamePicture picture) => Image.CreateFromData(picture.Width, picture.Height, false, Image.Format.Rgba8, picture.Pixels);

    private static Ink Pair(uint[] palette, int index) => new(ToColor(palette[index]), ToColor(palette[index + 1]));

    private static Color ToColor(uint rgb) => Color.Color8((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
