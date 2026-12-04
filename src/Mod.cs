using ADMG101.MenuThemes;
using ADMG101.ModApi;
using ADMG101.ModApi.Guest;
using EmeraldExpansion.Sdk;
using EmeraldExpansion.Sdk.Data;
using Godot;
using HoennChrome.Art;

namespace HoennChrome;

/// <summary>Offers the theme, and keeps its windows in the frame the player chose in the game.</summary>
public sealed class HoennChromeMod : IMod
{
    public void Load(Mod mod)
    {
        var game = ExpansionSdk.Attach(mod);
        var text = game.Layout.StateLayout?.Text ?? throw new NotSupportedException("This build's text encoding isn't known.");
        var theme = new EmeraldTheme(() => new MenuArt(new GameArt(game.Symbols, Read, text)));
        mod.Provide<IMenuTheme>(theme);

        int shown = 0;
        mod.FrameFinished += () =>
        {
            uint save = game.SaveBlocks.SaveBlock2;
            int chosen = save == 0 ? 0 : Math.Min((int)new SaveBlock2View(save).OptionsWindowFrameType, GameArt.Frames - 1);
            if (chosen == shown)
                return;
            shown = chosen;
            // The menus are drawn on another thread than the game's
            Callable.From(() => theme.ChooseFrame(chosen)).CallDeferred();
        };
    }

    private static byte[] Read(uint address, int length) =>
        Guest.Memory.TryGetGameData(address, length, out var data)
            ? data.ToArray()
            : throw new InvalidDataException($"0x{address:X8} isn't in the game.");
}
