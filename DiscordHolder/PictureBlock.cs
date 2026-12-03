namespace DiscordHolder
{
    /// <summary>
    /// Finds the pictures in a console program's output. A picture is the lines between a line that is only [image:kind] and a line that is only [/image].
    /// The kind says how the lines are to be read: "ansi" is text to be drawn as a terminal would show it, with its colors given as ANSI escape codes (AnsiPicture),
    /// and "lanes" is a list of what is on a lane chart (LaneList), which LanePicture draws.
    /// It is for what has to keep its shape, like a chart: a phone wraps a wide code block, and makes a picture smaller to fit instead.
    /// </summary>
    /// <remarks>
    /// The format is TestMachine's, written when it is started with --discord, and TestMachine/Discord.md in EpsilonCombatEngine is its reference.
    /// Any program can write the same lines. A kind that isn't known is posted as text, markers and all.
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
        /// The kind for text with ANSI colors.
        /// </summary>
        public const string Ansi = "ansi";
        /// <summary>
        /// The kind for a list of what is on a lane chart.
        /// </summary>
        public const string Lanes = "lanes";
        /// <summary>
        /// Cuts output into the pieces it is made of, in order: text, and pictures between.
        /// </summary>
        /// <returns>Each piece: text, with no kind and no picture, or a picture's kind and lines, with no text. Text can be empty</returns>
        public static List<(string? Text, string? Kind, IReadOnlyList<string>? Picture)> Split(string output)
        {
            List<(string? Text, string? Kind, IReadOnlyList<string>? Picture)> pieces = [];
            List<string> text = [];
            List<string>? picture = null;
            string? kind = null;
            foreach (string line in output.Replace("\r\n", "\n").Split('\n'))
            {
                string trimmed = line.Trim();
                if (picture is null && KindOf(trimmed) is string started)
                {
                    pieces.Add((string.Join('\n', text), null, null));
                    text = [];
                    picture = [];
                    kind = started;
                }
                else if (picture is not null && trimmed == End)
                {
                    pieces.Add((null, kind, picture));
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
                pieces.Add((null, kind, picture));
            }
            pieces.Add((string.Join('\n', text), null, null));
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
                if (open < 0 && KindOf(trimmed) is not null)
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
        /// <returns>The kind, or null if the line doesn't start one of a kind that is known</returns>
        private static string? KindOf(string line)
        {
            string? kind = line.StartsWith(StartOpening) && line.EndsWith(']') ? line[StartOpening.Length..^1] : null;
            return kind is Ansi or Lanes ? kind : null;
        }
    }
}
