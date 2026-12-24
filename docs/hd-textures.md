# HD texture overrides

The engine can draw your own upscaled art in place of the originals: walls, doors and the pictures on walls, floor and ceiling, sprites (figures, furniture and objects, items, missiles), and the 2D art of the screens (portraits, item icons, the paperdoll, the character and play screens, cursors). This is for personal use. **The HD folder holds game art: it lives outside this repository and must never be committed.** Don't upload it to third-party services either (see [Third-party services and your data](#third-party-services-and-your-data)).

## Where the folder is

- **If `data-path.txt` has a `<game>.hd` line, that folder is used**, for example:

  ```
  menzo.hd = D:\Games\menzo_hd
  ```

- **Otherwise it is the game folder's name plus `_hd`, next to it.** For example, `menzo.install = D:\Games\menzo` gives `D:\Games\menzo_hd`.

The Unity console shows the folder in use on the `[HD]` line when overrides load. In the inspector, **LevelWalk → HD textures → Hd Overrides** switches them off.

## Layout and names

```
<HD folder>\
  originals\RES4\   exported originals, to upscale from (the engine never reads these)
     10.png  11.png  ...  996.png
     level 01 textures.txt    where each entry is used
  RES4\             your upscaled files: the engine reads these
     19.png  ...
  originals\RES3\   exported sprite originals (with transparency)
     1048.png  ...  level 01 sprites.txt
  RES3\             your upscaled sprites: the engine reads these
```

- **One file per `RES4` entry,** named `<entry number>.png` with no leading zeros, e.g. `19.png` or `996.png`.
- **Any size works.** Keep the original's shape: walls are 64 × 192 (one half of a face), tiles 64 × 64. The engine maps the file onto the same face with the same coordinates, using smooth filtering.
- **Keep transparency** in masked walls and overlays (dartboard, banners), which are drawn with cut-out transparency.
- **Partial sets work.** Only entries with a file in `RES4\` change; everything else stays original.
- **Changes need a restart:** new files are picked up when Play starts.

## Sprites (`RES3`)

- **One file per `RES3` entry,** named `<entry number>.png` in `RES3\`. Keep the transparency.
- **Multi-view sprites:** every view of a sprite is its own entry. An NPC has 6 views, chairs and tables 8, the bar pieces 16, and each view is a separate picture. The export's list says which thing and view each file is ("NPC 50 INNKEEPER, view 0 of 6"). View 0 is the front, and views go clockwise seen from above.
- **Shared entries:** one entry can serve several things, so replacing it changes all of them. The list shows every user.
- **Size:** any. A sprite keeps its original size in the world, collision and click area, all worked out from the original picture. The HD file only adds detail.
- **What's drawn:** every frame: figures standing, walking, attacking, hit and dying, and objects and missiles that move. Each frame is an entry of its own, so a figure with only some of its files changes between HD and original as it moves.
- **Export:** see [Exporting the levels](#exporting-the-levels).

Level 1 of *Menzoberranzan* uses 113 sprite pictures (counted from the export of every level), among them:

| Entries | What |
|---|---|
| 1048, 1049, 1053 | the innkeeper, first frame (front and two three-quarter views; his other views are empty); 27 pictures in all |
| 1958–1965 | a table (object 78, 8 views) |
| 1966–1981 | the bar pieces (16 views) |
| 2577–2592 | object types 181 and 182 (8 views each) |

## Screens, portraits, icons and cursors (`RES0`, `RES1`, `RES2`)

Everything the interface draws from game art can be overridden the same way, one picture per file:

```
<HD folder>\
  RES0\   cursors, portrait effects (fonts only if switched on, see below)
  RES1\   item icons, pictures worn on the paperdoll, portraits
  RES2\   character screen parts, mannequins, play screen
```

**Names:**
- **An entry that holds one picture:** `<entry>.png`, e.g. `RES1\40.png` (the long sword's icon) or `RES2\6.png` (the AC shield).
- **An entry that holds several pictures:** `<entry>_<frame>.png`, counting from 0. This covers the cursors (`RES0\58_0.png` is the pointer, `58_11.png` the hand), the clock (`RES2\7_0.png` … `7_4.png`), the portrait effects (`RES0\54_0.png` …) and font glyphs.

The export's manifests use the same names.

**What uses what:**

| Where | Pictures |
|---|---|
| Character screen | `RES2` 0 (statistics column and top of the paperdoll view), 2 (empty slot, spider web), 5 (switch box), 6 (AC shield), 7 (clock), 10 (backpack grid), 11 (spell book), 12–18 (mannequins); `RES1` portraits, item icons and worn pictures |
| Paperdoll | worn picture = `RES1` *icon* + 360. Armour, cloaks and robes have a second picture (*icon* + 361) for short figures |
| Portraits | `RES1` 720–767 (men), 768–802 (women) |
| Cursors | `RES0` 58, frames 0–11 (*Strahd's Possession*: `RES0` 62, frames 0–10) |
| Compass (*Strahd's Possession*) | `RES0` 59, the band of 232 × 14 that scrolls under the compass window |
| Portrait effects | `RES0` 54–57, 77–81; exported, but no game shows them |

**How overrides are drawn:**
- **Any size works.** Each picture keeps its original place and size on screen, and its click area comes from the original. The HD file only adds detail.
- **Partial sets work.** Only pictures that have a file change.
- **Keep the transparency** for icons, worn pictures, mannequin parts and cursors.
- **The character screen** is composed at 4 × 320 × 400 once any of its art has an override (**ScreenOverlay → Hd Scale**). Pictures without a file are drawn as blocks of their original pixels, so they look exactly as before.
- **The play screen** of all three games is composed from the game's pictures, frame and portraits, and takes no overrides (the compass band below is the exception).
- **The compass band** (`RES0\59.png`, *Strahd's Possession*) replaces the whole band. Keep its shape: 232 wide to 14 high at any scale, with the first 40 columns repeated at the right end as in the original (columns c and c + 192 are the same). The window shows the band's middle part for the facing, placed by its share of the band's width, so a larger band moves in finer steps than the original's 192 positions. The edges are darkened by one factor per window column, the same darkening the original's palette shading gives on average; the original's fixed corner colours are not applied. The window is drawn at its place in the 320 × 400 screen and scales with it. Without the file the compass is the original, pixel for pixel.
- **Films have no overrides.** While a film runs (*Strahd's Possession*'s `CINEnn.ANM`), the whole screen shows its pictures at 320 × 400 in the film's own palette, also when other whole-screen art has overrides.
- **New files are picked up when Play starts.**

### Fonts are not overridden by default

`RES0` 0–10 are the game's fonts, 8 to 12 pixels high. An upscaler that invents detail makes them look worse, so **the engine always draws text from the original glyphs**:
- The export still writes them, one file per glyph (`RES0\0_65.png` is "A" of font 0). The manifest flags each one as `FONT … FLAGGED`.
- Files for them in `RES0\` are ignored unless you switch on **LevelWalk → HD textures → Hd Fonts**.

### Exporting all of it

In Play mode, right-click **LevelLoader** and choose **Export ALL remaining art for HD (RES0, RES1, RES2, RES7, RES8)**. Every picture goes to `originals\<RES>\` as PNG with transparency, in palette 0, the one the engine draws them with. Each folder gets a `manifest.txt` listing, for each file: size, transparency, whether the engine draws it, and what it is (item names, portrait numbers, cursor names, character-screen parts). Blank pictures (empty font cells, empty frames) are skipped.

*Menzoberranzan*:

| File | Entries | Pictures | Size | Notes |
|---|---|---|---|---|
| `RES0` | 109 | 1,231 | 1.1 MB | 896 of them are font glyphs (flagged); 560 blank pictures skipped |
| `RES1` | 629 | 629 | 1.1 MB | 8 entries are header-only and have no picture |
| `RES2` | 207 | 415 | 0.8 MB | 24 blank pictures skipped |
| `RES7` | 3 | 10 | 20 KB | not drawn by the engine yet |
| `RES8` | 27 | 27 | 60 KB | the sky; takes no overrides yet (see [Notes](#notes)) |

All three games, entries / pictures, and how many of the pictures are font glyphs:

| Game | `RES0` | `RES1` | `RES2` | `RES7` | `RES8` | Font glyphs |
|---|---|---|---|---|---|---|
| *Strahd's Possession* | 141 / 1,747 | 405 / 405 | 38 / 47 | 62 / 62 | 73 / 73 | 955 |
| *Menzoberranzan* | 109 / 1,231 | 629 / 629 | 207 / 415 | 3 / 10 | 27 / 27 | 896 |
| *Stone Prophet* | 95 / 1,169 | 595 / 594 | 223 / 503 | 62 / 62 | 30 / 30 | 787 |

`RES3` and `RES4` have their own export (below).

## Exporting the levels

`RES4` and `RES3` are exported level by level: in Play mode, on the level, right-click **LevelLoader** and choose **Export this level's textures for HD** and **Export this level's sprites for HD**. Textures and sprites already exported are kept, so the folders fill up as you go; each level adds its own two lists. The texture export takes the level as it is at the moment, a switch in the position it has. The sprite export leaves out the figures and missiles, in *Menzoberranzan* and *Stone Prophet* the objects and items too, so there it writes nothing: they show whatever picture the game gives at the moment. The export of every level below has all of them.

**Export ALL HD originals (every level)** in the same menu writes them for every level at once, the figures, objects, items and missiles included, each picture once, to the same two folders. `all textures.txt` and `all sprites.txt` say for each file in which levels it is used and as what. It reads the game's files anew, so the running game, its level and its saves stay as they are. That gives:

| Game | Levels | `RES4` textures | `RES3` sprite pictures |
|---|---|---|---|
| *Strahd's Possession* | 32 | 574 | 3,703 |
| *Menzoberranzan* | 35 | 693 | 2,230 |
| *Stone Prophet* | 30 | 891 | 1,720 |

- **Textures:** walls, floor and ceiling tiles, pictures on walls, floor and ceiling, door frames and leaves, every picture of an animated wall, the walls a level's own triggers set and those that show once a trigger opens the wall before them. Switches are there in both positions, if the game lets anyone use them; many pictures of switches only decorate a wall and never change. Two items of the story change walls, and those pictures are there too: the embers of the fires put out (*Menzoberranzan*) and the walls that take an item (*Stone Prophet*).
- **Sprites:** every figure, object and item a level is stored with, from all sides, in all frames, attacking, hit and dying, the figures a level's own triggers create, what the story turns a level's figures and objects into, and all missiles. A missile has no level in the list, since it flies in any.
- **Palette:** both exports write the level's own colours, also while the party sees in the dark (*Menzoberranzan*). A picture that levels with different palettes use is written in the palette of the first one, and an override shows the same colours everywhere. That matters only in *Menzoberranzan*: 113 of the 1,401 sprite pictures its levels share across palettes have other colours from level to level, 95 of them clearly (chairs that are violet in level 45 come out brown), and one texture slightly. In *Stone Prophet* 16 of 998 differ, hardly to be seen; in *Strahd's Possession* none.
- **Set the option Brightness to 0 before exporting** (*Palette Intensity* in *Strahd's Possession*). Both exports write the pictures as bright as the option has them now, and an override keeps the brightness it was made with: the option doesn't change it any more. The export of the remaining art always writes brightness 0.
- **Left out**, since no level's data names it: figures and walls that only the story brings (in *Menzoberranzan* the gate that opens, in *Stone Prophet* walls of the desert), items that only a conversation, a scene or the party leaves on the floor, and the marks spells put over figures (unless a level uses the same picture otherwise). Their overrides work all the same: a file named after the entry is enough.

## Upscaling the exports

`tools/hd_upscale.py` turns the exported originals into override files in one run:

```
python tools/hd_upscale.py <HD folder> --models <folder with the model files>
```

- **What it reads and writes:** every `originals\RES<n>\*.png` in the HD folder, to `RES<n>\` with the same name, so the engine picks them up. Each output is exactly 4× the original, RGBA.
- **Fonts are skipped:** every file a `manifest.txt` flags (the glyphs of the fonts in `RES0`, counted above) is left alone and listed in `upscale_skipped_fonts.txt`.
- **Resumable:** files whose output already exists are skipped; `--force` redoes them. A file that fails is reported at the end and the run goes on.
- **Needs** a GPU with PyTorch, plus `spandrel`, `numpy` and `Pillow`. It was written and run with the CUDA build on an NVIDIA GPU; for AMD cards, the PyTorch build for ROCm is the documented route, not measured yet (see [AMD GPUs (ROCm)](#amd-gpus-rocm)). This is the only tool that is not standard library only.
- **Models are not included.** Download them from [OpenModelDB](https://openmodeldb.info/) and check each one's licence. By default the tool uses `1x-DitherDeleterV3-Smooth.pth` (removes the ordered dither first) and `4x-Fatal-Pixels.pth` (made for pixel art); `--pre`, `--model` and `--no-pre` pick others. Any 4× model that spandrel can load works.
- **Speed:** about 0.3–0.5 s per 64 × 192 picture on a mid-range GPU once the models are loaded. Everything the exports write, without the fonts, is about 5,650 pictures for *Strahd's Possession*, 4,350 for *Menzoberranzan* and 4,200 for *Stone Prophet*: roughly 20–50 minutes a game *(worked out from that speed, not measured)*.

How it keeps transparency clean:
1. Under transparent pixels it copies in the nearest visible colour, so the model does not pull the black background into the edges (no dark halo).
2. Colour: the clean-up model, then the 4× model.
3. Transparency: the 4× model run on the mask alone, faint fringes cut off, and the result kept within half an original pixel of the original outline. Without that last step the model fills narrow gaps, such as between a stool's legs, with a semi-transparent haze.

### Tools and options (research as of 10 December 2026)

What follows is a desk research of tools for upscaling and redrawing the art, without an NVIDIA card and with costs known in advance. Nothing in it was installed or run; versions and prices are as of 10 December 2026 and change. It applies to the HD folders of all three games alike. Where it counts pictures, it assumes **3,000 pictures per game, 9,000 for all three** (an assumption from before every level could be exported at once; it is about 14,200 for all three now, see above, so times and costs come to about half as much again).

### AMD GPUs (ROCm)

- **`hd_upscale.py` should not need an NVIDIA card.** PyTorch's ROCm build keeps the `torch.cuda` interface unchanged ([PyTorch HIP notes](https://docs.pytorch.org/docs/2.15/notes/hip.html)), and the tool only calls `torch.cuda.is_available()` and `.cuda()`; only its error text names NVIDIA. **Not measured on an AMD card yet**: the first trial run (below) settles it.
- **Install:** PyTorch 2.14.1 is on the [rocm7.2 wheel index](https://download.pytorch.org/whl/rocm7.2/torch/); ComfyUI's install guide uses the same command. AMD's own guide names 2.9.1 for ROCm 7.2.1 ([AMD PyTorch install](https://rocm.docs.amd.com/projects/radeon-ryzen/en/latest/docs/install/installrad/native_linux/install-pytorch.html)). `spandrel` 0.4.2 needs Python ≥ 3.10 ([PyPI](https://pypi.org/project/spandrel/)).
- **Fedora:** AMD lists the Radeon RX 7900 XTX as supported, but only for Ubuntu and RHEL ([AMD compatibility matrix](https://rocm.docs.amd.com/projects/radeon-ryzen/en/latest/docs/compatibility/compatibilityrad/native_linux/native_linux_compatibility.html)). Fedora packages ROCm itself and lists gfx1100, the 7900 XTX's chip ([Fedora HC SIG](https://fedoraproject.org/wiki/SIGs/HC)). See also the [Framework forum, January 2026](https://community.frame.work/t/linux-rocm-january-2026-stable-configurations-update/79876).
- **On an AMD Radeon RX 7900 XTX (24 GB) under Fedora**, the own machine costs only power. Redrawing at an assumed 15–30 s per picture takes 12.5–25 h for 3,000 pictures and 37–75 h for 9,000 (own assumption; the only figure for SDXL on that card, 8–12 s without ControlNet, comes from a weak source, see below). For upscaling alone, the 0.3–0.5 s per picture above come from a mid-range GPU, not from this card.
- **Other upscalers on AMD:**
  - [chaiNNer](https://github.com/chaiNNer-org/chaiNNer) 0.26.1 (27 October 2026): NCNN (Vulkan) runs on AMD per its README; PyTorch with ROCm only by manual setup, per a [maintainer in 2023](https://github.com/chaiNNer-org/chaiNNer/issues/1788), no recent report. The README warns that some non-NVIDIA users get black pictures with NCNN (memory or driver). 0.26.0 was the last release with the Python backend; a Rust rewrite is announced.
  - [Upscayl](https://github.com/upscayl/upscayl) 2.15 and [Real-ESRGAN-ncnn-vulkan](https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan) (NCNN/Vulkan; AGPL-3.0 and MIT): need a Vulkan GPU, no AMD list read, unverified for the card. Only four built-in models; other models need an NCNN conversion whose guide is unfinished. How they treat transparency is not documented.
  - [Colibri](https://github.com/JustVugg/colibri) 2.4.0 (6 December 2026) is a program for large language models. Its image mode (Qwen-Image-2.1 over Vulkan, [docs](https://github.com/JustVugg/colibri/blob/main/docs/qwen-image.md)) edits a reference picture from a text prompt, but "leave `mask` and `strength` out": no mask, no strength control, no upscaling, no tile or edge guidance. **Not suited** for this; for pictures not measured on the 7900 XTX (measured: 4.2 s per step at 1024² on an RTX PRO 4000 over Vulkan). HIP appears only in its acknowledgements, not in its backend list.
  - The usual AMD routes are therefore PyTorch with ROCm (this tool, ComfyUI, chaiNNer set up by hand) or NCNN/Vulkan (Upscayl, Real-ESRGAN-ncnn-vulkan).

### Choosing a model

All of these load through spandrel unless noted (ESRGAN, DAT, RGT) and allow private use; check each licence on its page.

| Model | Architecture, licence, year | Notes |
|---|---|---|
| [4x-Fatal-Pixels](https://openmodeldb.info/models/4x-Fatal-Pixels) (the tool's default) | ESRGAN, CC BY-NC-SA 4.0, 2020, "Pixel Art/Sprites" | Trained on anime and manga per its page; no example pictures there |
| [1x-DitherDeleterV3-Smooth](https://openmodeldb.info/models/1x-DitherDeleterV3-Smooth) (the tool's default clean-up) | ESRGAN 1×, WTFPL, 2021, removes dither | Trained on Riemersma dither, not the ordered dither of the DOS games; whether it helps, the trial run shows |
| [4x-PixelPerfectV4](https://openmodeldb.info/models/4x-PixelPerfectV4) | ESRGAN, WTFPL, 2020, "Sprite Upscaler" | Candidate for sprites; its example comparison is only an external link (not opened) |
| [4x-PBRify-UpscalerV4](https://openmodeldb.info/models/4x-PBRify-UpscalerV4) | DAT2, CC0, 2025, game textures of the 2000s | Newest texture model, slower; not trained on 64 × 64 pixel art with dither (unverified) |
| [4x-PBRify-RPLKSRd-V3](https://openmodeldb.info/models/4x-PBRify-RPLKSRd-V3) | RealPLKSR-dysample, CC0, 2024, about 8× faster than DAT2 | Its author says "only with ComfyUI" (chaiNNer not updated); whether spandrel loads it is not checked |
| [4x-Textures-GTAV-rgt-s-dither](https://openmodeldb.info/models/4x-Textures-GTAV-rgt-s-dither) | RGT-S, CC BY 4.0, 2024, game textures plus dither removal; `.pth`, `.safetensors`, `.onnx` | The only newer model found tagged both "dedither" and "game-textures" |

- **OpenModelDB has no pixel-art or dither model newer than 2021.** Newer architectures (DAT, RGT, SPAN, RealPLKSR) exist there only for game textures and photos or anime (from the 672 model files in its [data repository](https://github.com/OpenModelDB/open-model-database)). How any model does on 1994 pixel art with ordered dither is unverified.
- **Compare them:** run 4x-PixelPerfectV4, 4x-Fatal-Pixels, 4x-PBRify-UpscalerV4 and 4x-Textures-GTAV-rgt-s-dither each with and without DitherDeleterV3 (`--no-pre`) on the trial set below. The PBRify models are in [Kim2091's releases](https://github.com/Kim2091/Kim2091-Models/releases).

### Redrawing with an image model (ComfyUI)

Upscaling keeps the original's drawing; an image model redraws it with new detail and can drift from it. The route on AMD is [ComfyUI](https://github.com/Comfy-Org/ComfyUI/blob/master/docs/installation.md) 0.48.0 (9 December 2026) on ROCm: a UI plus an [HTTP interface for batches](https://docs.comfy.org/development/comfyui-server/comms_overview). An [AMD blog post](https://rocm.blogs.amd.com/artificial-intelligence/comfyui-radeon-9000/README.html) lists the 7900 XTX as tested (Ubuntu, ROCm 7.1, Docker recommended).

In order of preference:
1. **SDXL + [Tile ControlNet (xinsir)](https://huggingface.co/xinsir/controlnet-tile-sdxl-1.0) + [Ultimate SD Upscale](https://github.com/ssitu/ComfyUI_UltimateSDUpscale):** image-to-image guided by the original, the most proven way to keep outlines. ControlNet Apache-2.0, 1B, input about 1024²; the upscale node is GPL-3.0, and its page calls upscaling in tiles "unstable". Likely to run on ROCm, model not measured.
2. **[SeedVR2](https://huggingface.co/ByteDance-Seed/SeedVR2-3B) 7B** ("conservative"): one-step diffusion, Apache-2.0; 7B is 16.5 GB in FP16, 8.2 GB in FP8. Built into ComfyUI since 0.28 ([docs](https://docs.comfy.org/tutorials/utility/seedvr2)); ROCm fixes are in the [node](https://github.com/numz/ComfyUI-SeedVR2_VideoUpscaler); INT8 sometimes gives black pictures. Built for video and photos, pixel art not documented; its model card says it can oversharpen slightly damaged input.
3. **[FLUX.2 klein](https://bfl.ai/blog/flux2-klein-towards-interactive-visual-intelligence) 4B:** text-to-image, image-to-image, multiple references; Apache-2.0, about 13 GB (the 9B variant is non-commercial). Fits in 24 GB; no ROCm report found, faithfulness to the original for textures unverified.

Also found, none checked on AMD: [Z-Image-Turbo](https://huggingface.co/Tongyi-MAI/Z-Image-Turbo) (6B, Apache-2.0, about 16 GB, 8 steps; its edit variant not released); Qwen-Image-2.1 with a [restore LoRA](https://comfyui-wiki.com/en/news/2026-10-07-qwen-image-2-1-restore-lora) (non-commercial licence, 33 GB checkpoint; its author: "a redraw, not a recovery"; built for photos); [SUPIR](https://github.com/Fanghua-Yu/SUPIR) (SDXL-based, non-commercial, 12 GB + 16 GB in low-memory mode, maintenance unclear).

**Batches:** drive ComfyUI over its HTTP interface with a fixed seed scheme, a fixed prompt per kind of picture and the same settings for all. A style LoRA trained on the best 20–50 results is an option; LoRA training on AMD is unverified (Scenario sells it as a paid service).

### Tile seams

Walls, floors and ceilings repeat, so their edges must still meet after upscaling.
- **No proven way keeps the seam after an AI redraw with ControlNet.** The [Universal Seamless Tiles](https://github.com/OliverCrosby/ComfyUI-Universal-Seamless-Tiles) node (MIT; SDXL, Flux, Wan) makes generation tile, but its page says it does not act on ControlNet hint images.
- **Proposal (unverified):** before the model, pad the texture cyclically, or build a 3 × 3 mosaic of it, upscale that and cut out the middle. Second choice: SDXL + Tile ControlNet on the mosaic.
- **Seam test:** shift the picture by 50 % in both directions and look at the seam; no jump in brightness or pattern.

### Material maps

The engine does not use material maps yet; these tools would make normal, roughness or height maps from the art. **None is trained on or checked with pixel art**, and the originals have lighting painted in, which disturbs height maps (a note by the PBRify author).
- **[PBRify_Remix](https://github.com/Kim2091/PBRify_Remix)** for walls, floors and ceilings: upscaling plus normal and roughness maps ([1x-PBRify-NormalV3](https://openmodeldb.info/models/1x-PBRify-NormalV3)), CC0, a chaiNNer chain; runs in the same PyTorch setup as spandrel. Leave its height map off (the default is too strong); its author says height maps need shadows removed first. Trained on photos from ambientCG and Poly Haven.
- **[Laigter](https://github.com/azagaya/laigter)** for sprites: normal, parallax, specular and occlusion maps; GPL-3.0; Linux build (Qt) and a command line, one texture per call, so batches need a script.
- **Not checked:** [DeepBump](https://github.com/HugoTini/DeepBump) (Blender add-on, GPL-3.0), [Materialize](https://boundingboxsoftware.com/materialize/) (GPL v3, maintenance unclear), [SpriteIlluminator](https://www.codeandweb.com/spriteilluminator) 3.0 (49.99 $), [Adobe Substance 3D Sampler](https://www.adobe.com/products/substance3d/apps/sampler.html) (56.99 €/month incl. VAT, Linux not mentioned), [Marigold IID Appearance](https://huggingface.co/prs-eth/marigold-iid-appearance-v1-1) and [StableNormal](https://github.com/Stable-X/StableNormal) (built for photos of scenes), [fal.ai Patina](https://fal.ai/models/fal-ai/patina/material) (tiling maps up to 2048 px, 0.08 $ for 1024² with five maps; 0.17 $ for [extraction from a photo](https://fal.ai/models/fal-ai/patina/material/extract); only sensible for wall, floor and ceiling textures).

### What to use for which picture

The research's recommendation, to be confirmed by the trial run:
- **Walls, floors, ceilings (tiling):** a 4× model (texture model or pixel-art model), then the seam test; for the seam, the mosaic proposal above. Second choice: SDXL + Tile ControlNet on the mosaic.
- **Sprites with transparency:** this tool's pipeline (edge colour under transparency, alpha separate, outline kept) with 4x-PixelPerfectV4; second choice 4x-Fatal-Pixels, today's default. Redraw with an image model only on a neutral background, and take the alpha afterwards from the upscaled original alpha.
- **Portraits, icons, screen backgrounds, sky:** remove the dither, then 4×, then optionally SeedVR2 or image-to-image at low strength. This is where redrawing drifts most from the original (faces): check against the original side by side.
- **Fonts:** never (see above).

### Trial run before every full run

Before a full run with any model or chain, take about 20 pictures of each kind (20 walls, 20 sprites, 20 portraits or other 2D art) and check:
1. **It runs:** on your own GPU the chain is stable: `torch.cuda.is_available()` is true, no black outputs, no out-of-memory errors. Note the time per picture and the peak memory, and extrapolate to 3,000 and 9,000 pictures.
2. **Faithful:** scale the HD picture back to the original size and compare it with the original ([odiff](https://github.com/dmtrKovalenko/odiff) or [pixelmatch](https://github.com/mapbox/pixelmatch), see [tools.md](tools.md)). Palette, outlines and lettering must not tip over.
3. **Seams:** the 50 % shift test above; no jump in brightness or pattern.
4. **Transparency:** lay each sprite on black, white and magenta; no fringe, no haze between legs and the like.
5. **Style:** five pictures of one set (for example five walls of one level) side by side: do they look like one family? Then look at them in the engine at game size.
6. **Decide:** if the own GPU is good enough (quality, and 3,000 pictures in at most 1–2 days), stay on it. Good quality but too slow: rent a 4090 or L40S (costs below). **Poor quality: change the model, don't rent.** Renting changes only speed and gives access to CUDA-only nodes, not quality. A trial run on a rented GPU costs under 5 €.

### Renting a GPU, and what it costs

Rent only if the trial run shows the own GPU's quality or speed is not enough. GPU time is billed by the hour or second, so it is cheap. Prices as of 10 December 2026, without VAT, in the provider's currency (not converted).

**Totals** (assumptions below; 3,000 pictures / all three games, 9,000):
- Upscaling only: about 1–5 € (9,000: 1–7 €).
- Redrawing at 10 s per picture: about 3–22 € (9,000: 9–56 €); at a pessimistic 30 s: about 9–57 € (9,000: 26–161 €).

| Provider | GPU and price | Notes |
|---|---|---|
| [RunPod](https://www.runpod.io/pricing) | RTX 4090 24 GB 0.89 $/h (Secure), 0.34 $/h (Community); L40S 48 GB 1.09 $/h; A100 80 GB 2.09 $/h; per second, no minimum | Official [ComfyUI template](https://docs.runpod.io/tutorials/pods/comfyui); files by [runpodctl, scp or rsync](https://docs.runpod.io/pods/storage/transfer-files); the volume disk is deleted when the pod ends, a network volume stays ([docs](https://docs.runpod.io/pods/storage/types)); EU locations not confirmed. The Community price shows only in the page's structured data |
| Hetzner [GEX45](https://www.hetzner.com/dedicated-rootserver/gex45/) | RTX PRO 4000 Blackwell 24 GB, Helsinki; 0.3429 €/h or 214 €/month; no minimum term | Own root server, set up ComfyUI yourself. Whether the 209 € setup fee also applies to hourly use is unverified. GEX131 (96 GB): 2.4022 €/h, setup 1,499 € ([GPU matrix](https://www.hetzner.com/dedicated-rootserver/matrix-gpu/)) |
| [Scaleway](https://www.scaleway.com/en/pricing/gpu/) | L4 24 GB 0.79 €/h; L40S 48 GB 1.47 €/h; H100 80 GB 2.87 €/h; Paris and Warsaw | Billing step not stated |
| [Verda](https://verda.com/pricing) (formerly DataCrunch) | RTX A6000 48 GB 0.951 $/h; RTX PRO 4500 32 GB 1.00 $/h; L40S 1.958 $/h; H100 5.619 $/h; spot at half price | Helsinki company, advertises SOC 2 and GDPR; no minimum term; no 24 GB card |
| [Nebius](https://nebius.com/prices) | L40S from 1.55 $/h (Intel) / 1.82 $/h (AMD); H100 4.50 $/h | Regions and billing step not stated |
| [OVHcloud](https://www.ovhcloud.com/en/public-cloud/gpu/) | L40S from 1.80 $/h; L4 24 GB from 1 $/h; H100 from 2.99 $/h; per second | Locations not stated on the page read |
| [Lambda](https://lambda.com/pricing) | A6000 48 GB 1.09 $/h; A10 24 GB 1.29 $/h; A100 40 GB 1.99 $/h | Locations not read |
| [Vast.ai](https://vast.ai/pricing) | Marketplace, per second, no minimum, "40+ data centres"; prices only dynamic | An aggregator (16 November 2026) gives RTX 4090 from 0.27 $/h, median 0.50 $/h, not checked at the source; hosts vary in quality |

**Worked examples** (with 2 h setup; 3,000 / 9,000 pictures):
- Upscaling, RunPod 4090: 2.15 $ / 2.89 $ (Secure), 0.82 $ / 1.10 $ (Community).
- Redrawing at 10 s: 4090 Community 3.5 $ / 9.2 $; 4090 Secure 9.2 $ / 24 $; L40S RunPod 11.3 $ / 29 $; Hetzner GEX45 3.5 € / 9.3 €; Scaleway L40S 15 € / 40 €; Verda L40S 20 $ / 53 $; Nebius L40S 16 $ / 42 $; OVHcloud L40S 18.6 $ / 49 $; Lambda A6000 11 $ / 29 $.
- Redrawing at 30 s: 4090 Community 9.2 $ / 26 $; 4090 Secure 24 $ / 69 $; Hetzner 9.3 € / 26 €; Scaleway L40S 40 € / 113 €.

**Assumptions:**
- 3,000 pictures per game, 9,000 for three; each sum includes 2 h of setup (installing ComfyUI and models, trial run).
- Upscaling: 0.5 s per picture (the upper end of the speed above, mid-range GPU): 0.42 h for 3,000, 1.25 h for 9,000.
- Redrawing: 10 s per picture on a 24 GB card of the 4090 class (SDXL + Tile ControlNet, one 1024² pass) is an own assumption; the anchor is 5.2 s for SDXL at 1024², 20 steps, without ControlNet, measured by AMD on a Radeon AI PRO R9700, not a 7900 XTX. 3,000 pictures = 8.3 h, 9,000 = 25 h; at 30 s: 25 h / 75 h. Weaker cards (L4) take longer by an unknown factor, so their figures are lower bounds.

**Which to rent:**
- Quick and simple: RunPod with the official ComfyUI template and a 4090 (24 GB) or L40S (48 GB); a network volume for models and results.
- In the EU, with a root server: Hetzner GEX45 (ask first whether the setup fee applies to hourly use); second choice Scaleway.

### Third-party services and your data

**Do not upload game art to third-party services.** The pictures are copyrighted game art; whether uploading them to a third party is allowed even for personal use has not been checked. Some services publish or keep what you send (below). Prefer your own GPU; a rented machine runs your own setup, but the pictures still leave your computer.

Services that charge per picture (only if you don't want to run anything yourself; 3,000 / 9,000 pictures):
- [fal.ai SeedVR2](https://fal.ai/models/fal-ai/seedvr/upscale/image): 0.001 $ per megapixel ([pricing](https://fal.ai/pricing)); at 1024 × 1536 output about 4.7 $ / 14 $. Whether input or output megapixels count is not stated.
- fal.ai FLUX 2 Edit: 0.012 $ per "processed" megapixel (not defined), about 38 $ / 113 $ at 1024², up to double if the input counts.
- [Stability API](https://docs.stability.ai/pricing): Fast 0.02 $, Conservative 0.40 $, Creative 0.60 $ per call: 60 $ / 180 $, **1,200 $ / 3,600 $**, 1,800 $ / 5,400 $. Not worth it.
- [Replicate](https://replicate.com/pricing): [clarity-upscaler](https://replicate.com/philz1337x/clarity-upscaler) about 0.013 $ per run (varies), 39 $ / 117 $; own GPU time there 3–4× dearer than at RunPod.
- [Topaz Gigapixel](https://www.topazlabs.com/pricing) (local program, Mac and PC, no Linux mentioned): flat 149 $/year (29 $/month with a yearly term), Pro 499 $/year; fitness for pixel art and batches unverified.
- [Magnific](https://magnific.com/pricing) from 12 €/month (yearly), Scenario Pro 45 $/month with own model training from 10–30 pictures; neither states a price per upscale.

What the providers do with your pictures, as far as read:
- **fal.ai:** generated files stay publicly reachable on its CDN for at least 7 days unless you set an access list ([FAQ](https://fal.ai/docs/model-apis/faq)); how long inputs are kept is not stated.
- **Stability:** may use inputs and outputs for training per its [privacy policy](http://stability.ai/privacypolicy); you can object.
- **Scenario:** inputs stay private but are processed by hosting and model providers.
- **RunPod:** Secure Cloud runs in T3/T4 data centres and hosts may not look at pod data per its terms; Community Cloud is a network of third-party hosts; US company with a GDPR statement for EU regions ([docs](https://docs.runpod.io/references/security-and-compliance)).
- **Hetzner** (Helsinki, Falkenstein), **Scaleway** (Paris, Warsaw), **Verda** (Helsinki company): EU locations per their pages, your own server or instance. Verda's data-centre locations and OVHcloud's seat and locations are not confirmed.
- **Not checked:** Lambda (US company), Nebius, Vast.ai (marketplace of third-party hosts), Replicate, the Topaz API.

### Not verified

- **No report measures PyTorch with ROCm, ComfyUI or spandrel on a Radeon RX 7900 XTX under Fedora 44.** Only pieces are confirmed: AMD lists the card (Ubuntu, RHEL), Fedora packages ROCm for gfx1100, PyTorch wheels for rocm7.2 exist, AMD tested ComfyUI on the 7900 XTX (Ubuntu).
- **Speed of SDXL, FLUX and SeedVR2 on the 7900 XTX with ROCm 7.2:** no first-hand measurement. There is only AMD's R9700 figure and [Apatero](https://apatero.com/blog/comfyui-fedora-linux-amd-gpu-installation-guide-2025)'s 8–12 s for SDXL on the 7900 XTX under Fedora (a vendor of a paid alternative, no method given).
- **How much faster a 4090 or L40S is than the 7900 XTX:** not measured.
- **Quality of any model on 1994 pixel art with ordered dither:** only model descriptions; no example pictures on the Fatal-Pixels and PixelPerfectV4 pages.
- **Runs on the 7900 XTX, without evidence:** FLUX.2 klein, Z-Image, Qwen-Image, SUPIR, DeepBump, Materialize, SpriteIlluminator, RealPLKSR-dysample in spandrel; Colibri's image mode.
- **chaiNNer with PyTorch-ROCm:** only the 2023 maintainer statement; Upscayl and ncnn-vulkan on AMD: only the Vulkan requirement.
- **Tile seams after an AI redraw:** no proven method; the mosaic is a proposal.
- **Material maps from pixel art:** quality unverified; painted-in light disturbs height maps.
- **LoRA training for image models on AMD:** unverified.
- **Prices not readable or incomplete:** Vast.ai (dynamic), Genesis Cloud (page did not load), Topaz API (no USD price), Magnific and Scenario (no price per upscale), OVHcloud, Lambda and Nebius (locations, billing step), Hetzner (setup fee with hourly billing; deletion after cancellation), RunPod (EU data centres; deletion after "Terminate" except the volume disk), Stability (input limits, alpha support), fal.ai (input or output megapixels; how long inputs are kept).

## Exporting a level's originals

In Play mode, right-click the **LevelLoader** component on **LevelWalk** and choose **Export this level's textures for HD**. That writes the current level's original textures to `originals\RES4\`, with a list of where each is used. The list takes the wall faces, floor, ceiling and overlays, whatever else the built meshes draw (door frames, the leaves' sides) and, in *Strahd*, the floor and ceiling tiles of the picture behind the view.

Level 1 of *Menzoberranzan* (the inn, wall set 0) uses 14 entries:

| Entry | What |
|---|---|
| 10, 11 | inn door, left and right half |
| 15, 16 | plank wall (two variants) |
| 19 | plank wall with a window |
| 30, 31 | bottle shelves behind the bar, left and right half |
| 32, 33 | fireplace, left and right half |
| 43 | dartboard (overlay, with transparency) |
| 44 | bear banner (overlay, with transparency) |
| 45 | framed painting (overlay, with transparency) |
| 995 | ceiling (tile 19) |
| 996 | floor (tile 20) |

## Notes

- **Overridden:**
  - walls, doors, and the pictures on walls, floor and ceiling (`RES4`)
  - sprites (`RES3`)
  - all 2D art the interface draws (`RES0`, `RES1`, `RES2`), except fonts unless switched on
- **Not overridable yet:** `RES7` is exported but not drawn by the engine yet. `RES8` (the sky of all three games: cloud tiles, sun, moon, mountains) is drawn into the picture behind the 3D view in the original's pixels; its draw calls are recorded with their entries (`IndexedCanvas.Ops`, with shade and clip), ready for an HD composer, but no override is applied yet. The floor and ceiling themselves are drawn the same way in all three games, so an override of their `RES4` tiles is loaded (`HdOverridden` lists it) but shows only from above; HD for them needs a shader on the same row tables (formats/sintab.md). The engine's own sheet (V) and its text labels use Unity's font, not game art.
- **Checked:** with a blue-tinted 4× `RES2\6.png` (the AC shield), the character screen differed from the original only inside the two shields: 6,192 pixels at 4×, none elsewhere. The digits on the shield stayed the original font. With a recoloured `RES0\58_0.png`, cursor 0 came from the file and the other cursors stayed original.
- **Distance darkens only the original's pixels.** The eye darkens walls, the pictures on them and sprites by distance through palette-index steps (formats/sintab.md, "Walls"), in *Stone Prophet* through its colour tables; an override is drawn unshaded in all three games, as bright far away as near.
- **S's inventory: a band of original pixels.** The inventory screen keeps rows 98–113 across the screen when it opens and puts them back before each item description, the first right after opening and one each time a description runs out (`ScreenLayers.GetBlock`, `PutBlock`, as the original's `gfx_get_block`). The kept rows are original pixels, so with overrides for the inventory's `RES2` pieces that reach those rows (from the top of a column: the portrait box `RES2` 0, an empty member's column `RES2` 2) that band shows coarse original pixels in an otherwise detailed screen from the moment it opens; the description bar covers it while it shows. Without overrides nothing changes.
- **S's inventory reopened within one frame keeps the old picture (overrides only).** `ScreenOverlay` draws only the calls added since the last frame; it starts over when the layer opens, when the list got shorter or when its last call changed. Closing and reopening within one Unity frame could pass all three. No input does that today; a new way to do it needs a counter that `ScreenLayers.OpenFull` raises.
- **The face check will fail for overridden faces.** It compares rendered walls with the decoded originals (`[CHECK]` at the start of Play).
