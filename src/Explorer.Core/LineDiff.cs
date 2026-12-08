namespace Explorer.Core;

public sealed record DiffLine(int? Before, int? After, string Kind, string Text);
public sealed record DiffResult(IReadOnlyList<DiffLine> Lines, string Note);
public static class LineDiff
{
    // SE 12-07-26 Myers line comparison runs off the dispatcher with bounded work.
    // A final newline and CRLF/LF differences remain visible in the comparison note.
    public static DiffResult Create(string before, string after, CancellationToken token)
    {
        static string[] Lines(string text) => text.Length == 0 ? [] : text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var a = Lines(before); var b = Lines(after);
        if (a.Length + b.Length > 60000) throw new InvalidOperationException("Comparison exceeds the 60,000 line limit.");
        var note = before == after ? "Identical contents" : "− removed    + added";
        if (before != after && before.Replace("\r\n", "\n").Replace('\r', '\n') == after.Replace("\r\n", "\n").Replace('\r', '\n')) note = "Only line endings differ";
        note += $"  |  Before: {Endings(before)}; after: {Endings(after)}";
        var n = a.Length; var m = b.Length; var max = n + m;
        var v = new Dictionary<int, int> { [1] = 0 };
        var trace = new List<Dictionary<int, int>>();
        long cells = 0;
        for (var d = 0; d <= max; d++)
        {
            token.ThrowIfCancellationRequested();
            cells += v.Count;
            if (cells > 2_000_000)
            {
                var coarse = new List<DiffLine>();
                for (var i = 0; i < n; i++) coarse.Add(new DiffLine(i + 1, null, "−", a[i]));
                for (var i = 0; i < m; i++) coarse.Add(new DiffLine(null, i + 1, "+", b[i]));
                return new DiffResult(coarse, note + "  |  Large change: complete replacement shown; alignment limit reached.");
            }
            trace.Add(new Dictionary<int, int>(v));
            for (var k = -d; k <= d; k += 2)
            {
                var x = k == -d || (k != d && Get(v, k - 1) < Get(v, k + 1)) ? Get(v, k + 1) : Get(v, k - 1) + 1;
                var y = x - k;
                while (x < n && y < m && a[x] == b[y]) { x++; y++; }
                v[k] = x;
                if (x >= n && y >= m)
                {
                    var rows = new List<DiffLine>(); x = n; y = m;
                    for (var depth = d; depth >= 0; depth--)
                    {
                        token.ThrowIfCancellationRequested();
                        var previous = trace[depth]; var diagonal = x - y;
                        var prevK = diagonal == -depth || (diagonal != depth && Get(previous, diagonal - 1) < Get(previous, diagonal + 1)) ? diagonal + 1 : diagonal - 1;
                        var px = Get(previous, prevK); var py = px - prevK;
                        while (x > px && y > py) { rows.Add(new DiffLine(x, y, "", a[x - 1])); x--; y--; }
                        if (depth == 0) break;
                        if (x == px) { rows.Add(new DiffLine(null, y, "+", b[y - 1])); y--; }
                        else { rows.Add(new DiffLine(x, null, "−", a[x - 1])); x--; }
                    }
                    rows.Reverse(); return new DiffResult(rows, note);
                }
            }
        }
        throw new InvalidOperationException("Comparison could not be aligned.");
    }
    private static int Get(Dictionary<int, int> map, int key) => map.GetValueOrDefault(key);
    private static string Endings(string s)
    {
        var crlf = s.Contains("\r\n"); var lf = s.Replace("\r\n", "").Contains('\n'); var cr = s.Replace("\r\n", "").Contains('\r');
        return (crlf && (lf || cr) || lf && cr ? "mixed endings" : crlf ? "CRLF" : lf ? "LF" : cr ? "CR" : "no line breaks") + (s.EndsWith('\n') || s.EndsWith('\r') ? ", final newline" : ", no final newline");
    }
}
