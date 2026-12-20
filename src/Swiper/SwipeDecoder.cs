using System.IO;
using System.Windows;

namespace Swiper;

/// <summary>
/// Turns a swipe across the letters into the likeliest words. Every word has an ideal path
/// (a line through its letters' key centres); the swipe and each ideal path are resampled to
/// the same number of evenly spaced points, and words are ranked by the mean distance between
/// matching points, plus a small penalty for rarer words. Only words that start and end near
/// where the swipe did are compared, which keeps it to a few hundred per swipe.
/// </summary>
sealed class SwipeDecoder
{
    const int N = 32;
    const double RarityWeight = 0.08; // key widths of penalty per e-fold drop in word frequency

    readonly Dictionary<char, Point> _keys;
    readonly double _w;
    readonly List<(string Word, int Rank, Point[] Path)> _words = [];

    public SwipeDecoder(IEnumerable<string> wordsByFrequency, Dictionary<char, Point> keys, double keyWidth)
    {
        _keys = keys;
        _w = keyWidth;
        int rank = 0;
        foreach (var word in wordsByFrequency)
        {
            rank++;
            if (word.Length < 2 || !word.All(keys.ContainsKey)) continue;
            _words.Add((word, rank, Resample(word.Select(c => keys[c]).ToList())));
        }
    }

    public static IEnumerable<string> LoadWords()
    {
        using var s = typeof(SwipeDecoder).Assembly.GetManifestResourceStream("words.txt")!;
        using var r = new StreamReader(s);
        var list = new List<string>();
        while (r.ReadLine() is { } line) if (line.Length > 0) list.Add(line);
        return list;
    }

    public List<string> Decode(IReadOnlyList<Point> trace, int count)
    {
        if (trace.Count < 2) return [];
        var p = Resample(trace);
        Point start = trace[0], end = trace[^1];
        double near = _w * 1.25;
        return _words
            .Where(x => Dist(_keys[x.Word[0]], start) < near && Dist(_keys[x.Word[^1]], end) < near)
            .Select(x => (x.Word, Score: MeanDist(p, x.Path) / _w + RarityWeight * Math.Log(x.Rank)))
            .OrderBy(x => x.Score).Take(count).Select(x => x.Word).ToList();
    }

    static double Dist(Point a, Point b) => (a - b).Length;

    static double MeanDist(Point[] a, Point[] b)
    {
        double sum = 0;
        for (int i = 0; i < N; i++) sum += Dist(a[i], b[i]);
        return sum / N;
    }

    /// <summary>N points spaced evenly along the polyline.</summary>
    static Point[] Resample(IReadOnlyList<Point> pts)
    {
        var res = new Point[N];
        double total = 0;
        for (int i = 1; i < pts.Count; i++) total += Dist(pts[i - 1], pts[i]);
        int seg = 1;
        double before = 0; // length of the polyline up to pts[seg - 1]
        for (int k = 0; k < N; k++)
        {
            double target = total * k / (N - 1);
            while (seg < pts.Count - 1 && before + Dist(pts[seg - 1], pts[seg]) < target) { before += Dist(pts[seg - 1], pts[seg]); seg++; }
            if (pts.Count == 1) { res[k] = pts[0]; continue; }
            double len = Dist(pts[seg - 1], pts[seg]);
            double t = len > 0 ? Math.Clamp((target - before) / len, 0, 1) : 0;
            res[k] = pts[seg - 1] + (pts[seg] - pts[seg - 1]) * t;
        }
        return res;
    }

    /// <summary>
    /// `Swiper.exe --selftest [file]`: swipes common words along their key centres with hand-like
    /// wobble and reports how often the right word comes first, and within the 4 shown.
    /// </summary>
    public static int SelfTest(string file)
    {
        var words = LoadWords().ToList();
        var keys = Layout.LetterCentres(Layout.Build());
        var dec = new SwipeDecoder(words, keys, Layout.U);
        var rnd = new Random(1);
        double Wobble() => (rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * Layout.U * 0.35;
        var sample = words.Take(3000).Where(w => w.Length >= 2 && w.All(keys.ContainsKey)).Where((_, i) => i % 6 == 0).ToList();
        int top1 = 0, top4 = 0;
        var misses = new List<string>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var w in sample)
        {
            // Pass near each key (not dead centre), with 8 points per stroke like mouse moves.
            var corners = w.Select(c => keys[c] + new Vector(Wobble(), Wobble())).ToList();
            var trace = new List<Point> { corners[0] };
            for (int i = 1; i < corners.Count; i++)
                for (int s = 1; s <= 8; s++) trace.Add(corners[i - 1] + (corners[i] - corners[i - 1]) * (s / 8.0));
            var got = dec.Decode(trace, 4);
            if (got.Count > 0 && got[0] == w) top1++;
            if (got.Contains(w)) top4++;
            else if (misses.Count < 40) misses.Add($"{w} -> {string.Join(", ", got)}");
        }
        sw.Stop();
        var report = $"Swiped {sample.Count} common words: first {100.0 * top1 / sample.Count:F1}%, in top 4 {100.0 * top4 / sample.Count:F1}%, " +
                     $"{sw.Elapsed.TotalMilliseconds / sample.Count:F2} ms each\nMisses:\n" + string.Join("\n", misses);
        File.WriteAllText(file, report);
        return top4 * 100 >= sample.Count * 85 ? 0 : 1; // fail if fewer than 85% land in the suggestions
    }
}
