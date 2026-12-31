namespace JarvisDesktop.Canvas;

/// <summary>Places on the ground: who covers whom, and where there is room. All lengths are pixels of the screen, y grows downwards.</summary>
public static class Layout
{
    /// <summary>The space between two windows that lie next to each other (at 100 %).</summary>
    public const double Gap = 64;
    public readonly record struct Key(nint Handle, uint ProcessId);
    public readonly record struct Rect(double X, double Y, double Width, double Height)
    {
        public double Right => X + Width; public double Bottom => Y + Height; public double CenterX => X + Width / 2; public double CenterY => Y + Height / 2;
        public bool Near(Rect o, double gap) => X < o.Right + gap && Right + gap > o.X && Y < o.Bottom + gap && Bottom + gap > o.Y;
        public bool Holds(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;
        public Rect At(double x, double y) => this with { X = x, Y = y };
    }

    public static bool Free(Rect r, IReadOnlyList<Rect> taken, double gap) { foreach (var o in taken) if (r.Near(o, gap)) return false; return true; }

    /// <summary>
    /// The nearest place where this window lies on nothing else. It moves straight to the side, up or down if that is enough. A step up or
    /// down counts more than a step to the side, so a group of windows grows in the shape of the screen.
    /// </summary>
    public static Rect Room(Rect wish, IReadOnlyList<Rect> taken, double gap)
    {
        if (Free(wish, taken, -2)) return wish;                                                       // two windows edge to edge are fine as they are
        double Cost(double x, double y) => Math.Sqrt(Math.Pow(x - wish.X, 2) + Math.Pow(2 * (y - wish.Y), 2)) + (x < wish.X ? 1 : 0) + (y < wish.Y ? 1 : 0);
        var xs = taken.SelectMany(r => new[] { r.Right + gap, r.X - gap - wish.Width }).Append(wish.X).Distinct().ToList(); var ys = taken.SelectMany(r => new[] { r.Bottom + gap, r.Y - gap - wish.Height }).Append(wish.Y).Distinct().ToList();
        var best = wish.At(taken.Max(r => r.Right) + gap, wish.Y); double cost = Cost(best.X, best.Y);
        foreach (double x in xs) foreach (double y in ys) if (Cost(x, y) is var c && c < cost && Free(wish.At(x, y), taken, gap - 1)) (best, cost) = (wish.At(x, y), c);
        return best;
    }

    /// <summary>How much of a window is hidden by those above it: 0 = nothing, 1 = everything.</summary>
    public static double Covered(Rect r, IReadOnlyList<Rect> above)
    {
        const int across = 16, down = 12; int hidden = 0;
        for (int i = 0; i < across; i++) for (int j = 0; j < down; j++) { double x = r.X + r.Width * (i + .5) / across, y = r.Y + r.Height * (j + .5) / down; foreach (var a in above) if (a.Holds(x, y)) { hidden++; break; } }
        return hidden / (double)(across * down);
    }
}
