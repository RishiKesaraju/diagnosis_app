using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.Views;

/// <summary>Step 1: tap two opposite edges of the coin. Step 2: tap around the wound outline. All points are stored in IMAGE pixels.</summary>
public partial class MeasurePage : ContentPage
{
    private static readonly Dictionary<string, double> Refs = new()
    {
        ["US quarter (24.26 mm)"] = 24.26, ["US penny (19.05 mm)"] = 19.05, ["US nickel (21.21 mm)"] = 21.21,
        ["US dime (17.91 mm)"] = 17.91, ["Euro €1 (23.25 mm)"] = 23.25, ["Credit card width (85.6 mm)"] = 85.6,
    };

    private readonly ApiClient _api;
    private readonly NavState _nav;
    private readonly List<PointF> _ref = new(), _poly = new();
    private readonly MeasureDrawable _drawable = new();
    private int _step;   // 0 = reference, 1 = wound outline

    public MeasurePage(ApiClient api, NavState nav)
    {
        InitializeComponent();
        _api = api; _nav = nav;
        RefPicker.ItemsSource = Refs.Keys.ToList();
        RefPicker.SelectedIndex = 0;
        Overlay.Drawable = _drawable;
        Overlay.StartInteraction += OnTap;
        Overlay.SizeChanged += (_, _) => Redraw();
        UpdateUi();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _ref.Clear(); _poly.Clear(); _step = 0; UpdateUi(); Redraw();
        if (_nav.Entry is null) return;
        var bytes = await _api.GetEntryImageAsync(_nav.Entry.Id);
        if (bytes is not null) Photo.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    // ---- coordinate mapping between the AspectFit view and image pixels ----
    private (double s, double ox, double oy) Fit()
    {
        var e = _nav.Entry!;
        double s = Math.Min(Overlay.Width / e.Width, Overlay.Height / e.Height);
        return (s, (Overlay.Width - e.Width * s) / 2, (Overlay.Height - e.Height * s) / 2);
    }
    private PointF ToImage(PointF v) { var (s, ox, oy) = Fit(); return new((float)((v.X - ox) / s), (float)((v.Y - oy) / s)); }
    private PointF ToView(PointF p) { var (s, ox, oy) = Fit(); return new((float)(p.X * s + ox), (float)(p.Y * s + oy)); }

    private void OnTap(object? sender, TouchEventArgs e)
    {
        if (_nav.Entry is null || e.Touches.Length == 0 || Overlay.Width <= 0) return;
        var p = ToImage(e.Touches[0]);
        if (p.X < 0 || p.Y < 0 || p.X > _nav.Entry.Width || p.Y > _nav.Entry.Height) return;   // tapped the letterbox

        if (_step == 0) { if (_ref.Count < 2) _ref.Add(p); }
        else _poly.Add(p);
        UpdateUi(); Redraw();
    }

    private void OnUndo(object? s, EventArgs e)
    {
        var list = _step == 0 ? _ref : _poly;
        if (list.Count > 0) list.RemoveAt(list.Count - 1);
        UpdateUi(); Redraw();
    }

    private void OnNext(object? s, EventArgs e)
    {
        if (_step == 0 && _ref.Count == 2) { _step = 1; UpdateUi(); }
    }

    private async void OnFinish(object? s, EventArgs e)
    {
        if (_ref.Count < 2 || _poly.Count < 3 || _nav.Entry is null) return;
        var refPx = Math.Sqrt(Math.Pow(_ref[0].X - _ref[1].X, 2) + Math.Pow(_ref[0].Y - _ref[1].Y, 2));
        var mm = Refs[(string)RefPicker.SelectedItem];
        try
        {
            FinishBtn.IsEnabled = false;
            _nav.Entry = await _api.MeasureAsync(_nav.Entry.Id, mm, refPx, _poly.Select(p => new[] { (double)p.X, (double)p.Y }).ToList());
            await Shell.Current.GoToAsync("..");
        }
        catch (ApiException ex) { ErrorLabel.Text = ex.Message; ErrorLabel.IsVisible = true; FinishBtn.IsEnabled = true; }
    }

    private async void OnAuto(object? s, EventArgs e)
    {
        if (_nav.Entry is null) return;
        AutoBtn.IsEnabled = false;
        InfoLabel.IsVisible = false;
        try
        {
            var r = await _api.AutoOutlineAsync(_nav.Entry.Id);
            InfoLabel.Text = r.Message ?? "";
            InfoLabel.IsVisible = !string.IsNullOrEmpty(InfoLabel.Text);
            if (r.Available && r.Polygon.Count >= 3)
            {
                _poly.Clear();
                _poly.AddRange(r.Polygon.Select(p => new PointF((float)p[0], (float)p[1])));
                UpdateUi(); Redraw();
            }
        }
        catch (ApiException ex) { ErrorLabel.Text = ex.Message; ErrorLabel.IsVisible = true; }
        finally { AutoBtn.IsEnabled = true; }
    }

    private void UpdateUi()
    {
        AutoBtn.IsVisible = _step == 1;
        Instruction.Text = _step == 0
            ? $"1/2  Tap opposite edges of the coin ({_ref.Count}/2)"
            : $"2/2  Tap around the wound edge, then Finish ({_poly.Count} points)";
        NextBtn.IsVisible = _step == 0;
        NextBtn.IsEnabled = _ref.Count == 2;
        FinishBtn.IsVisible = _step == 1;
        FinishBtn.IsEnabled = _step == 1 && _poly.Count >= 3;
        ErrorLabel.IsVisible = false;
    }

    private void Redraw()
    {
        if (_nav.Entry is null || Overlay.Width <= 0) return;
        _drawable.RefPoints = _ref.Select(ToView).ToList();
        _drawable.PolyPoints = _poly.Select(ToView).ToList();
        Overlay.Invalidate();
    }

    private sealed class MeasureDrawable : IDrawable
    {
        public List<PointF> RefPoints { get; set; } = new();
        public List<PointF> PolyPoints { get; set; } = new();

        public void Draw(ICanvas c, RectF r)
        {
            c.StrokeSize = 3;
            c.StrokeColor = Colors.Orange; c.FillColor = Colors.Orange;
            if (RefPoints.Count == 2) c.DrawLine(RefPoints[0], RefPoints[1]);
            foreach (var p in RefPoints) c.FillCircle(p, 6);

            c.StrokeColor = Colors.Red; c.FillColor = Colors.Red;
            for (int i = 0; i < PolyPoints.Count - 1; i++) c.DrawLine(PolyPoints[i], PolyPoints[i + 1]);
            if (PolyPoints.Count >= 3) c.DrawLine(PolyPoints[^1], PolyPoints[0]);
            foreach (var p in PolyPoints) c.FillCircle(p, 5);
        }
    }
}
