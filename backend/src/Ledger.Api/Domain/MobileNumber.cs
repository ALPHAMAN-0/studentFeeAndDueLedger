using System.Text;
using System.Text.RegularExpressions;

namespace Ledger.Api.Domain;

/// <summary>
/// Bangladesh mobile numbers: 11 digits, 01 followed by an operator digit 3 to 9.
/// Accepts the +880 / 880 country prefix, spaces and dashes; normalizes to 01XXXXXXXXX.
/// </summary>
public static partial class MobileNumber
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var text = input.Trim();
        var hasPlus = text.StartsWith('+');
        var digits = new StringBuilder(text.Length);
        foreach (var ch in hasPlus ? text[1..] : text)
        {
            if (char.IsAsciiDigit(ch))
            {
                digits.Append(ch);
            }
            else if (ch is not (' ' or '-'))
            {
                return false;
            }
        }

        var number = digits.ToString();
        if (number.StartsWith("880", StringComparison.Ordinal))
        {
            number = number[2..]; // 8801XXXXXXXXX -> 01XXXXXXXXX
        }
        else if (hasPlus)
        {
            return false; // a leading + must be the Bangladesh country code
        }

        if (!LocalMobile().IsMatch(number))
        {
            return false;
        }

        normalized = number;
        return true;
    }

    [GeneratedRegex("^01[3-9][0-9]{8}$")]
    private static partial Regex LocalMobile();
}
