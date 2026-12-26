namespace JarvisDesktop.Canvas;

/// <summary>
/// The places of the windows on the endless space. A window keeps its place as long as it exists, so that the user can remember
/// where things are. New windows go around the one in front, without overlapping, in the shape of the screen.
/// </summary>
public sealed class Layout
{
    public const double Gap = 120;
    public readonly record struct Key(nint Handle, uint ProcessId);
    public readonly record struct Rect(double X, double Y, double Width, double Height)
    {
        public double Right => X + Width; public double Bottom => Y + Height; public double CenterX => X + Width / 2; public double CenterY => Y + Height / 2;
        public bool Near(Rect o, double gap) => X < o.Right + gap && Right + gap > o.X && Y < o.Bottom + gap && Bottom + gap > o.Y;
        public Rect At(double x, double y) => this with { X = x, Y = y };
    }

    readonly Dictionary<Key, Rect> _places = [];
    public IReadOnlyDictionary<Key, Rect> Places => _places;

    /// <summary>
    /// The place of a window. "wish" = where it stands on the real desktop: two windows side by side stay side by side.
    /// When something else is there already, it gets the nearest free place around "near" (the window in front).
    /// </summary>
    public Rect Place(Key key, Rect wish, Rect near)
    {
        if (_places.TryGetValue(key, out var old))
        {
            if (Math.Abs(old.Width - wish.Width) < 2 && Math.Abs(old.Height - wish.Height) < 2) return old;
            var resized = new Rect(old.CenterX - wish.Width / 2, old.CenterY - wish.Height / 2, wish.Width, wish.Height); _places.Remove(key);
            if (Free(resized, Gap / 4)) return _places[key] = resized;                       // it grew or shrank: same middle, if there is room
            near = old; wish = resized;
        }
        else if (Free(wish, -2)) return _places[key] = wish;
        return _places[key] = Nearest(wish, near);
    }

    public void Move(Key key, Rect place) { if (_places.ContainsKey(key)) _places[key] = place; }
    public void KeepOnly(IEnumerable<Key> alive) { var set = alive.ToHashSet(); foreach (var k in _places.Keys.Where(k => !set.Contains(k)).ToList()) _places.Remove(k); }
    bool Free(Rect r, double gap) => _places.Values.All(o => !r.Near(o, gap));

    Rect Nearest(Rect size, Rect near)
    {
        double w = size.Width, h = size.Height;
        var candidates = _places.Values.Append(near).SelectMany(r => new[]
        {
            size.At(r.Right + Gap, r.Y), size.At(r.Right + Gap, r.CenterY - h / 2), size.At(r.X - w - Gap, r.Y), size.At(r.X - w - Gap, r.CenterY - h / 2),
            size.At(r.X, r.Bottom + Gap), size.At(r.CenterX - w / 2, r.Bottom + Gap), size.At(r.X, r.Y - h - Gap), size.At(r.CenterX - w / 2, r.Y - h - Gap)
        });
        // 16 and 9: a step to the side counts less than a step up or down, so the group grows in the shape of the screen
        var best = candidates.Where(c => Free(c, Gap * .99)).OrderBy(c => Math.Max(Math.Abs(c.CenterX - near.CenterX) / 16, Math.Abs(c.CenterY - near.CenterY) / 9)).ThenBy(c => c.Y).ThenByDescending(c => c.X).FirstOrDefault();
        return best.Width > 0 ? best : size.At(_places.Values.Max(r => r.Right) + Gap, near.Y);
    }
}
