namespace DiscordHolder
{
    /// <summary>
    /// Cuts a console program's output into Discord messages: each a code block, so columns stay lined up, and each short enough to be sent.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static class OutputChunker
    {
        /// <summary>
        /// The most text one message's code block holds. Discord refuses a message over 2000 characters, and the fence around the block takes a few.
        /// </summary>
        public const int Limit = 1900;
        /// <summary>
        /// The messages a piece of output becomes, in order. Cuts fall between lines, unless one line is too long for a message by itself.
        /// Blank lines at the start and end of a message are dropped, since Discord shows them as empty space. Output that is only blank lines becomes nothing.
        /// </summary>
        public static IEnumerable<string> Split(string text)
        {
            //Three backticks in the output would close the code block early, so a zero-width space goes in to break them up
            string[] lines = text.Replace("\r\n", "\n").Replace("```", "`​``").Split('\n');
            List<string> block = [];
            int length = 0;
            foreach (string whole in lines)
            {
                string line = whole.TrimEnd();
                while (line.Length > Limit)
                {
                    if (Wrap(block) is string full)
                    {
                        yield return full;
                    }
                    block.Clear();
                    length = 0;
                    yield return Wrap([line[..Limit]])!;
                    line = line[Limit..];
                }
                if (length + line.Length + 1 > Limit)
                {
                    if (Wrap(block) is string full)
                    {
                        yield return full;
                    }
                    block.Clear();
                    length = 0;
                }
                block.Add(line);
                length += line.Length + 1;
            }
            if (Wrap(block) is string last)
            {
                yield return last;
            }
        }
        /// <summary>
        /// Lines as one code block, without the blank ones at either end.
        /// </summary>
        /// <returns>The message, or null if every line is blank</returns>
        private static string? Wrap(List<string> lines)
        {
            int first = lines.FindIndex(line => line.Length > 0);
            if (first < 0)
            {
                return null;
            }
            int last = lines.FindLastIndex(line => line.Length > 0);
            return $"```\n{string.Join('\n', lines.GetRange(first, last - first + 1))}\n```";
        }
    }
}
