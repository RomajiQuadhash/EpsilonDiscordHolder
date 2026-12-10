using System.Text.RegularExpressions;

namespace DiscordHolder
{
    /// <summary>
    /// Finds the button lines in a console program's output. A button line is a line made of nothing but buttons, each [name|key], with single spaces between:
    /// [Quick Shot|1] [Heavy Blow|2]. The program writes one just before it waits for a line of input.
    /// </summary>
    /// <remarks>
    /// The format is TestMachine's, written when it is started with --discord, and TestMachine/Discord.md in EpsilonCombatEngine is its reference.
    /// Any program can write the same lines. One that doesn't is posted as before, since no ordinary line looks like this.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static partial class ButtonLine
    {
        /// <summary>
        /// A whole line of buttons. Neither a name nor a key holds [, ] or |, so nothing else can be taken for one.
        /// </summary>
        [GeneratedRegex(@"^(\[[^\[\]|]+\|[^\[\]|]+\])( \[[^\[\]|]+\|[^\[\]|]+\])*$", RegexOptions.Compiled)]
        private static partial Regex Whole();

        [GeneratedRegex(@"\[([^\[\]|]+)\|([^\[\]|]+)\]", RegexOptions.Compiled)]
        private static partial Regex One();
        /// <summary>
        /// Takes the button lines out of a piece of output.
        /// </summary>
        /// <param name="buttons">The buttons of the last button line, in its order, or none. Earlier lines were for prompts already answered, so they are dropped</param>
        /// <returns>The output without its button lines</returns>
        public static string Extract(string text, out IReadOnlyList<ConsoleButton> buttons)
        {
            buttons = [];
            List<string> kept = [];
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (Whole().IsMatch(line))
                {
                    buttons = [.. One().Matches(line).Select(match => new ConsoleButton(match.Groups[1].Value.Trim(), match.Groups[2].Value.Trim()))];
                }
                else
                {
                    kept.Add(line);
                }
            }
            return string.Join('\n', kept);
        }
    }
}
