using System;
using Godot;

namespace DropNotify;

/// <summary>The window's small icons (edit, remove), drawn in code: mods have no editor icons to borrow.</summary>
internal static class Icons
{
    const int Size = 16;
    static readonly Color Ink = new(0.85f, 0.85f, 0.85f);

    static Texture2D? s_pencil, s_cross;

    public static Texture2D Pencil => s_pencil ??= Draw(img =>
    {
        // A pencil from bottom-left to top-right: a thick body and a sharp tip.
        for (int i = 4; i <= 12; i++) Dot(img, i, Size - 1 - i, 1);
        Dot(img, 13, 2, 0); Dot(img, 2, 13, 0); Dot(img, 3, 12, 0);
        img.SetPixel(1, 14, Ink);
    });

    public static Texture2D Cross => s_cross ??= Draw(img =>
    {
        for (int i = 3; i <= 12; i++) { Dot(img, i, i, 0); Dot(img, i, Size - 1 - i, 0); }
    });

    static Texture2D Draw(Action<Image> paint)
    {
        Image img = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        paint(img);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>A square of (2r+1) or 2x2 pixels at (x, y), clipped to the image.</summary>
    static void Dot(Image img, int x, int y, int r)
    {
        int from = r == 0 ? 0 : -r, to = r == 0 ? 1 : r;
        for (int dx = from; dx <= to; dx++)
            for (int dy = from; dy <= to; dy++)
                if (x + dx is >= 0 and < Size && y + dy is >= 0 and < Size) img.SetPixel(x + dx, y + dy, Ink);
    }
}
