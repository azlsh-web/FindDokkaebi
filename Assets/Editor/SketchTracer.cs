using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// SketchTracer : 결과 그림(png)을 사람이 따라 그린 것 같은 "선 목록"으로 바꿔요 (에디터 전용, 플레이 영상 녹화용)
// ─────────────────────────────────────────────────────────────
// 1) 그림을 256칸으로 줄여요.
// 2) 진한 윤곽선 + 색이 바뀌는 경계(무늬)를 뽑아 가늘게(한 칸 굵기) 만든 뒤, 이어진 칸을 따라 선으로 바꿔요.
// 3) 물감 챕터(3챕터부터)는 색 덩어리마다 팔레트로 만들 수 있는 가장 가까운 색을 골라
//    굵은 붓으로 지그재그로 칠해요 (아주 연한 색 · 흰색은 종이 그대로 둬요).
// 4) HumanMotion 이 선 하나를 "프레임마다 손이 지나간 점들"로 바꿔요 : 손떨림 · 속도 변화 · 덜 닫힌 끝.
// 좌표 : 쪽지 정사각형 512 기준, 왼쪽 아래가 (0,0) (MvpPlayRecorder 의 ToScreen 과 같아요)
// 미리 보기 : 메뉴 [Tools → 찾아라도깨비 → 녹화 그림 미리 보기] → Temp/TracePreview/*.png (왼쪽 원래 그림, 오른쪽 따라 그린 그림)

/// <summary>붓 색 하나 : 누를 팔레트 단추 순서와 그 결과 색</summary>
class SketchPaint
{
    public string[] taps;           // 예) { "Color_빨강", "Color_빨강", "Color_노랑" }, 검정 단추는 { "Color_검정" }
    public Color32 color;
    public bool IsStartBlack;        // 처음 붓 색(검정) 그대로
    public string Key => string.Join("+", taps);
}

class SketchStroke
{
    public List<Vector2> pts = new List<Vector2>();
    public bool fill;               // 굵은 붓 칠하기
    public bool closed;
    public SketchPaint paint;
    public float Length { get { float l = 0; for (int i = 1; i < pts.Count; i++) l += Vector2.Distance(pts[i - 1], pts[i]); return l; } }
}

static class SketchTracer
{
    const int G = 256;                  // 줄인 칸 수
    const float ToBoard = 512f / G;     // 칸 → 쪽지 좌표
    public const int LineSize = 1;      // 선 : 보통 굵기 (Size_1, 반지름 6)
    public const int FillSize = 2;      // 칠하기 : 굵은 붓 (Size_2, 반지름 11)
    public const int MaxStrokes = 18;   // 다시 그릴 때 되돌리기로 다 지울 수 있게 (되돌리기 20번까지)

    static readonly string[] PaintNames = { "Color_빨강", "Color_노랑", "Color_파랑" };

    // ───────────── 바깥에서 부르는 함수 ─────────────

    /// <summary>그림 → 선 목록 (그리는 순서대로). 선 먼저 검정으로, 그다음 색 칠하기</summary>
    public static List<SketchStroke> Trace(Sprite sprite, ColorMode mode, int seed)
    {
        var rng = new System.Random(seed);
        Color32[] g = LoadGrid(sprite);
        bool[] ink = new bool[G * G], paper = new bool[G * G];
        for (int i = 0; i < g.Length; i++) { ink[i] = IsInk(g[i]); paper[i] = IsPaper(g[i]); }

        // 선 : 윤곽 + (검정 펜 챕터는) 색 경계 무늬까지
        bool[] line = (bool[])ink.Clone();
        bool colorEdges = mode == ColorMode.BlackOnly;
        if (colorEdges)
            for (int y = 0; y < G - 1; y++)
                for (int x = 0; x < G - 1; x++)
                {
                    int i = y * G + x;
                    if (ink[i]) continue;
                    if (Edge(g, ink, i, i + 1) || Edge(g, ink, i, i + G)) line[i] = true;
                }
        Thin(line);
        var lines = Chain(ToPolylines(line));
        lines.RemoveAll(s => s.Length < 14f);
        var paintStart = StartBlack(mode);
        foreach (var s in lines) s.paint = paintStart;

        // 칠하기
        var fills = new List<SketchStroke>();
        if (mode != ColorMode.BlackOnly) fills = Fills(g, ink, paper, mode);

        // 너무 많으면 짧은 것부터 버려요 (되돌리기로 지울 수 있는 수 · 5~10초)
        int maxFills = Mathf.Min(fills.Count, 8);
        fills.Sort((a, b) => b.Length.CompareTo(a.Length));
        if (fills.Count > maxFills) fills.RemoveRange(maxFills, fills.Count - maxFills);
        int maxLines = MaxStrokes - fills.Count;
        lines.Sort((a, b) => b.Length.CompareTo(a.Length));
        if (lines.Count > maxLines) lines.RemoveRange(maxLines, lines.Count - maxLines);

        var result = OrderNearest(lines, rng);
        // 색은 같은 색끼리 모아서 (물감을 한 번만 섞게)
        var byColor = new Dictionary<string, List<SketchStroke>>();
        var colorOrder = new List<string>();
        foreach (var f in fills)
        {
            if (!byColor.TryGetValue(f.paint.Key, out var list)) { byColor[f.paint.Key] = list = new List<SketchStroke>(); colorOrder.Add(f.paint.Key); }
            list.Add(f);
        }
        foreach (string k in colorOrder) result.AddRange(OrderNearest(byColor[k], rng));
        return result;
    }

    /// <summary>처음 붓 색 (검정). 자유 혼합 챕터는 검정 물감이 없어서 처음 붓 그대로 써요</summary>
    public static SketchPaint StartBlack(ColorMode mode) => new SketchPaint
    {
        taps = mode == ColorMode.MixFree ? new[] { PaintNames[0], PaintNames[1], PaintNames[2] } : new[] { "Color_검정" },
        color = ToolBar.Palette[0],
        IsStartBlack = true,
    };

    // ───────────── 그림 읽기 ─────────────

    static readonly Dictionary<string, Color32[]> cache = new Dictionary<string, Color32[]>();

    static Color32[] LoadGrid(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        if (cache.TryGetValue(path, out var hit)) return hit;
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        Color32[] src = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        Object.DestroyImmediate(tex);
        var grid = new Color32[G * G];
        for (int gy = 0; gy < G; gy++)
            for (int gx = 0; gx < G; gx++)
            {
                int x0 = gx * w / G, x1 = Mathf.Max(x0 + 1, (gx + 1) * w / G);
                int y0 = gy * h / G, y1 = Mathf.Max(y0 + 1, (gy + 1) * h / G);
                float r = 0, gg = 0, b = 0; int n = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        Color32 c = src[y * w + x];
                        float a = c.a / 255f;
                        r += c.r * a + 255 * (1 - a); gg += c.g * a + 255 * (1 - a); b += c.b * a + 255 * (1 - a); n++;
                    }
                grid[gy * G + gx] = new Color32((byte)(r / n), (byte)(gg / n), (byte)(b / n), 255);
            }
        cache[path] = grid;
        return grid;
    }

    static void Hsv(Color32 c, out float h, out float s, out float v) => Color.RGBToHSV(c, out h, out s, out v);
    static bool IsInk(Color32 c) { Hsv(c, out _, out float s, out float v); return v < 0.45f; }
    static bool IsPaper(Color32 c) { Hsv(c, out _, out float s, out float v); return v > 0.86f && s < 0.33f; }

    static bool Edge(Color32[] g, bool[] ink, int a, int b)
    {
        if (ink[b]) return false;
        Color32 p = g[a], q = g[b];
        int dr = p.r - q.r, dg = p.g - q.g, db = p.b - q.b;
        return dr * dr + dg * dg + db * db > 55 * 55;
    }

    // ───────────── 가늘게 (Zhang-Suen) ─────────────

    static void Thin(bool[] m)
    {
        bool changed = true;
        var del = new List<int>();
        while (changed)
        {
            changed = false;
            for (int pass = 0; pass < 2; pass++)
            {
                del.Clear();
                for (int y = 1; y < G - 1; y++)
                    for (int x = 1; x < G - 1; x++)
                    {
                        int i = y * G + x;
                        if (!m[i]) continue;
                        bool p2 = m[i + G], p3 = m[i + G + 1], p4 = m[i + 1], p5 = m[i - G + 1], p6 = m[i - G], p7 = m[i - G - 1], p8 = m[i - 1], p9 = m[i + G - 1];
                        int b = (p2 ? 1 : 0) + (p3 ? 1 : 0) + (p4 ? 1 : 0) + (p5 ? 1 : 0) + (p6 ? 1 : 0) + (p7 ? 1 : 0) + (p8 ? 1 : 0) + (p9 ? 1 : 0);
                        if (b < 2 || b > 6) continue;
                        bool[] seq = { p2, p3, p4, p5, p6, p7, p8, p9, p2 };
                        int a = 0;
                        for (int k = 0; k < 8; k++) if (!seq[k] && seq[k + 1]) a++;
                        if (a != 1) continue;
                        if (pass == 0 ? (p2 && p4 && p6) || (p4 && p6 && p8) : (p2 && p4 && p8) || (p2 && p6 && p8)) continue;
                        del.Add(i);
                    }
                foreach (int i in del) m[i] = false;
                if (del.Count > 0) changed = true;
            }
        }
    }

    // ───────────── 이어진 칸 → 선 ─────────────

    static readonly int[] DX = { 1, 1, 0, -1, -1, -1, 0, 1 }, DY = { 0, 1, 1, 1, 0, -1, -1, -1 };

    static List<SketchStroke> ToPolylines(bool[] m)
    {
        var left = (bool[])m.Clone();
        var result = new List<SketchStroke>();
        int Degree(int x, int y)
        {
            int d = 0;
            for (int k = 0; k < 8; k++) { int nx = x + DX[k], ny = y + DY[k]; if (nx >= 0 && ny >= 0 && nx < G && ny < G && left[ny * G + nx]) d++; }
            return d;
        }
        for (int round = 0; round < 2; round++)          // 끝점에서 먼저, 그다음 남은 고리
            for (int i = 0; i < left.Length; i++)
            {
                if (!left[i]) continue;
                int x = i % G, y = i / G;
                if (round == 0 && Degree(x, y) != 1) continue;
                var pts = new List<Vector2>();
                int dir = -1;
                while (true)
                {
                    left[y * G + x] = false;
                    pts.Add(new Vector2(x, y));
                    int best = -1, bestTurn = 99;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + DX[k], ny = y + DY[k];
                        if (nx < 0 || ny < 0 || nx >= G || ny >= G || !left[ny * G + nx]) continue;
                        int turn = dir < 0 ? 0 : Mathf.Min((k - dir + 8) % 8, (dir - k + 8) % 8);
                        if (turn < bestTurn) { bestTurn = turn; best = k; }
                    }
                    if (best < 0) break;
                    dir = best; x += DX[best]; y += DY[best];
                }
                if (pts.Count < 4) continue;
                var s = new SketchStroke();
                foreach (var p in Simplify(pts, 0.9f)) s.pts.Add(p * ToBoard + Vector2.one * ToBoard * 0.5f);
                result.Add(s);
            }
        return result;
    }

    // 끝이 가까운 선은 한 획으로 이어요 (사람은 윤곽을 한 번에 쭉 그려요)
    static List<SketchStroke> Chain(List<SketchStroke> list)
    {
        const float Join = 9f;
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int a = 0; a < list.Count && !merged; a++)
                for (int b = 0; b < list.Count && !merged; b++)
                {
                    if (a == b) continue;
                    var A = list[a].pts; var B = list[b].pts;
                    if (Vector2.Distance(A[A.Count - 1], B[0]) < Join) { }
                    else if (Vector2.Distance(A[A.Count - 1], B[B.Count - 1]) < Join) B.Reverse();
                    else continue;
                    A.AddRange(B);
                    list.RemoveAt(b);
                    merged = true;
                }
        }
        foreach (var s in list) s.closed = s.pts.Count > 3 && Vector2.Distance(s.pts[0], s.pts[s.pts.Count - 1]) < 12f;
        return list;
    }

    static List<Vector2> Simplify(List<Vector2> pts, float eps)
    {
        if (pts.Count < 3) return new List<Vector2>(pts);
        var keep = new bool[pts.Count];
        keep[0] = keep[pts.Count - 1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, pts.Count - 1));
        while (stack.Count > 0)
        {
            var (a, b) = stack.Pop();
            float far = 0; int idx = -1;
            for (int i = a + 1; i < b; i++)
            {
                float d = DistToSeg(pts[i], pts[a], pts[b]);
                if (d > far) { far = d; idx = i; }
            }
            if (idx >= 0 && far > eps) { keep[idx] = true; stack.Push((a, idx)); stack.Push((idx, b)); }
        }
        var outPts = new List<Vector2>();
        for (int i = 0; i < pts.Count; i++) if (keep[i]) outPts.Add(pts[i]);
        return outPts;
    }

    static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    // 가까운 것부터 차례로 (긴 선 하나로 시작). 끝이 더 가까우면 거꾸로 그려요
    static List<SketchStroke> OrderNearest(List<SketchStroke> list, System.Random rng)
    {
        var left = new List<SketchStroke>(list);
        var outList = new List<SketchStroke>();
        if (left.Count == 0) return outList;
        left.Sort((a, b) => b.Length.CompareTo(a.Length));
        var cur = left[0];
        left.RemoveAt(0);
        if (rng.NextDouble() < 0.5 && !cur.fill) cur.pts.Reverse();
        outList.Add(cur);
        while (left.Count > 0)
        {
            Vector2 end = cur.pts[cur.pts.Count - 1];
            int best = 0; float bestD = float.MaxValue; bool rev = false;
            for (int i = 0; i < left.Count; i++)
            {
                float d0 = Vector2.Distance(end, left[i].pts[0]), d1 = Vector2.Distance(end, left[i].pts[left[i].pts.Count - 1]);
                if (d0 < bestD) { bestD = d0; best = i; rev = false; }
                if (d1 < bestD) { bestD = d1; best = i; rev = true; }
            }
            cur = left[best];
            left.RemoveAt(best);
            if (rev) cur.pts.Reverse();
            outList.Add(cur);
        }
        return outList;
    }

    // ───────────── 색 칠하기 ─────────────

    static List<SketchPaint> Paints(ColorMode mode)
    {
        var list = new List<SketchPaint>();
        if (mode == ColorMode.Primaries)
        {
            for (int i = 0; i < 3; i++) list.Add(new SketchPaint { taps = new[] { PaintNames[i] }, color = ToolBar.Palette[i + 1] });
            return list;
        }

        int kinds = mode == ColorMode.MixTwo ? 2 : 3;
        for (int r = 0; r <= 3; r++)
            for (int y = 0; y <= 3; y++)
                for (int b = 0; b <= 3; b++)
                {
                    int used = (r > 0 ? 1 : 0) + (y > 0 ? 1 : 0) + (b > 0 ? 1 : 0);
                    if (used == 0 || used > kinds) continue;
                    if (Gcd(Gcd(r, y), b) != 1) continue;      // 2:2 는 1:1 과 같은 색
                    var taps = new List<string>();
                    // 사람처럼 : 많이 넣는 물감부터
                    var order = new List<(int n, int i)> { (r, 0), (y, 1), (b, 2) };
                    order.Sort((p, q) => q.n.CompareTo(p.n));
                    foreach (var (n, i) in order) for (int k = 0; k < n; k++) taps.Add(PaintNames[i]);
                    list.Add(new SketchPaint { taps = taps.ToArray(), color = ColorMixer.Mix(r, y, b) });
                }
        return list;
    }

    static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }

    static float ColorDistance(Color32 a, Color32 b)
    {
        Hsv(a, out float h1, out float s1, out float v1);
        Hsv(b, out float h2, out float s2, out float v2);
        float dh = Mathf.Abs(h1 - h2); dh = Mathf.Min(dh, 1 - dh) * 6f;      // 60도 = 1
        float chroma = Mathf.Min(s1, s2);
        return dh * dh * Mathf.Clamp01(chroma * 2.5f) + (s1 - s2) * (s1 - s2) * 0.8f + (v1 - v2) * (v1 - v2) * 0.8f;
    }

    static List<SketchStroke> Fills(Color32[] g, bool[] ink, bool[] paper, ColorMode mode)
    {
        var paints = Paints(mode);
        int[] label = new int[G * G];
        for (int i = 0; i < label.Length; i++)
        {
            label[i] = -1;
            if (ink[i] || paper[i]) continue;
            Hsv(g[i], out _, out float sat, out _);
            if (sat < 0.18f) continue;                  // 회색은 칠하지 않아요 (만들 수 있는 물감이 없어요)
            float best = float.MaxValue;
            for (int p = 0; p < paints.Count; p++)
            {
                float d = ColorDistance(g[i], paints[p].color) + paints[p].taps.Length * 0.004f;
                if (d < best) { best = d; label[i] = p; }
            }
        }
        // 덩어리마다 (같은 색 · 4방향으로 이어진 칸)
        var comp = new int[G * G];
        for (int i = 0; i < comp.Length; i++) comp[i] = -1;
        var strokes = new List<SketchStroke>();
        var queue = new Queue<int>();
        int id = 0;
        for (int s = 0; s < comp.Length; s++)
        {
            if (label[s] < 0 || comp[s] >= 0) continue;
            var cells = new List<int>();
            comp[s] = id; queue.Enqueue(s);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(); cells.Add(i);
                int x = i % G, y = i / G;
                foreach (int n in new[] { x > 0 ? i - 1 : -1, x < G - 1 ? i + 1 : -1, y > 0 ? i - G : -1, y < G - 1 ? i + G : -1 })
                    if (n >= 0 && comp[n] < 0 && label[n] == label[s]) { comp[n] = id; queue.Enqueue(n); }
            }
            if (cells.Count >= 50) strokes.AddRange(Zigzag(comp, id, cells, paints[label[s]]));
            id++;
        }
        return strokes;
    }

    // 덩어리 안을 가로 줄로 지그재그 (줄 간격은 붓 지름보다 조금 좁게)
    static List<SketchStroke> Zigzag(int[] comp, int id, List<int> cells, SketchPaint paint)
    {
        // 세로로 긴 덩어리(리본 같은)는 세로 줄로 칠해요 : 짧은 가로 줄이 구슬처럼 보이지 않게
        int bx0 = G, bx1 = 0, by0 = G, by1 = 0;
        foreach (int i in cells) { bx0 = Mathf.Min(bx0, i % G); bx1 = Mathf.Max(bx1, i % G); by0 = Mathf.Min(by0, i / G); by1 = Mathf.Max(by1, i / G); }
        bool vertical = (by1 - by0) > (bx1 - bx0) * 1.3f;
        if (vertical)
        {
            var t = new int[G * G];
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) t[x * G + y] = comp[y * G + x];
            var tc = new List<int>();
            foreach (int i in cells) tc.Add((i % G) * G + i / G);
            var res = Zigzag(t, id, tc, paint);
            foreach (var st in res) for (int k = 0; k < st.pts.Count; k++) st.pts[k] = new Vector2(st.pts[k].y, st.pts[k].x);
            return res;
        }
        int minY = by0, maxY = by1;
        const int Gap = 10;             // 칸 (쪽지 20px, 굵은 붓 지름 22px)
        const int Inset = 3;
        var rows = new List<List<(int a, int b)>>();
        for (int y = minY + 2; y <= maxY - 2; y += Gap)
        {
            var runs = new List<(int, int)>();
            int start = -1;
            for (int x = 0; x <= G; x++)
            {
                bool inside = x < G && comp[y * G + x] == id;
                if (inside && start < 0) start = x;
                if (!inside && start >= 0)
                {
                    int a = start + Inset, b = x - 1 - Inset;
                    if (b - a >= 2) runs.Add((a, b));
                    start = -1;
                }
            }
            rows.Add(runs);
        }
        var result = new List<SketchStroke>();
        var used = new HashSet<(int, int)>();
        for (int r = 0; r < rows.Count; r++)
            for (int k = 0; k < rows[r].Count; k++)
            {
                if (used.Contains((r, k))) continue;
                var s = new SketchStroke { fill = true, paint = paint };
                bool right = true;
                int rr = r, kk = k;
                var (pa, pb) = rows[r][k];
                while (true)
                {
                    used.Add((rr, kk));
                    var (a, b) = rows[rr][kk];
                    float y = minY + 2 + rr * Gap;
                    Vector2 A = new Vector2(a, y), B = new Vector2(b, y + Gap * 0.35f);
                    if (right) { s.pts.Add(A * ToBoard); s.pts.Add(B * ToBoard); } else { s.pts.Add(new Vector2(b, y) * ToBoard); s.pts.Add(new Vector2(a, y + Gap * 0.35f) * ToBoard); }
                    right = !right;
                    // 다음 줄에서 겹치는 구간
                    int next = -1;
                    if (rr + 1 < rows.Count)
                        for (int q = 0; q < rows[rr + 1].Count; q++)
                        {
                            var (c, d) = rows[rr + 1][q];
                            if (!used.Contains((rr + 1, q)) && c <= b && d >= a) { next = q; break; }
                        }
                    if (next < 0) break;
                    rr++; kk = next;
                }
                if (s.pts.Count >= 2) result.Add(s);
            }
        return result;
    }
}

// ─────────────────────────────────────────────────────────────
// HumanMotion : 사람 손 같은 움직임 (펜 선 · 커서 이동)
// ─────────────────────────────────────────────────────────────
static class HumanMotion
{
    /// <summary>선 하나 → 프레임마다 손이 지나간 점들 (한 프레임 안에서도 촘촘히 : 실제 마우스처럼 여러 번 끌어요)</summary>
    public static List<List<Vector2>> Stroke(SketchStroke s, float speed, int fps, System.Random rng)
    {
        // 1) 촘촘하게 (2px)
        var dense = new List<Vector2>();
        for (int i = 1; i < s.pts.Count; i++)
        {
            Vector2 a = s.pts[i - 1], b = s.pts[i];
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 2f));
            for (int k = (i == 1 ? 0 : 1); k <= n; k++) dense.Add(Vector2.Lerp(a, b, k / (float)n));
        }
        if (dense.Count < 2) dense.Add(dense[0] + Vector2.right);
        // 2) 덜 닫거나 조금 지나쳐요
        if (s.closed)
        {
            if (rng.NextDouble() < 0.5) { int cut = Mathf.Min(dense.Count / 6, 2 + rng.Next(5)); dense.RemoveRange(dense.Count - cut, cut); }
            else { int over = 2 + rng.Next(5); for (int k = 1; k <= over && k < dense.Count; k++) dense.Add(dense[k]); }
        }
        // 3) 손떨림 : 느린 흔들림 + 잔떨림 (선 방향의 수직으로)
        float seedA = (float)rng.NextDouble() * 100f, seedB = (float)rng.NextDouble() * 100f;
        float amp = s.fill ? 3.2f : 1.9f;
        var arc = new float[dense.Count];
        for (int i = 1; i < dense.Count; i++) arc[i] = arc[i - 1] + Vector2.Distance(dense[i - 1], dense[i]);
        var wob = new Vector2[dense.Count];
        for (int i = 0; i < dense.Count; i++)
        {
            Vector2 dir = (dense[Mathf.Min(i + 1, dense.Count - 1)] - dense[Mathf.Max(i - 1, 0)]).normalized;
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            float slow = (Mathf.PerlinNoise(seedA, arc[i] / 70f) - 0.5f) * 2f * amp;
            float fast = (Mathf.PerlinNoise(seedB, arc[i] / 11f) - 0.5f) * 1.2f;
            wob[i] = dense[i] + nrm * (slow + fast);
        }
        // 4) 속도 : 천천히 시작 → 빨라짐 → 모서리에서 느려짐 → 끝에서 느려짐
        var v = new float[dense.Count];
        float total = arc[dense.Count - 1];
        float seedC = (float)rng.NextDouble() * 100f;
        for (int i = 0; i < dense.Count; i++)
        {
            int a = Mathf.Max(0, i - 4), b = Mathf.Min(dense.Count - 1, i + 4), m = i;
            float turn = 0f;
            if (b - m > 0 && m - a > 0)
                turn = Vector2.Angle(dense[m] - dense[a], dense[b] - dense[m]) * Mathf.Deg2Rad;
            float corner = 1f / (1f + (s.fill ? 0.8f : 1.7f) * turn);
            float ramp = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(arc[i] / 30f)) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01((total - arc[i]) / 22f));
            float drift = 0.85f + 0.3f * Mathf.PerlinNoise(seedC, arc[i] / 90f);
            v[i] = speed * Mathf.Max(0.3f, corner) * ramp * drift;
        }
        // 5) 프레임으로 나누기
        var frames = new List<List<Vector2>>();
        float dt = 1f / fps, t = 0f;
        var cur = new List<Vector2> { wob[0] };
        for (int i = 1; i < dense.Count; i++)
        {
            t += Vector2.Distance(dense[i - 1], dense[i]) / Mathf.Max(30f, v[i]);
            cur.Add(wob[i]);
            if (t >= dt) { frames.Add(cur); cur = new List<Vector2>(); t -= dt; }
        }
        if (cur.Count > 0) frames.Add(cur);
        return frames;
    }

    /// <summary>커서 옮기기 : 살짝 휜 곡선, 가속 · 감속, 가끔 조금 지나쳤다가 돌아와요. 화면 좌표</summary>
    public static List<Vector2> Move(Vector2 from, Vector2 to, int fps, System.Random rng, float speedScale = 1f)
    {
        var path = new List<Vector2>();
        float d = Vector2.Distance(from, to);
        if (d < 2f) { path.Add(to); return path; }
        float seconds = (0.22f + 0.13f * Mathf.Log(1f + d / 45f, 2f)) * (0.85f + 0.3f * (float)rng.NextDouble()) * speedScale;
        bool overshoot = d > 160f && rng.NextDouble() < 0.3;
        Vector2 dir = (to - from) / d, nrm = new Vector2(-dir.y, dir.x);
        Vector2 end = overshoot ? to + dir * (6f + 10f * (float)rng.NextDouble()) + nrm * (float)(rng.NextDouble() * 6 - 3) : to;
        float bend = d * (0.04f + 0.14f * (float)rng.NextDouble()) * (rng.NextDouble() < 0.5 ? -1 : 1);
        Vector2 c1 = Vector2.Lerp(from, end, 0.3f) + nrm * bend, c2 = Vector2.Lerp(from, end, 0.7f) + nrm * bend * 0.6f;
        int n = Mathf.Max(2, Mathf.RoundToInt(seconds * fps));
        float seed = (float)rng.NextDouble() * 50f;
        for (int i = 1; i <= n; i++)
        {
            float u = i / (float)n;
            float s = u * u * u * (10f - 15f * u + 6f * u * u);        // 최소 저크 (사람 팔의 속도 모양)
            float k = 1 - s;
            Vector2 p = k * k * k * from + 3 * k * k * s * c1 + 3 * k * s * s * c2 + s * s * s * end;
            p += new Vector2(Mathf.PerlinNoise(seed, u * 6f) - 0.5f, Mathf.PerlinNoise(seed + 9f, u * 6f) - 0.5f) * 1.6f * (1 - s);
            path.Add(p);
        }
        if (overshoot)
        {
            int m = Mathf.Max(2, Mathf.RoundToInt((0.12f + 0.08f * (float)rng.NextDouble()) * fps));
            for (int i = 1; i <= m; i++) { float u = i / (float)m; path.Add(Vector2.Lerp(end, to, u * u * (3 - 2 * u))); }
        }
        return path;
    }

    /// <summary>그림 하나 전체를 조금 옮기고 · 줄이고 · 돌려요 (사람마다 쪽지에 놓는 자리가 달라요)</summary>
    public static void Jitter(List<SketchStroke> strokes, System.Random rng)
    {
        float scale = 0.86f + 0.1f * (float)rng.NextDouble();
        float angle = ((float)rng.NextDouble() * 2 - 1) * 4f * Mathf.Deg2Rad;
        Vector2 off = new Vector2((float)rng.NextDouble() * 20 - 10, (float)rng.NextDouble() * 20 - 10);
        Vector2 c = new Vector2(256, 256);
        float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
        foreach (var s in strokes)
        {
            Vector2 so = new Vector2((float)rng.NextDouble() * 4 - 2, (float)rng.NextDouble() * 4 - 2);   // 획마다 조금씩 어긋나게
            for (int i = 0; i < s.pts.Count; i++)
            {
                Vector2 p = (s.pts[i] - c) * scale;
                s.pts[i] = c + new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs) + off + so;
            }
        }
    }

    /// <summary>5~10초 안에 끝나는 펜 속도 (쪽지 px/초). 다 못 그리면 짧은 획부터 버려요</summary>
    public static float FitSpeed(List<SketchStroke> strokes, System.Random rng, out float seconds)
    {
        float target = 8.5f + 1.5f * (float)rng.NextDouble();
        const float MaxSpeed = 1500f, MinSpeed = 260f;
        while (true)
        {
            float len = 0, overhead = 0; string paint = null;
            foreach (var s in strokes)
            {
                len += s.Length * (s.fill ? 0.75f : 1f);
                overhead += 0.42f;                                  // 다음 획까지 옮기기 + 잠깐 멈춤
                if (s.paint != null && s.paint.Key != paint && !(paint == null && s.paint.IsStartBlack)) overhead += 0.7f + 0.4f * s.paint.taps.Length;
                if (s.paint != null) paint = s.paint.Key;
            }
            float time = Mathf.Max(1f, target - overhead);
            float speed = len / time * 1.35f;                       // 모서리 · 시작에서 느려지는 몫
            if (speed <= MaxSpeed || strokes.Count <= 3)
            {
                speed = Mathf.Clamp(speed, MinSpeed, MaxSpeed);
                seconds = overhead + len / speed * 1.35f;
                return speed;
            }
            // 가장 짧은 획을 버려요
            // 버릴 획 : 짧은 선부터. 칠하기, 그 색의 마지막 획은 되도록 남겨요 (색이 통째로 사라지지 않게)
            int shortest = 0; float bestScore = float.MaxValue;
            for (int i = 0; i < strokes.Count; i++)
            {
                int same = 0;
                foreach (var o in strokes) if (o.paint != null && strokes[i].paint != null && o.paint.Key == strokes[i].paint.Key) same++;
                float score = strokes[i].fill && same <= 1 ? float.MaxValue : strokes[i].Length * (strokes[i].fill ? 2.5f : 1f);
                if (score < bestScore) { bestScore = score; shortest = i; }
            }
            strokes.RemoveAt(shortest);
        }
    }
}

// ─────────────────────────────────────────────────────────────
// 미리 보기 : 녹화에 쓰는 그림을 png 로 (왼쪽 결과 그림, 오른쪽 따라 그린 그림)
// ─────────────────────────────────────────────────────────────
[InitializeOnLoad]
static class SketchPreview
{
    const string Flag = "Temp/mvp_tracepreview.flag";
    static double nextCheck;
    static bool refreshed;
    static SketchPreview() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        if (!File.Exists(Flag) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        // Unity 가 다른 창 뒤에 있으면 바뀐 코드를 아직 안 읽었을 수 있어요. 먼저 새로 읽고 다음 확인 때 시작해요.
        if (!refreshed) { refreshed = true; AssetDatabase.Refresh(); nextCheck = EditorApplication.timeSinceStartup + 2.0; return; }
        refreshed = false;
        File.Delete(Flag);
        Run();
    }

    [MenuItem("Tools/찾아라도깨비/녹화 그림 미리 보기")]
    public static void Run()
    {
        string dir = "Temp/TracePreview";
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        int count = 0;
        foreach (var (stage, mode, combo, seed) in PlayPlans.AllDrawings())
        {
            Sprite sprite = stage.SpriteFor(PlayPlans.Parse(combo));
            if (sprite == null) continue;
            var rng = new System.Random(seed);
            var strokes = SketchTracer.Trace(sprite, mode, seed);
            HumanMotion.Jitter(strokes, rng);
            float speed = HumanMotion.FitSpeed(strokes, rng, out float secs);
            var px = new Color32[512 * 1024];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            Blit(px, sprite);
            int[] radius = { 3, 6, 11 };
            foreach (var s in strokes)
            {
                Color32 c = s.paint != null ? s.paint.color : new Color32(0, 0, 0, 255);
                int r = radius[s.fill ? SketchTracer.FillSize : SketchTracer.LineSize];
                Vector2? last = null;
                foreach (var frame in HumanMotion.Stroke(s, speed, 24, rng))
                    foreach (var p in frame)
                    {
                        if (last.HasValue) Seg(px, last.Value, p, r, c); else Dot(px, p, r, c);
                        last = p;
                    }
            }
            var tex = new Texture2D(1024, 512);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes($"{dir}/{stage.name}_{combo}_{secs:0.0}s_{strokes.Count}획.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            count++;
        }
        Debug.Log($"[녹화 그림] 미리 보기 {count}장 → {dir}");
    }

    static void Blit(Color32[] px, Sprite sprite)
    {
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
        Color32[] src = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            {
                Color32 c = src[(y * h / 512) * w + x * w / 512];
                float a = c.a / 255f;
                px[y * 1024 + x] = new Color32((byte)(c.r * a + 255 * (1 - a)), (byte)(c.g * a + 255 * (1 - a)), (byte)(c.b * a + 255 * (1 - a)), 255);
            }
        Object.DestroyImmediate(tex);
    }

    static void Seg(Color32[] px, Vector2 a, Vector2 b, int r, Color32 c)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
        for (int i = 1; i <= n; i++) Dot(px, Vector2.Lerp(a, b, i / (float)n), r, c);
    }

    static void Dot(Color32[] px, Vector2 p, int r, Color32 c)
    {
        int cx = Mathf.RoundToInt(p.x) + 512, cy = Mathf.RoundToInt(p.y);
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
                if (x >= 512 && x < 1024 && y >= 0 && y < 512 && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) px[y * 1024 + x] = c;
    }
}
