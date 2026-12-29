using System.Globalization;
using System.Text;

namespace Falchion.ProtocolProbe;

internal static class HexDump
{
    public static void Read(Stream stream, CaptureAnalyzer analyzer)
    {
        using var reader = new StreamReader(stream);
        var bytes = new List<byte>(65);
        long number = 0;
        long startLine = 0;
        while (reader.ReadLine() is { } line)
        {
            number++;
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            int split = line.IndexOfAny([' ', '\t']);
            if (split is 4 or 6 or 8 && int.TryParse(line.AsSpan(0, split),
                NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var offset))
            {
                if (offset == 0)
                {
                    Flush();
                    startLine = number;
                }
                if (offset != bytes.Count || offset >= 65)
                {
                    bytes.Clear();
                    continue;
                }
                var tokens = line[split..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                foreach (var token in tokens.Take(16))
                {
                    if (token.Length != 2 || !byte.TryParse(token, NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture, out var b))
                        break;
                    bytes.Add(b);
                }
            }
            else
            {
                Flush();
                if (TryParseReport(line) is { } report)
                    analyzer.Accept(number, null, "HEX", report, prefiltered: true);
            }
        }
        Flush();

        void Flush()
        {
            if (bytes.Count > 0)
                analyzer.Accept(startLine, null, "HEX", bytes.ToArray(), prefiltered: true);
            bytes.Clear();
        }
    }

    public static byte[]? TryParseReport(string value)
    {
        if (value.Length is < 128 or > 1024)
            return null;

        var hex = new StringBuilder(130);
        foreach (var ch in value.Replace("0x", "", StringComparison.OrdinalIgnoreCase))
        {
            if (ch is ' ' or '\t' or ':' or '-' or ',')
                continue;
            if (!char.IsAsciiHexDigit(ch) || hex.Length >= 130)
                return null;
            hex.Append(ch);
        }

        return hex.Length is 128 or 130 ? Convert.FromHexString(hex.ToString()) : null;
    }
}
