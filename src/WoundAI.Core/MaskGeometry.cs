namespace WoundAI.Core;

/// <summary>Turns a segmentation mask into an outline polygon. Pure code, no image libraries.</summary>
public static class MaskGeometry
{
    public static int AreaPixels(bool[] mask) { int n = 0; foreach (var m in mask) if (m) n++; return n; }

    /// <summary>Keeps only the biggest 8-connected blob (drops speckle).</summary>
    public static bool[] LargestComponent(bool[] mask, int w, int h)
    {
        var label = new int[mask.Length];
        int best = 0, bestSize = 0, next = 0;
        var stack = new Stack<int>();
        for (int i = 0; i < mask.Length; i++)
        {
            if (!mask[i] || label[i] != 0) continue;
            next++; int size = 0;
            label[i] = next; stack.Push(i);
            while (stack.Count > 0)
            {
                int c = stack.Pop(); size++;
                int cx = c % w, cy = c / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (mask[ni] && label[ni] == 0) { label[ni] = next; stack.Push(ni); }
                    }
            }
            if (size > bestSize) { bestSize = size; best = next; }
        }
        var result = new bool[mask.Length];
        if (best > 0) for (int i = 0; i < mask.Length; i++) result[i] = label[i] == best;
        return result;
    }

    // Moore-neighbour directions, clockwise in image coordinates (y down): W, NW, N, NE, E, SE, S, SW
    private static readonly (int dx, int dy)[] D = { (-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1) };

    /// <summary>Boundary of the largest blob, as pixel-centre coordinates in order around the shape.</summary>
    public static List<(double X, double Y)> TraceOutline(bool[] mask, int w, int h)
    {
        var m = LargestComponent(mask, w, h);
        bool Fg(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && m[y * w + x];

        int start = Array.IndexOf(m, true);
        var outline = new List<(double, double)>();
        if (start < 0) return outline;

        int sx = start % w, sy = start / w;
        int px = sx, py = sy, back = 0;               // we entered from the west (background)
        outline.Add((px, py));

        int guard = 4 * w * h + 16;
        while (guard-- > 0)
        {
            bool moved = false;
            for (int i = 1; i <= 8; i++)
            {
                int d = (back + i) % 8;
                int nx = px + D[d].dx, ny = py + D[d].dy;
                if (!Fg(nx, ny)) continue;

                int prevDir = (d + 7) % 8;                // last background neighbour examined
                int bx = px + D[prevDir].dx, by = py + D[prevDir].dy;
                int rx = bx - nx, ry = by - ny;
                for (int k = 0; k < 8; k++) if (D[k].dx == rx && D[k].dy == ry) { back = k; break; }

                px = nx; py = ny; moved = true;
                break;
            }
            if (!moved) break;                            // single pixel
            if (px == sx && py == sy) break;              // closed the loop
            outline.Add((px, py));
        }
        return outline;
    }

    /// <summary>Douglas-Peucker simplification of a closed outline. Tolerance is in pixels.</summary>
    public static List<(double X, double Y)> Simplify(IReadOnlyList<(double X, double Y)> pts, double tolerance)
    {
        if (pts.Count <= 3) return pts.ToList();
        var open = pts.ToList();
        open.Add(pts[0]);                                  // close it so both ends are anchored
        var keep = new bool[open.Count];
        keep[0] = keep[^1] = true;

        var stack = new Stack<(int lo, int hi)>();
        stack.Push((0, open.Count - 1));
        while (stack.Count > 0)
        {
            var (lo, hi) = stack.Pop();
            double maxD = 0; int idx = -1;
            for (int i = lo + 1; i < hi; i++)
            {
                double d = PerpDistance(open[i], open[lo], open[hi]);
                if (d > maxD) { maxD = d; idx = i; }
            }
            if (idx >= 0 && maxD > tolerance)
            {
                keep[idx] = true;
                stack.Push((lo, idx));
                stack.Push((idx, hi));
            }
        }
        var result = new List<(double, double)>();
        for (int i = 0; i < open.Count - 1; i++) if (keep[i]) result.Add(open[i]);
        return result;
    }

    private static double PerpDistance((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double len2 = dx * dx + dy * dy;
        if (len2 < 1e-12) return Math.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
        return Math.Abs(dy * p.X - dx * p.Y + b.X * a.Y - b.Y * a.X) / Math.Sqrt(len2);
    }
}
