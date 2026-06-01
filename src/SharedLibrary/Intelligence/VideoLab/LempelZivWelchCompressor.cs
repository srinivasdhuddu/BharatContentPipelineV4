using System;
using System.Collections.Generic;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LzwCompressionResult(
    int[] Codes,
    int FinalDictionarySize,
    string Reason);

/// <summary>
/// Lempel-Ziv-Welch dictionary compression. Initial dictionary contains
/// every single byte (0..255). The encoder reads the longest prefix of
/// pending input that already exists in the dictionary, emits its code,
/// then inserts the prefix extended by the next byte. Asymptotically
/// approaches entropy for stationary ergodic sources.
/// </summary>
public static class LempelZivWelchCompressor
{
    private const string Ns = "VL.cog.lzw";

    public static LzwCompressionResult Compress(byte[] data)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));

        var dict = new Dictionary<string, int>();
        for (int i = 0; i < 256; i++) dict[((char)i).ToString()] = i;

        var codes = new List<int>();
        string w = string.Empty;
        for (int i = 0; i < data.Length; i++)
        {
            string wc = w + (char)data[i];
            if (dict.ContainsKey(wc)) w = wc;
            else
            {
                codes.Add(dict[w]);
                dict[wc] = dict.Count;
                w = ((char)data[i]).ToString();
            }
        }
        if (w.Length > 0) codes.Add(dict[w]);

        return new LzwCompressionResult(codes.ToArray(), dict.Count, $"{Ns} input={data.Length}, codes={codes.Count}, dict={dict.Count}");
    }

    public static byte[] Decompress(int[] codes)
    {
        if (codes is null) throw new ArgumentNullException(nameof(codes));
        if (codes.Length == 0) return Array.Empty<byte>();

        var dict = new Dictionary<int, string>();
        for (int i = 0; i < 256; i++) dict[i] = ((char)i).ToString();

        var sb = new StringBuilder();
        string w = dict[codes[0]];
        sb.Append(w);
        for (int i = 1; i < codes.Length; i++)
        {
            string entry;
            if (dict.ContainsKey(codes[i])) entry = dict[codes[i]];
            else if (codes[i] == dict.Count) entry = w + w[0];
            else throw new InvalidOperationException($"invalid LZW code {codes[i]}.");

            sb.Append(entry);
            dict[dict.Count] = w + entry[0];
            w = entry;
        }
        var s = sb.ToString();
        var bytes = new byte[s.Length];
        for (int i = 0; i < s.Length; i++) bytes[i] = (byte)s[i];
        return bytes;
    }
}
