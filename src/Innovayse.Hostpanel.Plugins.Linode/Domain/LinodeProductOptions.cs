namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The product options the plugin reads on a create: <c>backups</c> (<c>enabled</c> or <c>disabled</c>) and
/// <c>booted</c> (<c>true</c> or <c>false</c>). A word is read by its exact spelling. An option the plugin does not
/// know is left alone, because the host may carry options for other uses, but a known option with another word is
/// refused, so a typo never silently buys the paid backups or leaves a server off. A known option with an empty value
/// is not set, the same as an absent one.
/// </summary>
public static class LinodeProductOptions
{
    /// <summary>
    /// The name of the option that switches the paid automatic backups on or off.
    /// </summary>
    public const string BackupsKey = "backups";

    /// <summary>
    /// The word of <see cref="BackupsKey"/> that switches the paid backups on.
    /// </summary>
    public const string BackupsOn = "enabled";

    /// <summary>
    /// The word of <see cref="BackupsKey"/> that leaves the paid backups off.
    /// </summary>
    public const string BackupsOff = "disabled";

    /// <summary>
    /// The name of the option that says whether a new instance is booted.
    /// </summary>
    public const string BootedKey = "booted";

    /// <summary>
    /// The word of <see cref="BootedKey"/> that boots the new instance.
    /// </summary>
    public const string BootedOn = "true";

    /// <summary>
    /// The word of <see cref="BootedKey"/> that leaves the new instance off.
    /// </summary>
    public const string BootedOff = "false";

    /// <summary>
    /// Reads the options the host sent with a create.
    /// </summary>
    /// <param name="options">The product options, or <see langword="null"/> when the product sets none.</param>
    /// <returns>
    /// The choice, with <see cref="LinodeInstanceOptions.Default"/> for an option that is not set, or
    /// <see langword="null"/> when a known option holds a word that is not one of its two.
    /// </returns>
    public static LinodeInstanceOptions? Parse(IReadOnlyDictionary<string, string>? options)
    {
        if (options is null)
        {
            return LinodeInstanceOptions.Default;
        }

        var defaults = LinodeInstanceOptions.Default;
        if (!TryRead(options, BackupsKey, BackupsOn, BackupsOff, defaults.BackupsEnabled, out var backups)
            || !TryRead(options, BootedKey, BootedOn, BootedOff, defaults.Booted, out var booted))
        {
            return null;
        }

        return new LinodeInstanceOptions(backups, booted);
    }

    /// <summary>
    /// Reads one two-word option.
    /// </summary>
    /// <param name="options">The product options.</param>
    /// <param name="key">The option name.</param>
    /// <param name="onWord">The word that means yes.</param>
    /// <param name="offWord">The word that means no.</param>
    /// <param name="fallback">The answer when the option is not set or holds an empty value.</param>
    /// <param name="value">The answer.</param>
    /// <returns><see langword="false"/> when the option holds a word that is neither of the two.</returns>
    private static bool TryRead(
        IReadOnlyDictionary<string, string> options,
        string key,
        string onWord,
        string offWord,
        bool fallback,
        out bool value)
    {
        value = fallback;
        if (!options.TryGetValue(key, out var word) || string.IsNullOrWhiteSpace(word))
        {
            return true;
        }

        if (word == onWord)
        {
            value = true;
            return true;
        }

        if (word == offWord)
        {
            value = false;
            return true;
        }

        return false;
    }
}
