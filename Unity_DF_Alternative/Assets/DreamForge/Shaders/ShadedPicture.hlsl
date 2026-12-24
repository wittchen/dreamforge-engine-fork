// SPDX-License-Identifier: GPL-3.0-only
// The shade of an HD picture's pixel, from the original's palette indices beneath it (LevelUnlit, HdFloor).
#ifndef DREAMFORGE_SHADED_PICTURE
#define DREAMFORGE_SHADED_PICTURE

TEXTURE2D(_IndexTex);       // the original's palette index in r, its cover in g (Simulation.PaletteShade.Pack)
TEXTURE2D(_PaletteTex);     // the palette's colours, 256 wide, a row for every shade step (Simulation.PaletteShade.Steps, PictureSteps)

// An HD picture's pixel, moved from the palette the file is drawn in (the last row of _PaletteTex) to the one shown
// and darkened as the original's 3 x 3 texels beneath it (a smooth window, a quadratic B-spline) are at these two
// steps, the second as much as `second` says: the more a texel's plain colour is like the pixel's own, the more
// it counts, so an outline moved a little in the HD picture keeps its colour and no edge of a texel shows. What
// the pixel differs from a texel stays as far as the step leaves the palette contrast (alpha of _PaletteTex,
// PaletteShade.PictureSteps). Nothing is divided by a colour: black needs no care, and fog lightens it (P).
// Beyond its edges the picture goes on with the edge's texels, or from the other side if it repeats.
half3 ShadedPicture(half3 picture, float2 uv, int2 steps, float second, bool repeats)
{
    uint width, height;
    _PaletteTex.GetDimensions(width, height);
    int own = (int)height - 1;
    _IndexTex.GetDimensions(width, height);
    int2 size = int2(width, height);
    if (repeats) uv = frac(uv);
    float2 p = uv * float2(width, height);
    int2 middle = (int2)floor(p);
    float2 f = p - floor(p);
    float2 window[3] = { 0.5 * (1.0 - f) * (1.0 - f), 0.75 - (f - 0.5) * (f - 0.5), 0.5 * f * f };
    float3 sum = 0.0;
    float weights = 0.0;
    for (int y = 0; y < 3; y++)
    for (int x = 0; x < 3; x++)
    {
        int2 texel = middle + int2(x, y) - 1;
        if (repeats) texel += size * (int2(texel < 0) - int2(texel >= size));
        else texel = clamp(texel, int2(0, 0), size - 1);
        int index = (int)round(LOAD_TEXTURE2D(_IndexTex, texel).r * 255.0);
        float3 apart = picture - LOAD_TEXTURE2D(_PaletteTex, int2(index, own)).rgb;
        float4 dark = lerp(LOAD_TEXTURE2D(_PaletteTex, int2(index, steps.x)), LOAD_TEXTURE2D(_PaletteTex, int2(index, steps.y)), second);
        float unlike = 1.0 + 650.25 * dot(apart, apart);   // 650.25: (255 / 10) squared, 10 of 255 apart counts little
        float weight = window[x].x * window[y].y / (unlike * unlike);
        sum += weight * (dark.rgb + dark.a * apart);
        weights += weight;
    }
    return (half3)saturate(sum / weights);
}

#endif
