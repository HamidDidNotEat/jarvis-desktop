namespace JarvisDesktop.Canvas;

/// <summary>
/// The camera over the space: X, Y = the point in the middle of the screen, Zoom 1 = real size.
/// All movements start from where the camera is now and keep its speed, so each one can be redirected at any moment.
/// </summary>
public sealed class Camera(double width, double height)
{
    public const double MinZoom = 0.08;
    enum Mode { Still, Flight, Wheel, Glide }
    /// <summary>A critically damped spring, solved exactly: fast start, soft stop, never beyond the target.</summary>
    struct Spring
    {
        public double At, Speed, Target;
        public void Step(double dt, double response) { double w = 2 * Math.PI / response, e = Math.Exp(-w * dt), d = At - Target, c = Speed + w * d; At = Target + (d + c * dt) * e; Speed = (Speed - w * c * dt) * e; }
        public void Jump(double to) { At = Target = to; Speed = 0; }
    }

    Mode _mode; Spring _x, _y, _z;                      // _z is the logarithm of the zoom, so that zooming feels even
    double _response = .3, _close = .1, _anchorX, _anchorY, _pointX, _pointY;
    public double Width => width; public double Height => height;
    public double X => _x.At; public double Y => _y.At; public double Zoom => Math.Exp(_z.At);
    public double TargetX => _x.Target; public double TargetY => _y.Target; public double TargetZoom => Math.Exp(_z.Target);
    public (double X, double Y) Speed => (_x.Speed, _y.Speed);
    public bool Moving => _mode != Mode.Still;

    public (double X, double Y) ToScreen(double x, double y) => ((x - X) * Zoom + width / 2, (y - Y) * Zoom + height / 2);
    public (double X, double Y) ToCanvas(double x, double y) => (X + (x - width / 2) / Zoom, Y + (y - height / 2) / Zoom);

    public void Jump(double x, double y, double zoom) { _x.Jump(x); _y.Jump(y); _z.Jump(Math.Log(zoom)); _mode = Mode.Still; }
    /// <summary>"close" = how near (in pixels) counts as arrived.</summary>
    public void FlyTo(double x, double y, double zoom, double response, double close = .1) { _close = close; if (response <= 0) { Jump(x, y, zoom); return; } _x.Target = x; _y.Target = y; _z.Target = Math.Log(Math.Clamp(zoom, MinZoom, 1)); _response = response; _mode = Mode.Flight; }
    /// <summary>A short push that comes back by itself: there is nothing in that direction.</summary>
    public void Nudge(double dx, double dy, double response) { FlyTo(X, Y, Zoom, response); double k = 2 * Math.PI / response * Math.E; _x.Speed += dx * k; _y.Speed += dy * k; }

    /// <summary>The wheel: the point under the pointer stays exactly under the pointer.</summary>
    public void Wheel(double screenX, double screenY, double factor, double response)
    {
        double from = _mode == Mode.Wheel ? _z.Target : _z.At; (_anchorX, _anchorY) = ToCanvas(screenX, screenY); (_pointX, _pointY) = (screenX - width / 2, screenY - height / 2);
        _x.Speed = _y.Speed = 0; _z.Target = Math.Log(Math.Clamp(Math.Exp(from) * factor, MinZoom, 1)); _response = response; _mode = Mode.Wheel; if (response <= 0) { _z.Jump(_z.Target); Follow(); _mode = Mode.Still; }
    }
    void Follow() { _x.Jump(_anchorX - _pointX / Zoom); _y.Jump(_anchorY - _pointY / Zoom); }

    public void Hold() { _x.Jump(X); _y.Jump(Y); _z.Jump(_z.At); _mode = Mode.Still; }
    public void Drag(double dx, double dy) { _x.Jump(X - dx / Zoom); _y.Jump(Y - dy / Zoom); }
    /// <summary>Let go: glide on with this speed (screen pixels per second) and slow down softly.</summary>
    public void Release(double vx, double vy) { if (Math.Abs(vx) + Math.Abs(vy) < 40) return; _x.Speed = -vx / Zoom; _y.Speed = -vy / Zoom; _mode = Mode.Glide; }

    public void Step(double dt)
    {
        switch (_mode)
        {
            case Mode.Flight: _x.Step(dt, _response); _y.Step(dt, _response); _z.Step(dt, _response); if (Near(_x, _close) && Near(_y, _close) && Near(_z, _close * .002)) Jump(_x.Target, _y.Target, Math.Exp(_z.Target)); break;
            case Mode.Wheel: _z.Step(dt, _response); if (Near(_z, .0002)) { _z.Jump(_z.Target); _mode = Mode.Still; } Follow(); break;
            case Mode.Glide:
                const double tau = .325; double e = Math.Exp(-dt / tau); _x.At += _x.Speed * tau * (1 - e); _y.At += _y.Speed * tau * (1 - e); _x.Speed *= e; _y.Speed *= e; _x.Target = _x.At; _y.Target = _y.At;
                if (Math.Abs(_x.Speed) + Math.Abs(_y.Speed) < 6 / Zoom) Hold(); break;
        }
    }
    static bool Near(Spring s, double d) => Math.Abs(s.At - s.Target) < d && Math.Abs(s.Speed) < d * 60;
}
