// SPDX-License-Identifier: GPL-3.0-only
namespace DreamForge.Core
{
    /// <summary>How fast the figures walk and strike: settings.json, play.enemies.</summary>
    public enum EnemyPace
    {
        /// <summary>The game's own pace.</summary>
        Normal,
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: enemies slower than the game's own pace (GameState.FigurePace), as the player chooses")]
        Slow,
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: enemies slower than the game's own pace (GameState.FigurePace), as the player chooses")]
        VerySlow,
    }
}
