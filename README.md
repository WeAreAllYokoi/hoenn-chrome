# Hoenn Chrome

ADMG-101's menus, chat and notifications in Pokémon Emerald's own windows. It's a menu theme for Emerald Expansion, and it
turns itself on when you install it. To change it, open the game's menu and choose Settings, then Menu theme.

No game art is in this repository or in the mod. The theme reads the window frames, font and colors from your own copy of
the game as it runs, so its windows follow the FRAME you choose in the game's OPTION menu. Only the scroll arrows are its own.

## What it shows

This is a working example for romhackers: how to give ADMG-101's own menus the look of your game. Start with `src/Mod.cs`,
which is short. From there:

- **Offer a theme.** `src/Mod.cs` hands ADMG-101 an `IMenuTheme`, which it lists in Settings.
- **Draw the menus your way.** `src/EmeraldLook.cs` sets the colors, fonts, rows, windows and chat.
- **Use the game's art without shipping it.** `src/Art/GameArt.cs` finds the frames, palettes and font by their names in
  the game, and `mod.json` lists those names, so ADMG-101 refuses the mod on a build that lacks one.
- **Follow a choice the player makes in the game.** `src/Mod.cs` checks the FRAME option after every frame of the game.

It runs on our numbered builds of Emerald Expansion, build 47 now, and not on a hack you build yourself, which
[needs its own SDK](https://github.com/WeAreAllYokoi/pokeemerald-expansion#an-sdk-for-your-own-hack).
ADMG-101 and the packages this mod builds against aren't public yet, so for now you can read the code but not build or
run it.

Themes can't play sounds yet, so the menus are silent.

## Build

You need the .NET 10 SDK, and access to the package feed that has `EmeraldExpansion.Sdk` and `ADMG101.MenuThemes`.

```powershell
dotnet build -c Release
```

The mod is `bin\Release\net10.0\package\hoenn-chrome-<version>.zip`. Install it with the launcher's mod manager, or copy it into the `mods` folder in the game's user data.

## How it's made

| File | What it does |
| --- | --- |
| `src/Mod.cs` | Offers the theme to the game and follows the player's FRAME |
| `src/EmeraldTheme.cs`, `src/EmeraldLook.cs` | The theme: how each page, row and window looks |
| `src/MenuArt.cs` | Draws with the game's art in Godot |
| `src/Art/GameArt.cs` | Reads the art from the running game |

Making your own theme? `EmeraldLook` shows most of what a theme can change. `MenuLook` in `ADMG101.MenuThemes` describes
all of it.

## License

MIT. See [LICENSE](LICENSE). Pokémon is a trademark of Nintendo, and this project isn't affiliated with Nintendo, Game Freak or
The Pokémon Company.
