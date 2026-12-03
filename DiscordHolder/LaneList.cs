using System.Globalization;

namespace DiscordHolder
{
    /// <summary>
    /// A lane chart as a program lists it: lanes, each a line with a name, and on each lane marks at moments and stretches from one moment to another.
    /// It is read from the lines of a picture of the kind "lanes", and LanePicture draws it.
    /// </summary>
    /// <remarks>
    /// The lines, one thing to a line, with any space before them:
    ///   lane Brute           a lane, by name: everything after the word. The lines after it, until the next lane, are on it
    ///   mark 2 S             a mark at a moment: the moment, then what is written there. A color can follow (mark 2 S red)
    ///   band 2..13 yellow    a color behind a stretch of the lane
    ///   tint 5..9 cyan       the lane itself in a color for a stretch
    ///   faint 18..           the lane faint for a stretch
    ///   bar 2..12 red        something running beside a stretch of the lane. "cut" after the color (bar 2..18 red cut) says it was cut short,
    ///                        which is drawn at its end. Anything else there is a mark, written at its end
    /// A moment is a number, how far away it is, with 0 for now. A stretch is from..to: with nothing before the dots it began before now,
    /// and with nothing after them it has no end that is known.
    /// Marks at the same moment on the same lane are kept in the order they are listed.
    /// The list is TestMachine's, written when it is started with --describe, and TestMachine/Discord.md in EpsilonCombatEngine is its reference.
    /// The words are about a chart, so any program can list one. What a mark or a color stands for is the program's business and isn't known here.
    /// Claude written, Romaji approved
    /// </remarks>
    internal sealed class LaneList
    {
        /// <summary>
        /// A mark at a moment.
        /// </summary>
        /// <param name="At">How far away it is</param>
        /// <param name="Text">What is written there</param>
        /// <param name="Color">The name of its color, or null for the chart's own</param>
        public sealed record Mark(double At, string Text, string? Color);
        /// <summary>
        /// A stretch of a lane.
        /// </summary>
        /// <param name="From">Where it starts, or null if it began before now</param>
        /// <param name="To">Where it ends, or null if it has no end that is known</param>
        /// <param name="Color">The name of its color, or null for a kind that has none</param>
        /// <param name="EndMark">What is written at its end, or CutShort for one that was cut short, or null for nothing. Only a bar has one</param>
        public sealed record Stretch(double? From, double? To, string? Color, string? EndMark);
        /// <summary>
        /// What follows a bar's color when the bar was cut short, in place of a mark.
        /// </summary>
        public const string CutShort = "cut";
        /// <summary>
        /// One lane and what is on it.
        /// </summary>
        public sealed class Lane(string name)
        {
            public string Name { get; } = name;
            public List<Mark> Marks { get; } = [];
            public List<Stretch> Bands { get; } = [];
            public List<Stretch> Tints { get; } = [];
            public List<Stretch> Faints { get; } = [];
            public List<Stretch> Bars { get; } = [];
        }
        /// <summary>
        /// The lanes, in the order they were listed, which is the order they are drawn in, top to bottom.
        /// </summary>
        public IReadOnlyList<Lane> Lanes { get; }
        private LaneList(IReadOnlyList<Lane> lanes)
        {
            Lanes = lanes;
        }
        /// <summary>
        /// Reads a list.
        /// </summary>
        /// <exception cref="FormatException">If a line isn't one of those above. It says which, so the list can be posted as text with the reason beside it</exception>
        public static LaneList Read(IReadOnlyList<string> lines)
        {
            List<Lane> lanes = [];
            foreach (string whole in lines)
            {
                string line = whole.Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words[0] == "lane" && words.Length > 1)
                {
                    lanes.Add(new Lane(line["lane".Length..].Trim()));
                    continue;
                }
                if (lanes.Count == 0)
                {
                    throw new FormatException($"\"{line}\" comes before any lane.");
                }
                Lane lane = lanes[^1];
                switch (words[0])
                {
                    case "mark" when words.Length is 3 or 4 && Moment(words[1]) is double at:
                        lane.Marks.Add(new Mark(at, words[2], words.Length == 4 ? words[3] : null));
                        break;
                    case "band" when words.Length == 3 && StretchOf(words[1], words[2], null) is Stretch band:
                        lane.Bands.Add(band);
                        break;
                    case "tint" when words.Length == 3 && StretchOf(words[1], words[2], null) is Stretch tint:
                        lane.Tints.Add(tint);
                        break;
                    case "faint" when words.Length == 2 && StretchOf(words[1], null, null) is Stretch faint:
                        lane.Faints.Add(faint);
                        break;
                    case "bar" when words.Length is 3 or 4 && StretchOf(words[1], words[2], words.Length == 4 ? words[3] : null) is Stretch bar:
                        lane.Bars.Add(bar);
                        break;
                    default:
                        throw new FormatException($"\"{line}\" isn't a line of a lane chart.");
                }
            }
            if (lanes.Count == 0)
            {
                throw new FormatException("The lane chart has no lanes.");
            }
            return new LaneList(lanes);
        }
        /// <summary>
        /// A stretch from how it is written, from..to with either side left out.
        /// </summary>
        /// <returns>The stretch, or null if it isn't written that way, or ends before it starts</returns>
        private static Stretch? StretchOf(string written, string? color, string? endMark)
        {
            string[] ends = written.Split("..");
            if (ends.Length != 2)
            {
                return null;
            }
            double? from = ends[0].Length == 0 ? null : Moment(ends[0]);
            double? to = ends[1].Length == 0 ? null : Moment(ends[1]);
            if ((ends[0].Length > 0 && from is null) || (ends[1].Length > 0 && to is null) || from > to)
            {
                return null;
            }
            return new Stretch(from, to, color, endMark);
        }
        /// <summary>
        /// A moment from how it is written: a number that isn't below 0, since the chart starts at now.
        /// </summary>
        /// <returns>The moment, or null if it isn't one</returns>
        private static double? Moment(string written)
        {
            return double.TryParse(written, NumberStyles.Float, CultureInfo.InvariantCulture, out double moment) && double.IsFinite(moment) && moment >= 0 ? moment : null;
        }
    }
}
