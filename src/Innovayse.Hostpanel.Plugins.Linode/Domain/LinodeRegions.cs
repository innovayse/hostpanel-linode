namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The rule for a region id, the short lower case name Linode gives a data centre, such as <c>us-east</c> or
/// <c>fr-par</c>. The administrator enters it in the plugin settings, and it is checked before it is sent anywhere,
/// because it becomes part of an address.
/// </summary>
public static class LinodeRegions
{
    /// <summary>
    /// The fewest characters a region id may have.
    /// </summary>
    public const int MinLength = 2;

    /// <summary>
    /// The most characters a region id may have.
    /// </summary>
    public const int MaxLength = 32;

    /// <summary>
    /// The hyphen, allowed inside a region id but not at its start.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// Tells whether a region id is acceptable.
    /// </summary>
    /// <param name="region">The region id from the settings, or <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the id starts with a lower case letter, holds lower case letters, digits and hyphens
    /// only, and is within the length limits.
    /// </returns>
    public static bool IsValid(string? region)
    {
        if (string.IsNullOrEmpty(region) || region.Length is < MinLength or > MaxLength || !IsLetter(region[0]))
        {
            return false;
        }

        return region.All(character => IsLetter(character) || char.IsAsciiDigit(character) || character == Hyphen);
    }

    /// <summary>
    /// Tells whether a character is a lower case letter of the Latin alphabet.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a to z.</returns>
    private static bool IsLetter(char character)
    {
        return character is >= 'a' and <= 'z';
    }
}
