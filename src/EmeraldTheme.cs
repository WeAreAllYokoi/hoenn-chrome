using ADMG101.MenuThemes;

namespace HoennChrome;

/// <summary>Pokémon Emerald's own menus as the game window's theme.</summary>
/// <param name="art">Makes the art of the running game, once, when the theme is first used.</param>
public sealed class EmeraldTheme(Func<MenuArt> art) : IMenuTheme
{
    public const string ThemeId = "hoenn-chrome";

    private MenuArt? _art;
    private int _frame;

    public string Id => ThemeId;

    public string Name => "Pokémon Emerald";

    public IReadOnlyList<MenuThemeOption> Options => [];

    public MenuLook Create(MenuThemeRequest request)
    {
        if (_art is null)
        {
            _art = art();
            _art.ChooseFrame(_frame);
        }

        return new EmeraldLook(_art);
    }

    /// <summary>The window frame the player chose in the game's OPTION menu, from 0. Main thread only.</summary>
    public void ChooseFrame(int index)
    {
        _frame = index;
        _art?.ChooseFrame(index);
    }
}
