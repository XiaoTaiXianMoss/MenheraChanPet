using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Image = System.Windows.Controls.Image;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Path = System.Windows.Shapes.Path;
using TextBlock = System.Windows.Controls.TextBlock;

namespace MenheraChanPet;

public interface IPetController
{
    void OnDragStart();
    void OnDrag(double dx, double dy);
    void OnDragEnd();
    void OnTap();
    void OnDoubleTap();
    void OnContextMenu();
    void OnShakeDizzy();
}

/// <summary>
/// The floating pet window: idle bobbing, random blinking, squash-and-stretch pat
/// reaction with floating hearts, size adjustment, shake-to-dizzy state machine,
/// and tap / double-tap / right-click / drag gestures.
/// </summary>
public sealed class PetWindow : Window, IPetController
{
    private const double BaseSize = 220;
    private const double ReactionMs = 900;
    private const double DoubleTapMs = 320;
    private const double SingleTapDelayMs = 270;
    private const double DragSlop = 6;

    private const double ShakeMinDistance = 18;
    private const int ShakeThreshold = 4;
    private const long ShakeResetMs = 3000;
    private const double DizzyActiveMs = 4200;
    private const double DizzyRecoverMs = 2200;
    private const double DizzyTotalMs = DizzyActiveMs + DizzyRecoverMs;
    private const double DizzyCooldownMs = 1200;

    private readonly IPetController _controller;
    private readonly BitmapImage[] _sprites = new BitmapImage[Expressions.All.Count];
    private readonly BitmapImage[] _blinks = new BitmapImage[Expressions.All.Count];
    private readonly RotateTransform _rotate = new();
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _move = new();
    private readonly Image _sprite = new() { Stretch = Stretch.Uniform };
    private readonly Canvas _hearts = new() { IsHitTestVisible = false };
    private readonly List<HeartParticle> _particles = new();
    private readonly List<DizzyVisual> _dizzyVisuals = new();
    private readonly Random _random = new();
    private readonly DispatcherTimer _singleTapTimer;

    private readonly long _startTime = Environment.TickCount64;
    private long _nextBlinkAt;
    private long _blinkUntil;
    private long _reactionStart = -1;
    private long _dizzyStart = -1;
    private long _dizzyEndAt;
    private double _currentSize = BaseSize;
    private double Scale => _currentSize / BaseSize;
    private int _expressionIndex = Expressions.DefaultIndex;

    private bool _down;
    private bool _dragging;
    private double _downCursorX;
    private double _downCursorY;
    private double _lastCursorX;
    private double _travelInDir;
    private int _lastDir;
    private bool _hasReversal;
    private int _shakeCount;
    private long _lastShakeAt;
    private long _lastTapUp;

    public bool IsDizzy => _dizzyStart >= 0 && Environment.TickCount64 - _dizzyStart < DizzyTotalMs;

    public PetWindow(IPetController controller, double initialSize)
    {
        _controller = controller;
        SetSize(initialSize);
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;

        LoadSprites();

        var transform = new TransformGroup();
        transform.Children.Add(_rotate);
        transform.Children.Add(_scale);
        transform.Children.Add(_move);
        _sprite.RenderTransform = transform;
        _sprite.RenderTransformOrigin = new Point(0.5, 0.5);

        var root = new Grid { IsHitTestVisible = true };
        root.Children.Add(_sprite);
        root.Children.Add(_hearts);
        Content = root;

        _singleTapTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SingleTapDelayMs) };
        _singleTapTimer.Tick += (_, _) =>
        {
            _singleTapTimer.Stop();
            _lastTapUp = 0;
            _controller.OnTap();
        };

        SourceInitialized += (_, _) => NativeMethods.MakeOverlay(this, clickThrough: false);
        MouseLeftButtonDown += OnMouseDown;
        MouseRightButtonDown += OnRightButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseUp;
        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= OnRendering;
            _singleTapTimer.Stop();
            ClearDizzyVisuals();
        };

        _nextBlinkAt = _startTime + 2500;
        UpdateSprite();
    }

    public void SetSize(double size)
    {
        _currentSize = Math.Clamp(size, 120, 400);
        Width = _currentSize;
        Height = _currentSize;
        _sprite.Width = _currentSize;
        _sprite.Height = _currentSize;
    }

    private static BitmapImage LoadBitmap(string uri)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(uri, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private void LoadSprites()
    {
        for (int i = 0; i < Expressions.All.Count; i++)
        {
            var ex = Expressions.All[i];
            _sprites[i] = LoadBitmap(ex.SpriteUri);
            _blinks[i] = ex.BlinkUri == ex.SpriteUri ? _sprites[i] : LoadBitmap(ex.BlinkUri);
        }
    }

    public void SetExpression(int index)
    {
        int idx = Expressions.Clamp(index);
        if (idx == _expressionIndex) return;
        _expressionIndex = idx;
        UpdateSprite();
    }

    public void PlayReaction()
    {
        _reactionStart = Environment.TickCount64;
        SpawnHearts();
        UpdateSprite();
    }

    public bool IsReacting() =>
        _reactionStart >= 0 && Environment.TickCount64 - _reactionStart < ReactionMs;

    private const int DizzyExpressionIndex = 4; // sleepy: dazed, eyes closed

    private void UpdateSprite()
    {
        _sprite.Source = IsReacting()
            ? _sprites[Expressions.PatIndex]
            : _sprites[IsDizzy ? DizzyExpressionIndex : _expressionIndex];
    }

    // ------------------------------------------------------------------ animation

    private double DizzyIntensity(long now)
    {
        if (_dizzyStart < 0) return 0;
        double elapsed = now - _dizzyStart;
        if (elapsed >= DizzyTotalMs) return 0;
        if (elapsed <= DizzyActiveMs) return 1;
        double p = (elapsed - DizzyActiveMs) / DizzyRecoverMs;
        // smoothstep ease-out so the wobble fades away naturally
        return 1 - (p * p * (3 - 2 * p));
    }

    private long _lastFrameAt;

    private void OnRendering(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        if (_dragging)
        {
            // While dragging, the window position updates are the only work needed.
            _lastFrameAt = now;
            return;
        }
        bool reactionRunning = _reactionStart >= 0 && now - _reactionStart < ReactionMs;
        bool dizzyRunning = _dizzyStart >= 0 && now - _dizzyStart < DizzyTotalMs;
        double minFrameMs = (reactionRunning || dizzyRunning) ? 15.0 : 33.0;
        if (now - _lastFrameAt < minFrameMs) return;
        _lastFrameAt = now;
        bool reacting = _reactionStart >= 0;
        if (reacting && now - _reactionStart >= ReactionMs)
        {
            reacting = false;
            _reactionStart = -1;
        }

        double dizzy = DizzyIntensity(now);
        if (_dizzyStart >= 0 && dizzy == 0)
        {
            _dizzyStart = -1;
            ClearDizzyVisuals();
            UpdateSprite();
        }

        if (!reacting && now >= _nextBlinkAt)
        {
            _blinkUntil = now + 120;
            _nextBlinkAt = now + 2700 + _random.Next(2500);
        }
        int activeIndex = IsDizzy ? DizzyExpressionIndex : _expressionIndex;
        var desired = reacting
            ? _sprites[Expressions.PatIndex]
            : (now < _blinkUntil ? _blinks[activeIndex] : _sprites[activeIndex]);
        if (!ReferenceEquals(_sprite.Source, desired)) _sprite.Source = desired;

        double t = (now - _startTime) / 1000.0;
        double bob = Math.Sin(t * (2 * Math.PI / 3.6)) * 3.2 * Scale;
        double sway = Math.Sin(t * (2 * Math.PI / 5.4)) * 1.3;
        double scaleX = 1, scaleY = 1, jump = 0, dizzyX = 0, dizzyY = 0, dizzyAngle = 0;

        if (reacting)
        {
            double p = Math.Clamp((now - _reactionStart) / ReactionMs, 0, 1);
            jump = -Math.Sin(p * Math.PI) * 16 * Scale;
            double wave = Math.Sin(p * (2 * Math.PI * 2)) * (1 - p * 0.45);
            scaleX = 1 - 0.065 * wave;
            scaleY = 1 + 0.09 * wave;
        }

        if (dizzy > 0)
        {
            double dt = (now - _dizzyStart) / 1000.0;
            dizzyAngle = (Math.Sin(dt * 13.0) * 20 + Math.Sin(dt * 5.5) * 12) * dizzy;
            dizzyX = Math.Sin(dt * 21.0) * 8 * Scale * dizzy;
            dizzyY = Math.Cos(dt * 17.0) * 4 * Scale * dizzy;
            UpdateDizzyVisuals(now, dt, dizzy);
        }

        double shakeFeedback = 0;
        if (_shakeCount > 0 && now - _lastShakeAt < 1500)
            shakeFeedback = Math.Sin(t * 16.0) * _shakeCount * 2.0;
        _rotate.Angle = sway * (activeIndex == 2 ? 1.7 : 1) + dizzyAngle + shakeFeedback;
        _scale.ScaleX = scaleX;
        _scale.ScaleY = scaleY;
        _move.X = dizzyX;
        _move.Y = bob + jump + dizzyY;

        UpdateHearts(now);
    }

    private void SpawnDizzyVisuals()
    {
        ClearDizzyVisuals();
        string[] symbols = { "✦", "✧", "✦", "✧" };
        for (int i = 0; i < symbols.Length; i++)
        {
            var star = new TextBlock
            {
                Text = symbols[i],
                Foreground = new SolidColorBrush(i % 2 == 0
                    ? Color.FromRgb(0xFF, 0xC8, 0x4A)
                    : Color.FromRgb(0xFF, 0x8F, 0xA8)),
                FontSize = Math.Max(11, _currentSize * 0.11),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            _hearts.Children.Add(star);
            _dizzyVisuals.Add(new DizzyVisual { Element = star, Phase = i * Math.PI * 0.5, IsSpiral = false });
        }
        var spiral = new TextBlock
        {
            Text = "◎",
            Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x9E, 0x6B)),
            FontSize = Math.Max(16, _currentSize * 0.16),
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        _hearts.Children.Add(spiral);
        _dizzyVisuals.Add(new DizzyVisual { Element = spiral, Phase = 0, IsSpiral = true });
    }

    private void UpdateDizzyVisuals(long now, double dt, double intensity)
    {
        if (_dizzyVisuals.Count == 0) SpawnDizzyVisuals();
        double cx = _currentSize * 0.5;
        double cy = _currentSize * 0.20;
        double radius = _currentSize * 0.24;
        foreach (var v in _dizzyVisuals)
        {
            if (v.IsSpiral)
            {
                Canvas.SetLeft(v.Element, cx - _currentSize * 0.08);
                Canvas.SetTop(v.Element, _currentSize * 0.04);
                v.Element.RenderTransform = new RotateTransform(dt * 150);
                v.Element.RenderTransformOrigin = new Point(0.5, 0.5);
            }
            else
            {
                double ang = dt * 5.2 + v.Phase;
                Canvas.SetLeft(v.Element, cx + Math.Cos(ang) * radius - _currentSize * 0.055);
                Canvas.SetTop(v.Element, cy + Math.Sin(ang) * radius * 0.45 - _currentSize * 0.055);
                v.Element.RenderTransform = new RotateTransform(dt * 220 + v.Phase * 60);
                v.Element.RenderTransformOrigin = new Point(0.5, 0.5);
            }
            v.Element.Opacity = intensity;
        }
    }

    private void ClearDizzyVisuals()
    {
        foreach (var v in _dizzyVisuals) _hearts.Children.Remove(v.Element);
        _dizzyVisuals.Clear();
    }

    private void SpawnHearts()
    {
        Color[] colors =
        {
            Color.FromRgb(0xFF, 0x6F, 0x91),
            Color.FromRgb(0xFF, 0x98, 0xB0),
            Color.FromRgb(0xFF, 0xB8, 0x6B),
            Color.FromRgb(0xFF, 0x7B, 0xA0),
        };
        long now = Environment.TickCount64;
        for (int i = 0; i < 6; i++)
        {
            var p = new HeartParticle
            {
                StartX = _currentSize * (0.34 + _random.NextDouble() * 0.32),
                StartY = _currentSize * (0.46 + _random.NextDouble() * 0.16),
                Vx = ((_random.NextDouble() * 2 - 1) * 34 + (i - 2.5) * 2) * Scale,
                Vy = -(54 + _random.NextDouble() * 38) * Scale,
                Size = (9 + _random.NextDouble() * 6.5) * Scale,
                StartAt = now + (long)(_random.NextDouble() * 90),
                Rotation = (float)(_random.NextDouble() * 40 - 20),
                Spin = (float)(_random.NextDouble() * 70 - 35),
                LifeSec = 1.05 + _random.NextDouble() * 0.3,
                Phase = _random.NextDouble() * 6.28,
            };
            var path = new Path
            {
                Data = HeartGeometry,
                Fill = new SolidColorBrush(colors[i % colors.Length]),
                RenderTransformOrigin = new Point(0, 0),
                IsHitTestVisible = false,
            };
            var group = new TransformGroup();
            p.Rotate = new RotateTransform();
            p.Zoom = new ScaleTransform();
            group.Children.Add(p.Rotate);
            group.Children.Add(p.Zoom);
            path.RenderTransform = group;
            p.Visual = path;
            _particles.Add(p);
            _hearts.Children.Add(path);
        }
        while (_particles.Count > 40)
        {
            var old = _particles[0];
            _particles.RemoveAt(0);
            _hearts.Children.Remove(old.Visual);
        }
    }

    private static readonly Geometry HeartGeometry = StreamGeometry.Parse(
        "M 0,0.45 C -0.90,0.05 -1.0,-0.65 -0.35,-0.80 " +
        "C -0.10,-0.86 0,-0.60 0,-0.50 " +
        "C 0,-0.60 0.10,-0.86 0.35,-0.80 " +
        "C 1.0,-0.65 0.90,0.05 0,0.45 Z");

    private void UpdateHearts(long now)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            double age = (now - p.StartAt) / 1000.0;
            if (age >= p.LifeSec)
            {
                _hearts.Children.Remove(p.Visual);
                _particles.RemoveAt(i);
                continue;
            }
            if (age < 0) continue;
            double progress = Math.Clamp(age / p.LifeSec, 0, 1);
            double appear = Math.Clamp(age / 0.14, 0, 1);
            double fade = Math.Clamp((1 - progress) / 0.38, 0, 1);
            double alpha = Math.Min(appear, fade);
            if (alpha <= 0.01) continue;

            Canvas.SetLeft(p.Visual, p.StartX + p.Vx * age + Math.Sin(age * 5.2 + p.Phase) * 6 * Scale);
            Canvas.SetTop(p.Visual, p.StartY + p.Vy * age + 48 * Scale * age * age);
            p.Rotate.Angle = p.Rotation + p.Spin * age;
            double s = p.Size * (0.55 + 0.45 * appear);
            p.Zoom.ScaleX = s;
            p.Zoom.ScaleY = s;
            p.Visual.Opacity = alpha;
        }
    }

    // ------------------------------------------------------------------ gestures

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _down = true;
        _dragging = false;
        var cursor = NativeMethods.CursorLogicalPoint(this);
        _downCursorX = cursor.X;
        _downCursorY = cursor.Y;
        _lastCursorX = cursor.X;
        _lastDir = 0;
        _hasReversal = false;
        _travelInDir = 0;
        _shakeCount = 0;
        _lastShakeAt = 0;
        CaptureMouse();
        _controller.OnDragStart();
        e.Handled = true;
    }

    private void OnRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _singleTapTimer.Stop();
        _lastTapUp = 0;
        _controller.OnContextMenu();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var cursor = NativeMethods.CursorLogicalPoint(this);
        TrackShake(cursor.X);
        if (!_down) return;
        double dx = cursor.X - _downCursorX;
        double dy = cursor.Y - _downCursorY;
        if (!_dragging && Math.Sqrt(dx * dx + dy * dy) > DragSlop)
        {
            _dragging = true;
            _singleTapTimer.Stop();
            _lastTapUp = 0;
        }
        if (_dragging) _controller.OnDrag(dx, dy);
    }

    private void TrackShake(double cursorX)
    {
        long now = Environment.TickCount64;
        if (_lastShakeAt == 0 || now - _lastShakeAt > ShakeResetMs)
        {
            _shakeCount = 0;
            _travelInDir = 0;
            _lastDir = 0;
            _hasReversal = false;
            _lastCursorX = cursorX;
            _lastShakeAt = now;
            return;
        }
        double delta = cursorX - _lastCursorX;
        _lastCursorX = cursorX;
        if (Math.Abs(delta) < 1.0) return;
        int dir = delta > 0 ? 1 : -1;
        if (dir != _lastDir)
        {
            _hasReversal = _lastDir != 0;
            _lastDir = dir;
            _travelInDir = Math.Abs(delta);
            return;
        }
        if (!_hasReversal) return;
        _travelInDir += Math.Abs(delta);
        if (_travelInDir < ShakeMinDistance) return;

        _travelInDir = 0;
        _hasReversal = false;
        _shakeCount++;
        _lastShakeAt = now;
        if (_shakeCount >= ShakeThreshold && now >= _dizzyEndAt + DizzyCooldownMs)
        {
            _shakeCount = 0;
            _dizzyStart = now;
            _dizzyEndAt = now + (long)DizzyTotalMs;
            SpawnDizzyVisuals();
            UpdateSprite();
            _controller.OnShakeDizzy();
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_down) return;
        _down = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (_dragging)
        {
            _dragging = false;
            _controller.OnDragEnd();
        }
        else
        {
            long now = Environment.TickCount64;
            if (_singleTapTimer.IsEnabled && now - _lastTapUp <= DoubleTapMs)
            {
                _singleTapTimer.Stop();
                _lastTapUp = 0;
                _controller.OnDoubleTap();
            }
            else
            {
                _singleTapTimer.Stop();
                _lastTapUp = now;
                _singleTapTimer.Start();
            }
        }
        e.Handled = true;
    }

    // ------------------------------------------------------------------ IPetController (unused on self)

    void IPetController.OnDragStart() { }
    void IPetController.OnDrag(double dx, double dy) { }
    void IPetController.OnDragEnd() { }
    void IPetController.OnTap() { }
    void IPetController.OnDoubleTap() { }
    void IPetController.OnContextMenu() { }
    void IPetController.OnShakeDizzy() { }

    private sealed class HeartParticle
    {
        public double StartX, StartY, Vx, Vy, Size, Rotation, Spin, LifeSec, Phase;
        public long StartAt;
        public RotateTransform Rotate = null!;
        public ScaleTransform Zoom = null!;
        public Path Visual = null!;
    }

    private sealed class DizzyVisual
    {
        public TextBlock Element = null!;
        public double Phase;
        public bool IsSpiral;
    }
}
