// SPDX-License-Identifier: GPL-3.0-only
// Where to sample an HD picture with a smooth filter so that its pixels show with sharp edges when it is drawn enlarged: the
// coordinate is drawn to the middle of its pixel, and only one screen pixel around the edge between two of them lies between
// both. Where the picture is drawn smaller, uv as it is; sample with the derivatives of the unchanged uv, so that the
// mipmaps stay the same. size: the picture's width and height in pixels.
#ifndef DREAMFORGE_SHARP_PIXELS
#define DREAMFORGE_SHARP_PIXELS

float2 SharpPixels(float2 uv, float2 size)
{
    float2 at = uv * size;
    float2 screen = clamp(fwidth(at), 1e-5, 1.0);   // a screen pixel in the picture's pixels
    float2 edge = floor(at + 0.5);
    return (edge + clamp((at - edge) / screen, -0.5, 0.5)) / size;
}

#endif
