using System.Text.RegularExpressions;

namespace DiscordHolder
{
    /// <summary>
    /// Turns a Markdown document into Discord messages, to be posted one after another so a channel reads as the document.
    /// Discord shows most Markdown as it is (headings, bold, lists, code), so little changes: tables, which it doesn't show, become lists,
    /// and the text is cut into messages short enough to send.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static partial class MarkdownPosts
    {
        /// <summary>
        /// The most text in one message. Discord refuses one over 2000 characters, and this leaves a little room.
        /// </summary>
        public const int Limit = 1900;
        /// <summary>
        /// The row under a table's headings, made of dashes, bars and colons: |---|:--|
        /// </summary>
        [GeneratedRegex(@"^\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?$", RegexOptions.Compiled)]
        private static partial Regex TableRule();
        /// <summary>
        /// The messages a document becomes, in order. A new message starts at each heading of the top two levels (# and ##), so a section can be linked to and read by itself,
        /// and wherever the next paragraph wouldn't fit. A paragraph or list too long for one message is cut between its lines.
        /// </summary>
        public static IReadOnlyList<string> Convert(string markdown)
        {
            List<string> messages = [];
            List<string> current = [];
            int length = 0;
            void Finish()
            {
                if (current.Count > 0)
                {
                    messages.Add(string.Join("\n\n", current));
                    current = [];
                    length = 0;
                }
            }
            foreach (string block in Blocks(markdown))
            {
                if (block.StartsWith("# ") || block.StartsWith("## "))
                {
                    Finish();
                }
                foreach (string piece in Pieces(block))
                {
                    if (length + piece.Length + 2 > Limit)
                    {
                        Finish();
                    }
                    current.Add(piece);
                    length += piece.Length + 2;
                }
            }
            Finish();
            return messages;
        }
        /// <summary>
        /// The document's paragraphs, which are what blank lines separate, with each table already turned into a list.
        /// A fenced code block is kept whole, blank lines and all, since cutting inside it would leave both halves unfenced.
        /// </summary>
        private static IEnumerable<string> Blocks(string markdown)
        {
            List<string> block = [];
            bool fenced = false;
            foreach (string whole in markdown.Replace("\r\n", "\n").Split('\n'))
            {
                string line = whole.TrimEnd();
                if (line.TrimStart().StartsWith("```"))
                {
                    fenced = !fenced;
                }
                if (line.Length == 0 && !fenced)
                {
                    if (block.Count > 0)
                    {
                        yield return string.Join('\n', WithoutTables(block));
                        block = [];
                    }
                }
                else
                {
                    block.Add(line);
                }
            }
            if (block.Count > 0)
            {
                yield return string.Join('\n', WithoutTables(block));
            }
        }
        /// <summary>
        /// A paragraph's lines, with a table in it rewritten as a list: one item for each row, its cells separated by dots.
        /// A cell that is only a number is given its column's heading, since a bare number in a list says nothing (Rank 4, Stars 2),
        /// and the first cell that isn't a number is made bold, as the name of what the row is about.
        /// </summary>
        private static List<string> WithoutTables(List<string> lines)
        {
            List<string> result = [];
            for (int i = 0; i < lines.Count; i++)
            {
                if (!(lines[i].StartsWith('|') && i + 1 < lines.Count && TableRule().IsMatch(lines[i + 1])))
                {
                    result.Add(lines[i]);
                    continue;
                }
                string[] headings = Cells(lines[i]);
                for (i += 2; i < lines.Count && lines[i].StartsWith('|'); i++)
                {
                    string[] cells = Cells(lines[i]);
                    bool named = false;
                    List<string> shown = [];
                    for (int column = 0; column < cells.Length; column++)
                    {
                        if (cells[column].Length == 0)
                        {
                            continue;
                        }
                        if (decimal.TryParse(cells[column], out _))
                        {
                            shown.Add(column < headings.Length && headings[column].Length > 0 ? $"{headings[column]} {cells[column]}" : cells[column]);
                        }
                        else if (!named)
                        {
                            shown.Add($"**{cells[column]}**");
                            named = true;
                        }
                        else
                        {
                            shown.Add(cells[column]);
                        }
                    }
                    result.Add($"- {string.Join(" · ", shown)}");
                }
                i--;
            }
            return result;
        }
        private static string[] Cells(string row)
        {
            return [.. row.Trim().Trim('|').Split('|').Select(cell => cell.Trim())];
        }
        /// <summary>
        /// A paragraph as it is if it fits in a message, or cut between its lines into parts that do. A single line longer than a message is cut where it has to be.
        /// </summary>
        private static IEnumerable<string> Pieces(string block)
        {
            if (block.Length <= Limit)
            {
                yield return block;
                yield break;
            }
            List<string> part = [];
            int length = 0;
            foreach (string whole in block.Split('\n'))
            {
                string line = whole;
                while (line.Length > Limit)
                {
                    if (part.Count > 0)
                    {
                        yield return string.Join('\n', part);
                        part = [];
                        length = 0;
                    }
                    yield return line[..Limit];
                    line = line[Limit..];
                }
                if (length + line.Length + 1 > Limit)
                {
                    yield return string.Join('\n', part);
                    part = [];
                    length = 0;
                }
                part.Add(line);
                length += line.Length + 1;
            }
            if (part.Count > 0)
            {
                yield return string.Join('\n', part);
            }
        }
    }
}
