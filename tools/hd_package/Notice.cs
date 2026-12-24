// SPDX-License-Identifier: GPL-3.0-only
// The text at the start of every HD package, which the engine also leaves in the HD folder (hd-pictures.txt).
using DreamForge.Games;

namespace DreamForge.HdPackageTool
{
    static class Notice
    {
        public static string Of(GameProfile game) =>
$@"HD pictures for {game.Title} ({game.HdPictures.Release})

Enlarged from the game's own art with tools/hd_upscale.py of the DreamForge engine
(https://github.com/wittchen/dreamforge-engine-fork) and these models:

- 4x-Fatal-Pixels by twittman, CC BY-NC-SA 4.0: figures, objects, items, paperdolls, cursors.
  https://openmodeldb.info/models/4x-Fatal-Pixels
- 4x-PBRify_UpscalerV4 by Kim2091, CC0 1.0: walls, floors, ceilings, sky, portraits, screens.
  https://openmodeldb.info/models/4x-PBRify-UpscalerV4
- 1x-DitherDeleterV3-Smooth by mutin-choler, WTFPL: takes the dither away first.
  https://openmodeldb.info/models/1x-DitherDeleterV3-Smooth
{(game.Key == "strahd" ? @"- Stable Diffusion XL base 1.0 by Stability AI, CreativeML Open RAIL++-M, with
  controlnet-tile-sdxl-1.0 by xinsir, Apache 2.0: one face, in four pictures.
  https://huggingface.co/stabilityai/stable-diffusion-xl-base-1.0
  https://huggingface.co/xinsir/controlnet-tile-sdxl-1.0
" : "")}
The models' output was changed: averaged back to a pixel grid of 2 or 3 times the
original's and bound to the original's own colours; some places are drawn without a model.

These pictures are free of charge and not for commercial use. Whatever rights the
enlarging gave rise to are passed on under CC BY-NC-SA 4.0:
https://creativecommons.org/licenses/by-nc-sa/4.0/
They are no part of the DreamForge program, which has its own licence (GPL-3.0).

The game and its art belong to their rights holders. Each picture is locked with the
game's own files and opens only beside a copy of the game.
";
    }
}
