using System.Buffers.Binary;
using ADMG101.GameState;
using ADMG101.ModApi.Symbols;

namespace HoennChrome.Art;

/// <summary>Reads <paramref name="length"/> bytes of the game's own data at <paramref name="address"/>.</summary>
public delegate byte[] GameReader(uint address, int length);

/// <summary>A picture of the game's, four bytes a pixel: red, green, blue and alpha.</summary>
public sealed record GamePicture(int Width, int Height, byte[] Pixels);

/// <summary>A font of the game's: 16 by 16 glyphs in rows of 16, each pixel 0 for nothing, 1 for the letter or 2 for its shadow.</summary>
public sealed record GameFont(byte[] Pixels, byte[] Widths)
{
    /// <summary>The width and height of a glyph's cell, in pixels.</summary>
    public const int Cell = 16;

    /// <summary>Glyphs in a row of the sheet.</summary>
    public const int Columns = 16;

    /// <summary>The sheet's height in pixels.</summary>
    public int Height => Widths.Length / Columns * Cell;
}

/// <summary>
/// The art of the running game's menus: window frames, the message box, the menu font and the colors they use. It is read from the
/// player's own game each time and kept in memory only; none of it comes with this theme.
/// </summary>
public sealed class GameArt(IGameSymbols symbols, GameReader read, GameText text)
{
    private const int TileBytes = 32;
    private const int Glyphs = 256;

    /// <summary>How many window frames the OPTION menu offers.</summary>
    public const int Frames = 20;

    /// <summary>The colors of a 16-color palette, as <c>0xRRGGBB</c>.</summary>
    public uint[] Palette(string symbol) => Palette(symbols.Address(symbol));

    /// <summary>The first color of a palette, as <c>0xRRGGBB</c>.</summary>
    public uint Color(string symbol) => ToRgb(BinaryPrimitives.ReadUInt16LittleEndian(read(symbols.Address(symbol), 2)));

    /// <summary>Window frame <paramref name="index"/> as a 24 by 24 picture of its nine tiles.</summary>
    public GamePicture Frame(int index)
    {
        // struct TilesPal { const u8 *tiles; const u16 *pal; }
        byte[] entry = read(symbols.Address("sWindowFrames") + (uint)index * 8, 8);
        uint tiles = BinaryPrimitives.ReadUInt32LittleEndian(entry);
        uint palette = BinaryPrimitives.ReadUInt32LittleEndian(entry.AsSpan(4));
        return Tiles(read(tiles, 9 * TileBytes), Palette(palette), 3);
    }

    /// <summary>The message box's tiles, in the order the game keeps them.</summary>
    public GamePicture MessageBox()
    {
        const int count = 14;
        return Tiles(read(symbols.Address("gMessageBox_Gfx"), count * TileBytes), Palette("gMessageBox_Pal"), count);
    }

    /// <summary>The font called <paramref name="name"/>, such as "Normal" or "Small".</summary>
    public GameFont Font(string name)
    {
        byte[] data = read(symbols.Address($"gFont{name}LatinGlyphs"), Glyphs * 64);
        byte[] widths = read(symbols.Address($"gFont{name}LatinGlyphWidths"), Glyphs);
        var sheet = new byte[GameFont.Columns * GameFont.Cell * (Glyphs / GameFont.Columns) * GameFont.Cell];
        int stride = GameFont.Columns * GameFont.Cell;
        for (int glyph = 0; glyph < Glyphs; glyph++)
        {
            int left = glyph % GameFont.Columns * GameFont.Cell, top = glyph / GameFont.Columns * GameFont.Cell;
            // Four tiles of eight rows; a row is a halfword with two bits a pixel, the leftmost highest
            for (int row = 0; row < 32; row++)
            {
                int bits = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(glyph * 64 + row * 2));
                int x = left + row / 8 % 2 * 8, y = top + row / 16 * 8 + row % 8;
                for (int pixel = 0; pixel < 8; pixel++)
                    sheet[y * stride + x + pixel] = (byte)(bits >> (14 - pixel * 2) & 3);
            }
        }

        return new(sheet, widths);
    }

    /// <summary>The glyph for <paramref name="character"/>, if the game has one or something close to it.</summary>
    public bool TryGlyph(char character, out int glyph)
    {
        character = character switch { '\'' => '’', '"' => '”', '•' => '·', _ => character };
        bool found = text.TryEncode(character, out byte code);
        glyph = code;
        return found;
    }

    private uint[] Palette(uint address)
    {
        byte[] data = read(address, 32);
        var colors = new uint[16];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = ToRgb(BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * 2)));
        return colors;
    }

    private static uint ToRgb(int color) => Channel(color) << 16 | Channel(color >> 5) << 8 | Channel(color >> 10);

    // Five bits to eight, so the brightest is 255
    private static uint Channel(int value) => (uint)((value & 31) << 3 | (value & 31) >> 2);

    private static GamePicture Tiles(byte[] data, uint[] palette, int columns)
    {
        int count = data.Length / TileBytes;
        int width = columns * 8, height = count / columns * 8;
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < count * 64; i++)
        {
            int value = data[i / 2] >> (i % 2 * 4) & 15;
            if (value == 0)
                continue;
            int tile = i / 64;
            int x = tile % columns * 8 + i % 8, y = tile / columns * 8 + i % 64 / 8;
            BinaryPrimitives.WriteUInt32BigEndian(pixels.AsSpan((y * width + x) * 4), palette[value] << 8 | 0xFF);
        }

        return new(width, height, pixels);
    }
}
