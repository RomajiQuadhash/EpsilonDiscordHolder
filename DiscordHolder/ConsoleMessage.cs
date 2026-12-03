namespace DiscordHolder
{
    /// <summary>
    /// One message of a console program's output, as it is to be posted: text, a picture under it, and buttons under that. Any of the three can be missing.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Text">The text, already cut and fenced for Discord. Empty for none</param>
    /// <param name="Picture">A PNG image to show under the text, or null for none</param>
    /// <param name="Buttons">The buttons the program offers for its next line of input, or none</param>
    internal sealed record ConsoleMessage(string Text, byte[]? Picture, IReadOnlyList<ConsoleButton> Buttons);
}
