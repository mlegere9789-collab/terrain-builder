using System.Security.Cryptography;
using System.Text;

namespace Terra.Tests.Differential;

/// <summary>One observed difference between the original 1.0.0 binaries and the rebuilt tree.</summary>
public sealed record Prob(string Kind, string Scope, string Item, string Fp, string Detail, string Hint, string Orig = null, string New = null)
{
    public override string ToString() => $"[{Kind}:{Scope}] {Item} (fp {Fp}) {Detail}";
    /// <summary>Fingerprint of the token-level symmetric difference only: text common to both sides (volatile state, new unrelated fields) cancels out.</summary>
    public static string DiffFingerprint(string a, string b)
    {
        var sep = new[] { ';', ',', '(', ')', '[', ']', '{', '}', '=', '\n' };
        var ca = new Dictionary<string, int>(); var cb = new Dictionary<string, int>();
        foreach (var t in a.Split(sep, StringSplitOptions.RemoveEmptyEntries)) ca[t] = ca.GetValueOrDefault(t) + 1;
        foreach (var t in b.Split(sep, StringSplitOptions.RemoveEmptyEntries)) cb[t] = cb.GetValueOrDefault(t) + 1;
        var d = new List<string>();
        foreach (var k in ca.Keys.Union(cb.Keys)) { int x = ca.GetValueOrDefault(k), y = cb.GetValueOrDefault(k); if (x != y) d.Add(k + ":" + (y - x)); }
        d.Sort(StringComparer.Ordinal);
        return Fingerprint(string.Join("\n", d), "tokens");
    }
    public static string Fingerprint(string a, string b) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(a + "\u0001" + b)))[..16];
}

/// <summary>
/// Known, intentional differences of master against the 1.0.0 binaries (see IntentionalDiffs.md). A difference is allowed only if
/// kind, scope, item AND the fingerprint of the full (normalised) original/new content are listed, so any new difference fails.
/// On the tag recovered-1.0.0 nothing is allowed (TERRA_STRICT=1 or no list).
/// </summary>
public static class IntentionalDiffs
{
    public static readonly string File = Path.Combine(Repo.Root, "tests", "Terra.Tests.Differential", "IntentionalDiffs.txt");
    static readonly bool Strict = Environment.GetEnvironmentVariable("TERRA_STRICT") == "1";
    static readonly bool Write = Environment.GetEnvironmentVariable("TERRA_WRITE_ALLOWLIST") == "1";
    static readonly object Gate = new();

    static HashSet<string> Load()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (Strict || !System.IO.File.Exists(File)) return set;
        foreach (var l in System.IO.File.ReadAllLines(File))
        {
            if (l.StartsWith('#') || string.IsNullOrWhiteSpace(l)) continue;
            var p = l.Split('|');
            if (p.Length >= 5 && p[4].Trim().Length > 0 && p[4].Trim() != Unclassified) set.Add(string.Join("|", p[0], p[1], p[2], p[3])); // a line with no category, or still 'unclassified', is not accepted
        }
        return set;
    }

    /// <summary>
    /// Review aid (TERRA_DIFF_DUMP=&lt;dir&gt;): writes the complete normalised original / new content of every difference found,
    /// one numbered file pair per difference plus an index, so that each can be read and classified. No effect on the verdict.
    /// </summary>
    static void DumpFull(Prob p, string key, bool listed)
    {
        var dir = Environment.GetEnvironmentVariable("TERRA_DIFF_DUMP");
        if (string.IsNullOrEmpty(dir)) return;
        lock (Gate)
        {
            Directory.CreateDirectory(dir);
            var id = Prob.Fingerprint(key, "dump");
            var baseName = Path.Combine(dir, p.Kind + "-" + id);
            System.IO.File.WriteAllText(baseName + ".orig.txt", p.Orig ?? "");
            System.IO.File.WriteAllText(baseName + ".new.txt", p.New ?? "");
            System.IO.File.AppendAllText(Path.Combine(dir, "index.txt"), key + "|" + id + "|" + (listed ? "listed" : "unlisted") + "\n");
        }
    }

    /// <summary>
    /// A line written by TERRA_WRITE_ALLOWLIST=1 is 'unclassified': the category and the reason are decided by reading the difference (tools/classify_diffs.py holds
    /// the rules that were written that way). A line that is still 'unclassified' is not accepted by <see cref="Load"/>, so a regenerated list cannot silence anything.
    /// </summary>
    public static string Category(string hint) => Unclassified;
    public const string Unclassified = "unclassified";

    /// <summary>The command that records intended differences (after reading them). Named in every failure of the suite (QC10-01), so that a person who sees it red knows what to do and what not to do.</summary>
    public const string RegenerateCommand = "scripts/regen_differential.sh";

    /// <summary>The text that ends every failure message of the suite: what the failure means and the exact command, with the rule that the differences are READ before they are recorded.</summary>
    public static string Explain(int count)
    {
        return "\n\nTHE DIFFERENTIAL SUITE FAILED: " + count + " difference(s) between master and the 1.0.0 binaries are not in tests/Terra.Tests.Differential/IntentionalDiffs.txt." +
               "\nA difference you did not intend is a regression: fix the code. A difference you DID intend (a new message, a new method, a fix of an old behaviour) is recorded after READING it, with ONE command:" +
               "\n    " + RegenerateCommand + "        (dump, classify, prune, then a second unmodified run that must pass; about 20 minutes; see tests/Terra.Tests.Differential/IntentionalDiffs.md)" +
               "\nIt stops, and leaves the lines 'unclassified' (not accepted), on a difference that no rule of tools/classify_diffs.py explains: read that one and write its rule, never silence it." +
               "\nThe suite skips with a message when the original binaries are absent or TERRA_SKIP_DIFFERENTIAL=1 is set.";
    }

    /// <summary>Returns the problems that are NOT covered by the allow-list (all of them in strict mode).</summary>
    public static List<Prob> Filter(IEnumerable<Prob> problems)
    {
        var allowed = Load(); var rest = new List<Prob>();
        foreach (var p in problems)
        {
            var key = string.Join("|", p.Kind, p.Scope, p.Item, p.Fp);
            DumpFull(p, key, allowed.Contains(key));
            if (allowed.Contains(key)) continue;
            if (Write && !Strict)
            {
                lock (Gate)
                    System.IO.File.AppendAllText(File, key + "|" + Category(p.Hint + " " + p.Detail) + "\n");
                continue;
            }
            rest.Add(p);
        }
        return rest;
    }
}
