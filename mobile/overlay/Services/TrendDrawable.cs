namespace WoundAI.Mobile.Services;

/// <summary>Minimal sparkline of measured wound area over time. No chart package needed.</summary>
public sealed class TrendDrawable(IReadOnlyList<double> values) : IDrawable
{
    public void Draw(ICanvas canvas, RectF r)
    {
        if (values.Count < 2) return;
        const float pad = 14;
        double min = values.Min(), max = values.Max();
        if (max - min < 1e-6) max = min + 1;

        PointF P(int i) => new(
            r.Left + pad + (r.Width - 2 * pad) * i / (values.Count - 1),
            r.Bottom - pad - (float)((values[i] - min) / (max - min)) * (r.Height - 2 * pad));

        canvas.StrokeColor = Colors.SteelBlue;
        canvas.StrokeSize = 3;
        for (int i = 0; i < values.Count - 1; i++) canvas.DrawLine(P(i), P(i + 1));
        canvas.FillColor = Colors.SteelBlue;
        for (int i = 0; i < values.Count; i++) canvas.FillCircle(P(i), 4);
    }
}
