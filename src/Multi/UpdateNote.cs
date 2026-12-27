using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CityGame;

/// <summary>
/// The signed note that belongs to every release (update.txt): the version, and name, size and SHA-256 of the file for each system. The game installs nothing that such a note does not vouch for,
/// so neither the room server nor anybody on the way can hand out something else. Only the PC that makes the releases has the key to sign. Uses nothing from the engine; the server reads these too.
/// </summary>
public sealed class UpdateNote
{
    /// <summary>The public half of the key. It can only check signatures, not make them.</summary>
    public static string Key = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEvtdg+Z6wdZ29t7vOdDQw/oAQ912uOR/mWcFuP/YEYtavMHzzKDC+AglRowWj6qWDx7ujk059hCm11M8yzg/EMg==";
    const string First = "CityGame update 1"; public string Version { get; private set; } public sealed record Item(string Name, long Size, string Sha); public readonly Dictionary<string, Item> Files = new(); /* by system: Windows, Mac */

    static int[] Numbers(string v) => v.Split('.').Select(x => int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1).ToArray();
    /// <summary>Whether version a is newer than b: 5.10 is newer than 5.9, and 5.2.1 newer than 5.2.</summary>
    public static bool Newer(string a, string b) { var x = Numbers(a); var y = Numbers(b); for (int i = 0; i < Math.Max(x.Length, y.Length); i++) { int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0; if (p != q) return p > q; } return false; }

    public static string Text(string version, IEnumerable<(string system, Item f)> files) { var b = new StringBuilder(First + "\nversion " + version + "\n"); foreach (var (s, f) in files) b.Append(CultureInfo.InvariantCulture, $"{s} {f.Name} {f.Size} {f.Sha}\n"); return b.ToString(); }
    public static byte[] Sign(string text, ECDsa key) => Encoding.UTF8.GetBytes(text + "signature " + Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(text), HashAlgorithmName.SHA256)) + "\n");
    /// <summary>Null when the note is not one of ours, for whatever reason.</summary>
    public static UpdateNote Read(byte[] note, string key = null)
    {
        try
        {
            key ??= Key; if (note == null || note.Length > 4000 || key == "") return null; string s = Encoding.UTF8.GetString(note); int at = s.LastIndexOf("\nsignature ", StringComparison.Ordinal); if (at < 0) return null; string text = s[..(at + 1)];
            using var k = ECDsa.Create(); k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _); if (!k.VerifyData(Encoding.UTF8.GetBytes(text), Convert.FromBase64String(s[(at + 11)..].Trim()), HashAlgorithmName.SHA256)) return null;
            var l = text.Split('\n', StringSplitOptions.RemoveEmptyEntries); if (l.Length < 3 || l[0] != First || !l[1].StartsWith("version ")) return null; var n = new UpdateNote { Version = l[1][8..].Trim() }; if (n.Version.Length > 16 || Numbers(n.Version).Any(x => x < 0)) return null;
            foreach (string q in l.Skip(2)) { var p = q.Split(' '); if (p.Length != 4 || p[1] != Path.GetFileName(p[1]) || p[1].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '.')) || p[1].StartsWith('.') || !long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out long size) || size is <= 0 or > 2L << 30 || p[3].Length != 64 || !p[3].All(char.IsAsciiHexDigit)) return null; n.Files[p[0]] = new(p[1], size, p[3].ToLowerInvariant()); }
            return n;
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException) { return null; }
    }
    public static string ShaOf(string file) { using var f = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant(); }
}
