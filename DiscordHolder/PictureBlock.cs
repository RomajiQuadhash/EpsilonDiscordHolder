namespace DiscordHolder
{
    /// <summary>
    /// Finds the pictures in a console program's output. A picture is the lines between a line that is only [image:ansi] and a line that is only [/image]:
    /// text to be drawn as an image, with its colors given as ANSI escape codes, as a terminal would show it.
    /// It is for what has to keep its shape, like a chart: a phone wraps a wide code block, and makes a picture smaller to fit instead.
    /// </summary>
    /// <remarks>
    /// The format is TestMachine's, written when it is started with --discord, and TestMachine/Discord.md in EpsilonCombatEngine is its reference.
    /// Any program can write the same lines. What follows the colon says how the lines are to be read, so another kind of picture can be added later
    /// without changing how they are found. A kind that isn't known is posted as text.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static class PictureBlock
    {
        /// <summary>
        /// What a line starting a picture begins with. The kind and a ] follow.
        /// </summary>
        private const string StartOpening = "[image:";
        /// <summary>
        /// The line after a picture's lines.
        /// </summary>
        private const string End = "[/image]";
        /// <summary>
        /// The kind for text with ANSI colors, the only one there is so far.
        /// </summary>
        private const string Ansi = "ansi";
        /// <summary>
        /// Cuts output into the pieces it is made of, in order: text, and pictures between.
        /// </summary>
        /// <returns>Each piece, as text or as a picture's lines, the other being null. Text can be empty</returns>
        public static List<(string? Text, IReadOnlyList<string>? Picture)> Split(string output)
        {
            List<(string? Text, IReadOnlyList<string>? Picture)> pieces = [];
            List<string> text = [];
            List<string>? picture = null;
            foreach (string line in output.Replace("\r\n", "\n").Split('\n'))
            {
                string trimmed = line.Trim();
                if (picture is null && KindOf(trimmed) == Ansi)
                {
                    pieces.Add((string.Join('\n', text), null));
                    text = [];
                    picture = [];
                }
                else if (picture is not null && trimmed == End)
                {
                    pieces.Add((null, picture));
                    picture = null;
                }
                else
                {
                    (picture ?? text).Add(line);
                }
            }
            if (picture is not null)
            {
                //The program ended, or was stopped, part of the way through one. What there is of it is still worth showing
                pieces.Add((null, picture));
            }
            pieces.Add((string.Join('\n', text), null));
            return pieces;
        }
        /// <summary>
        /// Where the last picture that has started and not ended starts in a piece of output, so that it can be left until the rest of it has come.
        /// </summary>
        /// <returns>The place of its first line's first character, or -1 if every picture in the output has ended</returns>
        public static int UnfinishedStart(string output)
        {
            int open = -1;
            int at = 0;
            foreach (string line in output.Split('\n'))
            {
                string trimmed = line.Trim();
                if (open < 0 && KindOf(trimmed) == Ansi)
                {
                    open = at;
                }
                else if (open >= 0 && trimmed == End)
                {
                    open = -1;
                }
                at += line.Length + 1;
            }
            return open;
        }
        /// <summary>
        /// The kind of picture a line starts.
        /// </summary>
        /// <returns>The kind, or null if the line doesn't start one</returns>
        private static string? KindOf(string line)
        {
            return line.StartsWith(StartOpening) && line.EndsWith(']') ? line[StartOpening.Length..^1] : null;
        }
    }
}
