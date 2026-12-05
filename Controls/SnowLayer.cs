using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace SplureToolkit.Controls;

public sealed class SnowLayer : FrameworkElement
{
    private sealed class Flake
    {
        public double X, Y, R, Depth, Vy, SwayAmp, SwayFreq, Phase, Rot, Vr, Life, T;
        public Geometry Shape = null!;
        public Pen Pen = null!;
    }

    private static readonly Brush FlakeBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xEE, 0xF3, 0xF8)));

    private readonly List<Flake> _flakes = new();
    private readonly Random _rng = new();
    private readonly bool _reduce = !SystemParameters.ClientAreaAnimation;
    private bool _running;
    private TimeSpan _last;

    public double Density { get; set; } = 1;

    public SnowLayer()
    {
        IsHitTestVisible = false;
        Focusable = false;
        SizeChanged += (_, _) => Resize();
    }

    public bool Running
    {
        get => _running;
        set
        {
            if (value == _running) return;
            _running = value;
            if (value)
            {
                _last = TimeSpan.Zero;
                Resize();
                CompositionTarget.Rendering += OnRendering;
            }
            else
            {
                CompositionTarget.Rendering -= OnRendering;
            }
            InvalidateVisual();
        }
    }

    private int Target()
    {
        double w = ActualWidth, h = ActualHeight;
        var n = Math.Max(10, Math.Min(40, (int)Math.Round(w * h / 48000)));
        if (_reduce) n = (int)Math.Round(n * 0.6);
        return (int)Math.Round(n * Density);
    }

    private void Resize()
    {
        if (!_running || ActualWidth <= 0 || ActualHeight <= 0) return;
        var n = Target();
        while (_flakes.Count < n) _flakes.Add(Make(true));
        if (_flakes.Count > n) _flakes.RemoveRange(n, _flakes.Count - n);
    }

    private Flake Make(bool stagger)
    {
        double W = ActualWidth, H = ActualHeight;
        double rnd() => _rng.NextDouble();
        var depth = 0.5 + rnd() * 0.5;
        var f = new Flake
        {
            X = rnd() * W,
            Y = -10 + rnd() * H * 0.95,
            R = (5 + rnd() * 7) * depth,
            Depth = depth,
            Vy = (14 + rnd() * 14) * depth * (_reduce ? 0.6 : 1),
            SwayAmp = 8 + rnd() * 16,
            SwayFreq = 0.5 + rnd() * 0.6,
            Phase = rnd() * Math.PI * 2,
            Rot = rnd() * Math.PI,
            Vr = (rnd() < 0.5 ? -1 : 1) * (0.4 + rnd() * 0.8) * (_reduce ? 0.5 : 1),
            Life = 3.6 + rnd() * 0.8,
            T = stagger ? rnd() * 4 : 0,
        };
        f.Shape = BuildShape(f.R);
        f.Pen = Frozen(new Pen(FlakeBrush, Math.Max(1, f.R * 0.16))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        });
        return f;
    }

    private static Geometry BuildShape(double r)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            for (var k = 0; k < 6; k++)
            {
                var a = Math.PI / 3 * k;
                double cs = Math.Cos(a), sn = Math.Sin(a);
                Line(c, 0, 0, cs * r, sn * r);
                double bx = cs * r * 0.55, by = sn * r * 0.55, b = r * 0.3;
                Line(c, bx, by, bx + Math.Cos(a + 0.75) * b, by + Math.Sin(a + 0.75) * b);
                Line(c, bx, by, bx + Math.Cos(a - 0.75) * b, by + Math.Sin(a - 0.75) * b);
            }
        }
        g.Freeze();
        return g;
    }

    private static void Line(StreamGeometryContext c, double x1, double y1, double x2, double y2)
    {
        c.BeginFigure(new Point(x1, y1), false, false);
        c.LineTo(new Point(x2, y2), true, false);
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _last) return;
        var dt = _last == TimeSpan.Zero ? 0 : Math.Min(0.05, (now - _last).TotalSeconds);
        _last = now;

        var H = ActualHeight;
        for (var i = 0; i < _flakes.Count; i++)
        {
            var f = _flakes[i];
            f.T += dt;
            if (f.T > f.Life || f.Y > H + 20) { _flakes[i] = Make(false); continue; }
            f.Y += f.Vy * dt;
            f.X += Math.Sin(f.T * f.SwayFreq + f.Phase) * f.SwayAmp * dt;
            f.Rot += f.Vr * dt;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!_running) return;
        foreach (var f in _flakes)
        {

            var env = Math.Clamp(Math.Min(f.T / 0.5, (f.Life - f.T) / 1.2), 0, 1);
            if (env <= 0) continue;

            var m = Matrix.Identity;
            m.Rotate(f.Rot * 180 / Math.PI);
            m.Translate(f.X, f.Y);
            dc.PushTransform(new MatrixTransform(m));
            dc.PushOpacity((0.35 + 0.5 * f.Depth) * env);
            dc.DrawGeometry(null, f.Pen, f.Shape);
            dc.Pop();
            dc.Pop();
        }
    }

    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
