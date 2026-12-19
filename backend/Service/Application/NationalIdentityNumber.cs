namespace Service.Application;

/// <summary>
/// Algerian national identity number (NIN): 18 digits. People often type it in groups, so spaces and
/// dashes are dropped; it is stored as the digits only.
/// </summary>
internal static class NationalIdentityNumber
{
    public const int Length = 18;

    public const string InvalidMessage = "The national identity number must have 18 digits.";

    /// <summary>
    /// True when <paramref name="input"/> is empty (<paramref name="nin"/> = null) or a valid NIN
    /// (<paramref name="nin"/> = its digits). False when it is filled in but not 18 digits.
    /// </summary>
    public static bool TryNormalize(string? input, out string? nin)
    {
        nin = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        var digits = input.Replace(" ", "").Replace("-", "");
        if (digits.Length != Length || !digits.All(char.IsAsciiDigit))
        {
            return false;
        }

        nin = digits;
        return true;
    }
}
