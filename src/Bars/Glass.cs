using System.Runtime.InteropServices;

namespace JarvisDesktop.Bars;

/// <summary>
/// The glass of the video: a still copy of the wallpaper, blurred, more vivid, darker and tinted. Windows is asked for its picture once,
/// when the look or the wallpaper changes. After that the glass costs nothing. What is kept is tiny (one point for 8 x 8 pixels).
/// </summary>
public sealed class Glass
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern nint GetShellWindow(); [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r); [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how);

    readonly int _left, _top, _step, _w, _h; readonly float[] _soft;   // red, green, blue for each point, 0 to 1

    /// <param name="pixels">BGRA of the whole desktop.</param>
    public Glass(ReadOnlySpan<byte> pixels, int left, int top, int width, int height, int step)
    {
        (_left, _top, _step, _w, _h) = (left, top, step, Math.Max(1, width / step), Math.Max(1, height / step)); _soft = new float[_w * _h * 3];
        for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++)
            {
                int r = 0, g = 0, b = 0, n = 0; for (int j = 0; j < step; j += 2) { int at = ((y * step + j) * width + x * step) * 4; for (int i = 0; i < step; i += 2, at += 8) { b += pixels[at]; g += pixels[at + 1]; r += pixels[at + 2]; n++; } }
                int o = (y * _w + x) * 3; float k = 1f / (255 * n); (_soft[o], _soft[o + 1], _soft[o + 2]) = (r * k, g * k, b * k);
            }
        for (int i = 0; i < 3; i++) { Blur(true); Blur(false); }
    }

    /// <summary>A picture of the desktop as it is now. Null when Windows has none (Explorer is not there).</summary>
    public static Glass? Take()
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp(); var desktop = GetShellWindow(); if (desktop == 0 || !GetWindowRect(desktop, out var r) || r.Right - r.Left < 100) { Log.Warn("Bar: blurred desktop picture unavailable, Explorer window or rectangle missing"); return null; } int w = r.Right - r.Left, h = r.Bottom - r.Top;
        using var paper = new Paper(w, h); if (!PrintWindow(desktop, paper.Dc, 2)) { Log.Warn($"Bar: blurred desktop picture failed, size {w}x{h}, PrintWindow returned false"); return null; } var glass = new Glass(paper.Pixels, r.Left, r.Top, w, h, 8); Log.Write($"Bar: blurred desktop picture {w}x{h}, {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms"); return glass;
    }

    /// <summary>Each point becomes the middle of its neighbours, 2 on each side. Three times this is as good as the real thing.</summary>
    void Blur(bool across)
    {
        const int R = 2; int length = across ? _w : _h, lines = across ? _h : _w, step = across ? 3 : _w * 3, next = across ? _w * 3 : 3; var line = new float[length];
        for (int l = 0; l < lines; l++) for (int c = 0; c < 3; c++)
            {
                int start = l * next + c; float sum = 0; for (int i = 0; i < length; i++) line[i] = _soft[start + i * step];
                for (int i = -R; i <= R; i++) sum += line[Math.Clamp(i, 0, length - 1)];
                for (int i = 0; i < length; i++) { _soft[start + i * step] = sum / (2 * R + 1); sum += line[Math.Min(i + R + 1, length - 1)] - line[Math.Max(i - R, 0)]; }
            }
    }

    /// <summary>The glass for one place on the screen. "at" says where to put the picture on a paper that lies at x, y.</summary>
    /// <param name="tint">Color of the look, 0xRRGGBB. It covers 55 percent, and more when the wallpaper is so bright that white text could not be read.</param>
    public Picture Piece(int x, int y, int width, int height, uint tint, out Box at)
    {
        int x0 = Math.Clamp((x - _left) / _step - 1, 0, _w - 1), y0 = Math.Clamp((y - _top) / _step - 1, 0, _h - 1), x1 = Math.Clamp((x + width - _left) / _step + 2, x0 + 1, _w), y1 = Math.Clamp((y + height - _top) / _step + 2, y0 + 1, _h), w = x1 - x0, h = y1 - y0;
        var part = new float[w * h * 3]; float brightest = 0, tr = (tint >> 16 & 255) / 255f, tg = (tint >> 8 & 255) / 255f, tb = (tint & 255) / 255f; const float vivid = 1.5f, dark = .82f;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                int from = ((y0 + j) * _w + x0 + i) * 3, to = (j * w + i) * 3; float r = _soft[from], g = _soft[from + 1], b = _soft[from + 2], grey = .213f * r + .715f * g + .072f * b;
                (part[to], part[to + 1], part[to + 2]) = (Math.Clamp(grey + (r - grey) * vivid, 0, 1) * dark, Math.Clamp(grey + (g - grey) * vivid, 0, 1) * dark, Math.Clamp(grey + (b - grey) * vivid, 0, 1) * dark);
                brightest = Math.Max(brightest, Light(part[to], part[to + 1], part[to + 2]));
            }
        float veil = .55f, own = Light(tr, tg, tb); while (veil < .92f && brightest * (1 - veil) + own * veil > .15f) veil += .03f;
        var pixels = new byte[w * h * 4]; for (int i = 0; i < w * h; i++) { pixels[i * 4] = Byte(part[i * 3 + 2], tb); pixels[i * 4 + 1] = Byte(part[i * 3 + 1], tg); pixels[i * 4 + 2] = Byte(part[i * 3], tr); pixels[i * 4 + 3] = 255; }
        at = Box.At(_left + x0 * _step - x, _top + y0 * _step - y, w * _step, h * _step); return new(pixels, w, h);
        byte Byte(float v, float t) => (byte)MathF.Round((v * (1 - veil) + t * veil) * 255);
    }
    /// <summary>How bright a color is for the eye (the measure behind the rule "text needs 4.5 : 1").</summary>
    static float Light(float r, float g, float b) => .2126f * Linear(r) + .7152f * Linear(g) + .0722f * Linear(b);
    static float Linear(float v) => v <= .04045f ? v / 12.92f : MathF.Pow((v + .055f) / 1.055f, 2.4f);
}
