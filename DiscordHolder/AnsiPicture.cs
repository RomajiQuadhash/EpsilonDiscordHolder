using SkiaSharp;
using System.Text;
using System.Text.RegularExpressions;

namespace DiscordHolder
{
    /// <summary>
    /// Draws lines of console text as a PNG image, the way a dark terminal would show them: light characters in Consolas on a dark background,
    /// every character the same width so columns line up, with the colors the text's ANSI escape codes ask for.
    /// </summary>
    /// <remarks>
    /// Only the escape codes that set colors are read: ESC [ numbers m, where each number is a color code from the ANSI standard, named below.
    /// They say which color, and have nothing to do with where or how big anything in the text is. Any other escape code is dropped.
    /// The colors are those of Windows Terminal's default scheme, Campbell.
    /// Consolas comes with Windows. Where it is missing the system's default font is used, and the columns still line up,
    /// since each character is drawn in a cell of its own.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static partial class AnsiPicture
    {
        private const string FontFamily = "Consolas";
        /// <summary>
        /// The characters' size, in pixels. Twice what reads well, since Discord shows a wide picture at about half its size, and a phone at less.
        /// </summary>
        private const float FontSize = 28;
        /// <summary>
        /// The space around the text, in pixels.
        /// </summary>
        private const int Padding = 24;
        /// <summary>
        /// The fewest columns a picture is wide. Discord shows a narrow picture at its full size, so a few short lines by themselves would come out huge.
        /// </summary>
        private const int FewestColumns = 60;
        private static readonly SKColor Background = new(0x0C, 0x0C, 0x0C);
        private static readonly SKColor Foreground = new(0xCC, 0xCC, 0xCC);
        /// <summary>
        /// The 16 ANSI colors: black, red, green, yellow, blue, magenta, cyan, white, and then the bright ones in the same order.
        /// </summary>
        private static readonly SKColor[] Palette =
        [
            new(0x0C, 0x0C, 0x0C), new(0xC5, 0x0F, 0x1F), new(0x13, 0xA1, 0x0E), new(0xC1, 0x9C, 0x00),
            new(0x00, 0x37, 0xDA), new(0x88, 0x17, 0x98), new(0x3A, 0x96, 0xDD), new(0xCC, 0xCC, 0xCC),
            new(0x76, 0x76, 0x76), new(0xE7, 0x48, 0x56), new(0x16, 0xC6, 0x0C), new(0xF9, 0xF1, 0xA5),
            new(0x3B, 0x78, 0xFF), new(0xB4, 0x00, 0x9E), new(0x61, 0xD6, 0xD6), new(0xF2, 0xF2, 0xF2),
        ];
        /// <summary>
        /// The color code for going back to no colors, for the characters and for what is behind them.
        /// </summary>
        private const int NoColors = 0;
        /// <summary>
        /// The color code of the first color, black, for the characters. The other seven follow it in the palette's order: 30 to 37.
        /// </summary>
        private const int FirstTextColor = 30;
        /// <summary>
        /// The color code of the first color, black, for what is behind the characters: 40 to 47.
        /// </summary>
        private const int FirstBackgroundColor = 40;
        /// <summary>
        /// The color code for the characters' own color again, leaving what is behind them as it is.
        /// </summary>
        private const int OwnTextColor = 39;
        /// <summary>
        /// The color code for the background's own color again, leaving the characters as they are.
        /// </summary>
        private const int OwnBackgroundColor = 49;
        /// <summary>
        /// How much higher a bright color's code is than the same color's normal one: 90 to 97 for the characters and 100 to 107 behind them.
        /// </summary>
        private const int BrightStep = 60;
        /// <summary>
        /// How many colors there are of each kind, normal and bright. The palette holds the normal ones and then the bright ones.
        /// </summary>
        private const int ColorsOfAKind = 8;
        /// <summary>
        /// Any escape code that starts with ESC [. The first group is its numbers and the second the letter that says what it is: m for colors.
        /// </summary>
        private static readonly Regex Code = ColorCodeFinder();
        /// <summary>
        /// One character and its colors, null for the picture's own.
        /// </summary>
        private readonly record struct Cell(string Character, SKColor? Text, SKColor? Behind);
        /// <summary>
        /// Draws the lines. Blank lines at the top and bottom are left off, and so is the space every line starts with, since the picture has its own edge.
        /// </summary>
        /// <returns>The image as a PNG file's bytes, or null if there is nothing to draw</returns>
        public static byte[]? Draw(IReadOnlyList<string> lines)
        {
            List<List<Cell>> rows = Read(lines);
            int first = rows.FindIndex(row => row.Any(cell => !IsBlank(cell)));
            if (first < 0)
            {
                return null;
            }
            int last = rows.FindLastIndex(row => row.Any(cell => !IsBlank(cell)));
            rows = rows.GetRange(first, last - first + 1);
            int indent = rows.Where(row => row.Any(cell => !IsBlank(cell))).Min(row => row.FindIndex(cell => !IsBlank(cell)));
            rows = [.. rows.Select(row => row.Skip(indent).ToList())];
            int columns = Math.Max(FewestColumns, rows.Max(row => row.Count));

            using SKTypeface typeface = SKTypeface.FromFamilyName(FontFamily);
            using SKFont font = new(typeface, FontSize) { Edging = SKFontEdging.Antialias };
            //Whole pixels, so that backgrounds of neighboring cells meet with no line between them
            int cellWidth = (int)Math.Ceiling(font.MeasureText("M"));
            SKFontMetrics metrics = font.Metrics;
            int cellHeight = (int)Math.Ceiling(metrics.Descent - metrics.Ascent + metrics.Leading);
            using SKBitmap bitmap = new(columns * cellWidth + Padding * 2, rows.Count * cellHeight + Padding * 2);
            using SKCanvas canvas = new(bitmap);
            canvas.Clear(Background);
            using SKPaint paint = new() { IsAntialias = true };
            for (int row = 0; row < rows.Count; row++)
            {
                int top = Padding + row * cellHeight;
                for (int column = 0; column < rows[row].Count; column++)
                {
                    Cell cell = rows[row][column];
                    int left = Padding + column * cellWidth;
                    if (cell.Behind is SKColor behind)
                    {
                        paint.Color = behind;
                        canvas.DrawRect(left, top, cellWidth, cellHeight, paint);
                    }
                    if (cell.Character != " ")
                    {
                        paint.Color = cell.Text ?? Foreground;
                        canvas.DrawText(cell.Character, left, top - metrics.Ascent, SKTextAlign.Left, font, paint);
                    }
                }
            }
            using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        /// <summary>
        /// The lines without their escape codes and without anything else a picture can't show. It is what is posted if a picture can't be drawn.
        /// </summary>
        public static string Plain(IReadOnlyList<string> lines)
        {
            return string.Join('\n', lines.Select(line => Code.Replace(line, "").Replace("\u001b", "")));
        }
        private static bool IsBlank(Cell cell) => cell.Character == " " && cell.Behind is null;
        /// <summary>
        /// Lines as rows of characters, each with the colors in force where it stands. Colors carry on from one line to the next until they are changed, as in a terminal.
        /// </summary>
        private static List<List<Cell>> Read(IReadOnlyList<string> lines)
        {
            List<List<Cell>> rows = [];
            SKColor? text = null;
            SKColor? behind = null;
            foreach (string line in lines)
            {
                List<Cell> row = [];
                int at = 0;
                foreach (Match escape in Code.Matches(line))
                {
                    Add(row, line[at..escape.Index], text, behind);
                    at = escape.Index + escape.Length;
                    if (escape.Groups[2].Value == "m")
                    {
                        //Each number in the escape code is one color code. None at all means back to no colors
                        foreach (string part in escape.Groups[1].Value.Split(';'))
                        {
                            int colorCode = int.TryParse(part, out int parsed) ? parsed : NoColors;
                            if (colorCode == NoColors)
                            {
                                text = null;
                                behind = null;
                            }
                            else if (colorCode == OwnTextColor)
                            {
                                text = null;
                            }
                            else if (colorCode == OwnBackgroundColor)
                            {
                                behind = null;
                            }
                            else if (ColorOf(colorCode, FirstTextColor) is SKColor forText)
                            {
                                text = forText;
                            }
                            else if (ColorOf(colorCode, FirstBackgroundColor) is SKColor forBehind)
                            {
                                behind = forBehind;
                            }
                        }
                    }
                }
                Add(row, line[at..], text, behind);
                //Space at the end of a line with no color behind it is nothing to draw, and would only make the picture wider
                while (row.Count > 0 && IsBlank(row[^1]))
                {
                    row.RemoveAt(row.Count - 1);
                }
                rows.Add(row);
            }
            return rows;
        }
        /// <summary>
        /// The color a color code stands for, as one of the eight that start at a first code, or one of the eight bright ones that start BrightStep above it.
        /// </summary>
        /// <param name="first">FirstTextColor or FirstBackgroundColor, for which of the two the code is being read as</param>
        /// <returns>The color, or null if the code isn't one of those sixteen</returns>
        private static SKColor? ColorOf(int colorCode, int first)
        {
            int normal = colorCode - first;
            int bright = normal - BrightStep;
            return normal is >= 0 and < ColorsOfAKind ? Palette[normal]
                : bright is >= 0 and < ColorsOfAKind ? Palette[ColorsOfAKind + bright]
                : null;
        }
        /// <summary>
        /// Adds text to a row, a cell for each character. A character that takes two chars (an emoji, say) is still one cell.
        /// </summary>
        private static void Add(List<Cell> row, string text, SKColor? color, SKColor? behind)
        {
            foreach (Rune rune in text.EnumerateRunes())
            {
                if (rune.Value == '\t')
                {
                    row.Add(new Cell(" ", color, behind));
                }
                else if (!Rune.IsControl(rune))
                {
                    row.Add(new Cell(rune.ToString(), color, behind));
                }
            }
        }

        [GeneratedRegex(@"\u001b\[([0-9;?]*)([A-Za-z])", RegexOptions.Compiled)]
        private static partial Regex ColorCodeFinder();
    }
}
