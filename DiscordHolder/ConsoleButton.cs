namespace DiscordHolder
{
    /// <summary>
    /// A button the console program offers in place of typing: what it says, and the line that is typed into the program when it is pressed.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Name">What the button says</param>
    /// <param name="Key">The line pressing it sends, exactly as if the player had typed it</param>
    internal sealed record ConsoleButton(string Name, string Key);
}
