using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 등장 연출(SkinReveal)이 쓰는 고양이 모양 정보. 멈춰 선 자세(프레임 1) 기준이다.
/// 바깥 테두리를 각도(화면 기준, 0=오른쪽, 90=아래)마다 한 점씩, 무게중심, 눈 두 개의 위치.
/// FrameSprite처럼 다섯 프레임의 불투명 영역 합집합으로 잘라 0~1 좌표로 둔다(그 상자에 그대로 곱하면 화면 좌표).
/// </summary>
internal static class CatOutline
{
    /// <summary>이 정보가 맞는 자세(RunnerPose.GaitPhase). 0.3이면 프레임 1.</summary>
    public const double Phase = 0.3;
    private const int Frame = 1;
    public static readonly Point Centroid;
    public static readonly Point[] Edge = new Point[360];
    /// <summary>눈 구멍 가운데(0~1 좌표). 앱 FrameSprite.FindEyes와 같은 규칙: 테두리에 안 닿는 작은 투명 구멍, 오른쪽(머리) 쪽.</summary>
    public static readonly Point[] Eyes;

    static CatOutline()
    {
        var asm = typeof(SpriteRegistry).Assembly;
        var frames = new List<(byte[] A, int W, int H)>();
        for (int i = 0; i < 5; i++)
        {
            using var s = asm.GetManifestResourceStream($"RunCat.cat_running_{i}.png")!;
            using var bmp = new Bitmap(s);
            int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
            var buf = new byte[w * h * 4];
            var handle = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try { bmp.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buf.Length, w * 4); }
            finally { handle.Free(); }
            var a = new byte[w * h];
            for (int k = 0; k < a.Length; k++) a[k] = buf[k * 4 + 3];
            frames.Add((a, w, h));
        }
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        foreach (var f in frames)
            for (int y = 0; y < f.H; y++)
            for (int x = 0; x < f.W; x++)
            {
                if (f.A[y * f.W + x] <= 8) continue;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
        double cw = maxX - minX + 1, ch = maxY - minY + 1;
        var (A, W, H) = frames[Frame];
        bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && A[y * W + x] >= 128;

        double sx = 0, sy = 0;
        int n = 0;
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
            if (In(x, y)) { sx += x; sy += y; n++; }
        double cx = sx / n, cy = sy / n;
        Centroid = new Point((cx + 0.5 - minX) / cw, (cy + 0.5 - minY) / ch);

        var best = new double[360];
        Array.Fill(best, -1);
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            if (!In(x, y) || (In(x - 1, y) && In(x + 1, y) && In(x, y - 1) && In(x, y + 1))) continue;
            double dx = x - cx, dy = y - cy;
            int bin = ((int)Math.Round(Math.Atan2(dy, dx) * 180 / Math.PI) % 360 + 360) % 360;
            double r = dx * dx + dy * dy;
            if (r <= best[bin]) continue;
            best[bin] = r;
            Edge[bin] = new Point((x + 0.5 - minX) / cw, (y + 0.5 - minY) / ch);
        }
        // 빈 각도는 가까운 각도의 점으로 메운다.
        var filled = (Point[])Edge.Clone();
        for (int i = 0; i < 360; i++)
        {
            if (best[i] >= 0) continue;
            for (int d = 1; d < 180; d++)
            {
                int a = (i + d) % 360, b = (i - d + 360) % 360;
                if (best[a] >= 0) { filled[i] = Edge[a]; break; }
                if (best[b] >= 0) { filled[i] = Edge[b]; break; }
            }
        }
        Array.Copy(filled, Edge, 360);

        // 눈: 잘라 낸 영역 안의 투명(알파 128 미만) 덩어리 중 테두리에 닿지 않고, 면적이 1% 이하이고, 가운데가 55%보다 오른쪽인 것.
        var seen = new bool[W * H];
        var eyes = new List<(Point P, int Area)>();
        for (int y0 = minY; y0 <= maxY; y0++)
        for (int x0 = minX; x0 <= maxX; x0++)
        {
            if (In(x0, y0) || seen[y0 * W + x0]) continue;
            var stack = new Stack<(int, int)>();
            stack.Push((x0, y0));
            seen[y0 * W + x0] = true;
            bool border = false;
            double ex = 0, ey = 0;
            int area = 0;
            while (stack.Count > 0)
            {
                var (x, y) = stack.Pop();
                area++; ex += x; ey += y;
                if (x == minX || x == maxX || y == minY || y == maxY) border = true;
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (nx < minX || nx > maxX || ny < minY || ny > maxY || In(nx, ny) || seen[ny * W + nx]) continue;
                    seen[ny * W + nx] = true;
                    stack.Push((nx, ny));
                }
            }
            if (border || area > cw * ch * 0.01) continue;
            double px = (ex / area + 0.5 - minX) / cw, py = (ey / area + 0.5 - minY) / ch;
            if (px >= 0.55) eyes.Add((new Point(px, py), area));
        }
        // 귀 안쪽의 작은 틈도 같은 규칙에 걸린다(앱은 그것도 희게 칠한다). 진짜 눈은 그보다 커서 큰 두 개만 쓴다.
        Eyes = eyes.OrderByDescending(e => e.Area).Take(2).Select(e => e.P).ToArray();
    }
}
