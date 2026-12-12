using System.Globalization;

namespace Ledger.Api.Domain;

/// <summary>
/// A receipt number is 10 digits: the branch's 3-digit code followed by the branch's own 7-digit
/// running number, e.g. 1010000001 is the first receipt of branch 101. Anyone can tell the branch
/// from the first 3 digits.
/// </summary>
public static class ReceiptNumber
{
    public const int MinBranchCode = 101;
    public const int MaxBranchCode = 999;
    public const int MaxSequence = 9_999_999;

    public static string Format(int branchCode, int sequence)
    {
        if (branchCode is < MinBranchCode or > MaxBranchCode)
        {
            throw new ArgumentOutOfRangeException(nameof(branchCode), branchCode, "Branch codes run from 101 to 999.");
        }

        if (sequence is < 1 or > MaxSequence)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "Running numbers run from 1 to 9,999,999.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{branchCode:D3}{sequence:D7}");
    }

    public static int BranchCodeOf(string receiptNo)
    {
        if (receiptNo is not { Length: 10 } || !receiptNo.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("A receipt number has exactly 10 digits.", nameof(receiptNo));
        }

        return int.Parse(receiptNo.AsSpan(0, 3), CultureInfo.InvariantCulture);
    }
}
