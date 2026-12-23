using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PvPAdventure.Core.Debug;

// Debug system to ensure chlorophyte growth works as intended from the world gen IL hook.
#if DEBUG

[Autoload(Side = ModSide.Client)]
internal sealed class DebugChlorophyteScan : ModSystem
{
    private static int _scanX;
    private static int _scanY;

    private static int _scanOre;
    private static int _scanBrick;
    private static int _scanJungleGrass;
    private static int _scanMud;
    private static int _scanDeepJungleGrass;

    private static int _lastOre;
    private static int _lastBrick;
    private static int _lastJungleGrass;
    private static int _lastMud;
    private static int _lastDeepJungleGrass;

    // ── Exposed for DebugStats ────────────────────────────────────────
    internal static int LastOre => _lastOre;
    internal static int LastBrick => _lastBrick;
    internal static int LastJungleGrass => _lastJungleGrass;
    internal static int LastDeepJungleGrass => _lastDeepJungleGrass;
    internal static int LastMud => _lastMud;
    internal static float ScanProgress
    {
        get
        {
            long total = (long)Main.maxTilesX * Main.maxTilesY;
            long idx = (long)_scanY * Main.maxTilesX + _scanX;
            return total <= 0 ? 0f : (float)idx / total;
        }
    }

    public override void OnWorldLoad()
    {
        _scanX = 0;
        _scanY = 0;

        _scanOre = 0;
        _scanBrick = 0;
        _scanJungleGrass = 0;
        _scanMud = 0;
        _scanDeepJungleGrass = 0;

        _lastOre = 0;
        _lastBrick = 0;
        _lastJungleGrass = 0;
        _lastMud = 0;
        _lastDeepJungleGrass = 0;
    }

    public override void OnWorldUnload()
    {
        _scanX = 0;
        _scanY = 0;
    }

    public override void PostUpdateWorld()
    {
        if (Main.gameMenu)
            return;

        const int tilesPerTick = 6000;
        int scanned = 0;
        double deepGate = (Main.worldSurface + Main.rockLayer) / 2.0;

        while (scanned < tilesPerTick && _scanY < Main.maxTilesY)
        {
            Tile t = Main.tile[_scanX, _scanY];

            if (t.HasTile)
            {
                ushort type = t.TileType;

                if (type == TileID.Chlorophyte)
                    _scanOre++;
                else if (type == TileID.ChlorophyteBrick)
                    _scanBrick++;

                if (type == TileID.JungleGrass)
                {
                    _scanJungleGrass++;
                    if (_scanY > deepGate)
                        _scanDeepJungleGrass++;
                }
                else if (type == TileID.Mud)
                {
                    _scanMud++;
                }
            }

            _scanX++;

            if (_scanX >= Main.maxTilesX)
            {
                _scanX = 0;
                _scanY++;
            }

            scanned++;
        }

        if (_scanY >= Main.maxTilesY)
        {
            _lastOre = _scanOre;
            _lastBrick = _scanBrick;
            _lastJungleGrass = _scanJungleGrass;
            _lastMud = _scanMud;
            _lastDeepJungleGrass = _scanDeepJungleGrass;

            _scanX = 0;
            _scanY = 0;

            _scanOre = 0;
            _scanBrick = 0;
            _scanJungleGrass = 0;
            _scanMud = 0;
            _scanDeepJungleGrass = 0;
        }

    }
}

#endif