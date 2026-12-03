using SkiaSharp;
using System.Globalization;
using System.Text;

namespace DiscordHolder
{
    /// <summary>
    /// Draws a lane chart (LaneList) as a PNG image, like a subway map: each lane a line with its name in front, time running left to right from now,
    /// and a stop wherever something is listed. Above the lanes is how far away each stop is.
    /// On a lane: a mark is written in a box on the line, a band is a color behind the line, a tint is the line in a color, a faint stretch is the line dashed and dim,
    /// and a bar is a long flat shape beside the lane, above it, or below it when it overlaps one already above. Its ends slant, with its longer side toward the lane,
    /// as /===\ above and \===/ below are in a chart in characters, so that it isn't taken for a band, which is about the lane itself.
    /// A bar that was cut short ends in a point, with three more facing it from the right, above and below, and the space between the four is an X, as tall as the bar and a little wider.
    /// </summary>
    /// <remarks>
    /// Where things go across the picture is worked out here, and it is to scale as far as that leaves it readable:
    /// - The same moment is at the same place in every lane, with a faint line down the picture through it.
    /// - The time between two stops is drawn to one scale for the whole picture, chosen so that the picture is about as wide as Discord shows one.
    /// - Two stops are never nearer than NearestStops, however little time is between them, so their marks don't run together.
    /// - The times above the lanes have to be readable. Each goes in the row nearest the lanes if it fits there after the one before it, and in a second row above if not.
    ///   If one fits in neither, or the faint line down from one in the second row would run through or close by a time in the first,
    ///   the stops are drawn again with the nearest two can be a little further apart, and again, up to FurthestNearest, until the times can be read.
    ///   These two are the only ways it is not to scale, and the second only happens when stops are very close together.
    /// - No gap is longer than LongestGap. The scale is made smaller until the longest one fits, so one long wait can't make the picture wide.
    /// - If there are more stops than fit in the widest picture, the furthest away are left off, and "..." says so.
    /// What a mark or a color stands for isn't known here. The program that listed the chart writes its own key, which is posted as text.
    /// Every size is in pixels, and twice what reads well, since Discord shows a wide picture at about half its size.
    /// The file is in the order the work is done, and Draw is the whole of it in a few lines:
    /// - The sizes and colors, then what the steps hand to each other, then what measuring comes to: every piece of the picture with its place.
    /// - Measuring (Measure): which moments are stops, where each is across, which row each time is in, where the lanes are down, and then each lane's pieces.
    /// - Painting (Paint): the pieces, back to front. It decides nothing about where things go.
    /// Claude written, Romaji approved after some additions and reworks
    /// </remarks>
    internal static class LanePicture
    {
        private const string FontFamily = "Consolas";
        /// <summary>
        /// The size of every character: names, times and marks.
        /// </summary>
        private const float FontSize = 28;
        /// <summary>
        /// The space around the whole chart.
        /// </summary>
        private const float Padding = 28;
        /// <summary>
        /// The space between the names and where the lanes start.
        /// </summary>
        private const float NameGap = 24;
        /// <summary>
        /// How much of a lane is drawn before its first stop, which is now, and after its last.
        /// </summary>
        private const float LaneLead = 28;
        /// <summary>
        /// The nearest two stops are drawn, edge to edge, when nothing asks for more: enough that the boxes of two stops' marks are seen to be two.
        /// </summary>
        private const float NearestStops = 8;
        /// <summary>
        /// The longest a gap between two stops is drawn.
        /// </summary>
        private const float LongestGap = 520;
        /// <summary>
        /// The furthest apart the nearest two stops are made for the sake of the times above the lanes. Past this the times are left as they come out.
        /// </summary>
        private const float FurthestNearest = 48;
        /// <summary>
        /// How much further apart the nearest two stops are made each time the times above the lanes still can't be read.
        /// </summary>
        private const float NearestStep = 2;
        /// <summary>
        /// How near the faint line down from a time in the second row can pass a time in the first before it counts as running into it.
        /// </summary>
        private const float GuideClear = 3;
        /// <summary>
        /// How wide the stops and the gaps between them are made together, when the times allow it. With the names in front it comes to about what Discord shows at half size.
        /// </summary>
        private const float ChartWidth = 1150;
        /// <summary>
        /// The widest the stops and gaps can be together. Past this the furthest stops are left off.
        /// </summary>
        private const float WidestChart = 2200;
        /// <summary>
        /// The narrowest a picture is. Discord shows a narrow picture at its full size, so a short chart by itself would come out huge.
        /// </summary>
        private const float NarrowestPicture = 1000;
        /// <summary>
        /// The height of a row of times above the lanes. There are two rows when the times of stops close together wouldn't fit side by side in one.
        /// </summary>
        private const float TimesHeight = 36;
        /// <summary>
        /// The height of a lane: its line, and the band and marks on it.
        /// </summary>
        private const float LaneHeight = 46;
        /// <summary>
        /// The space between one lane, with its bars, and the next.
        /// </summary>
        private const float LaneGap = 22;
        /// <summary>
        /// How thick a lane's line is.
        /// </summary>
        private const float LineThickness = 4;
        /// <summary>
        /// How long the dashes of a faint stretch are, and the spaces between them.
        /// </summary>
        private const float DashLength = 10;
        /// <summary>
        /// How tall a band is, behind the lane's line.
        /// </summary>
        private const float BandHeight = 38;
        /// <summary>
        /// How thick a bar is.
        /// </summary>
        private const float BarThickness = 14;
        /// <summary>
        /// How far a bar's slanted end leans: how much shorter its side away from the lane is than its side toward it, at each end.
        /// </summary>
        private const float BarSlant = 12;
        /// <summary>
        /// How far apart bars are, from the middle of one to the middle of the next, and the first from the edge of its lane.
        /// </summary>
        private const float BarStep = 20;
        /// <summary>
        /// The shortest a bar is drawn, so one that starts and ends at the same stop can still be seen.
        /// </summary>
        private const float ShortestBar = 32;
        /// <summary>
        /// The space between two facing points of the four that a bar which was cut short ends in. The moment it was cut is in the middle of it.
        /// </summary>
        private const float CutGap = 5;
        /// <summary>
        /// How long the two of those points on the bar's own line are, from flat side to tip, which is also half the length of the flat side: half the bar's thickness,
        /// so they are as tall as the bar. The two above and below are shorter by half the gap, so that they end at the bar's edges.
        /// </summary>
        private const float CutPoint = BarThickness / 2;
        /// <summary>
        /// The space inside a mark's box, left and right of what is written in it.
        /// </summary>
        private const float BoxPadding = 5;
        /// <summary>
        /// How tall a mark's box is.
        /// </summary>
        private const float BoxHeight = 38;
        /// <summary>
        /// How round the corners of boxes and bands are.
        /// </summary>
        private const float Rounding = 8;
        /// <summary>
        /// How thick the edge of a mark's box is, and the faint lines down through the stops.
        /// </summary>
        private const float ThinLine = 2;
        /// <summary>
        /// The least space between two times written in the same row above the lanes, and between the times and the lanes.
        /// A time that would be nearer to the one before it goes in the row above, and is left out if it doesn't fit there either.
        /// </summary>
        private const float TimesApart = 12;
        /// <summary>
        /// How much of a band's color shows, out of 255. The rest is the background, so the line and the marks stand out on it.
        /// </summary>
        private const byte BandStrength = 150;
        /// <summary>
        /// How many times the scale is narrowed down when looking for the one that makes the chart ChartWidth wide. Each halves what is left, so this is far more than enough.
        /// </summary>
        private const int ScaleSearches = 40;
        private static readonly SKColor Background = new(0x0C, 0x0C, 0x0C);
        private static readonly SKColor Text = new(0xCC, 0xCC, 0xCC);
        private static readonly SKColor Line = new(0x8A, 0x8A, 0x8A);
        private static readonly SKColor Faint = new(0x55, 0x55, 0x55);
        private static readonly SKColor Guide = new(0x26, 0x26, 0x26);
        private static readonly SKColor Box = new(0x1E, 0x1E, 0x1E);
        private static readonly SKColor Bright = new(0xF2, 0xF2, 0xF2);
        /// <summary>
        /// The colors a list can name. A name that isn't here is drawn in the chart's own bright color, since a chart with one wrong color is better than none.
        /// </summary>
        private static readonly Dictionary<string, SKColor> Colors = new(StringComparer.OrdinalIgnoreCase)
        {
            ["red"] = new(0xE7, 0x48, 0x56),
            ["yellow"] = new(0xE0, 0xB4, 0x10),
            ["green"] = new(0x16, 0xC6, 0x0C),
            ["cyan"] = new(0x61, 0xD6, 0xD6),
            ["blue"] = new(0x3B, 0x78, 0xFF),
            ["magenta"] = new(0xD0, 0x3C, 0xC0),
            ["white"] = new(0xF2, 0xF2, 0xF2),
            ["gray"] = new(0x76, 0x76, 0x76),
        };
        /// <summary>
        /// What is written where the lanes end when the furthest stops were left off.
        /// </summary>
        private const string More = "...";

        //What the three steps hand to each other. Draw reads them in order.

        /// <summary>
        /// A stop before it has a place: a moment something is listed at, and how much room its marks take.
        /// </summary>
        /// <param name="Time">How far away it is</param>
        /// <param name="Left">How far its marks' boxes reach to the left of the moment itself, or 0 if no lane has a mark here</param>
        /// <param name="Right">How far they reach to the right of it, or 0 if no lane has a mark here</param>
        private readonly record struct Reach(double Time, float Left, float Right);
        /// <summary>
        /// Where a stop is across the picture.
        /// </summary>
        /// <param name="Time">How far away it is</param>
        /// <param name="At">The middle of the first character of its marks, which is where the moment itself is</param>
        /// <param name="Left">The left edge of its marks' boxes, or At if no lane has a mark here</param>
        /// <param name="Right">The right edge of its marks' boxes, or At if no lane has a mark here</param>
        private readonly record struct Stop(double Time, float At, float Left, float Right);
        /// <summary>
        /// A stop's time as it is written above the lanes, and which row it is in.
        /// </summary>
        /// <param name="Width">How wide the writing is</param>
        /// <param name="Row">0 for the row nearest the lanes, 1 for the one above it</param>
        private readonly record struct TimeLabel(Stop Stop, string Label, float Width, int Row);
        /// <summary>
        /// Everything that is settled across the picture: the stops, and where the lanes start and end.
        /// </summary>
        /// <param name="Stops">The stops that are drawn, nearest first</param>
        /// <param name="LaneLeft">Where the lanes start, which is where a stretch that began before now starts</param>
        /// <param name="LaneRight">Where the lanes end, which is where a stretch with no end, or with its end past the last stop, ends</param>
        private sealed record Across(List<Stop> Stops, float LaneLeft, float LaneRight)
        {
            /// <summary>
            /// Where a moment is.
            /// </summary>
            /// <returns>Its stop, or null if it is past the last stop drawn</returns>
            public Stop? StopAt(double time)
            {
                foreach (Stop stop in Stops)
                {
                    if (stop.Time == time)
                    {
                        return stop;
                    }
                }
                return null;
            }
        }
        /// <summary>
        /// A bar with its two ends across the picture, before it has a row.
        /// </summary>
        private readonly record struct BarSpan(float Left, float Right, LaneList.Stretch Bar);

        //What measuring comes to: every piece of the picture with its place and its color. Painting needs nothing else.

        /// <summary>
        /// The whole picture, measured.
        /// </summary>
        /// <param name="Guides">The faint line down through each stop</param>
        /// <param name="GuideBottom">Where every one of those lines ends</param>
        /// <param name="Times">The times above the lanes</param>
        /// <param name="MoreStops">The writing that says the furthest stops were left off, or null if none were</param>
        /// <param name="Lanes">The lanes, top to bottom</param>
        private sealed record Chart(float Width, float Height, List<GuidePlace> Guides, float GuideBottom, List<TextPlace> Times, TextPlace? MoreStops, List<LanePlace> Lanes);
        /// <summary>
        /// A faint line down through a stop.
        /// </summary>
        /// <param name="At">Where it is across the picture</param>
        /// <param name="Top">Where it starts, which is under the stop's time</param>
        private readonly record struct GuidePlace(float At, float Top);
        /// <summary>
        /// A piece of writing.
        /// </summary>
        /// <param name="Left">Where it starts</param>
        /// <param name="Middle">The height it is centered on</param>
        private readonly record struct TextPlace(string Text, float Left, float Middle);
        /// <summary>
        /// A lane and everything on it.
        /// </summary>
        /// <param name="Middle">The height of its line</param>
        /// <param name="Line">Its line, in pieces, left to right</param>
        /// <param name="Bars">Its bars, in the order they are painted</param>
        /// <param name="Boxes">The boxes of its marks, one for each stop it has marks at</param>
        private sealed record LanePlace(TextPlace Name, float Middle, List<BandPlace> Bands, List<LinePiece> Line, List<BarPlace> Bars, List<BoxPlace> Boxes);
        /// <summary>
        /// A color behind a stretch of a lane.
        /// </summary>
        private readonly record struct BandPlace(float Left, float Right, SKColor Color);
        /// <summary>
        /// A piece of a lane's line that is the same all along.
        /// </summary>
        /// <param name="Dashed">True for a faint stretch</param>
        private readonly record struct LinePiece(float Left, float Right, SKColor Color, bool Dashed);
        /// <summary>
        /// A bar beside a lane.
        /// </summary>
        /// <param name="Left">Where it starts</param>
        /// <param name="Right">Where it ends: the tip of its point if it was cut short</param>
        /// <param name="Middle">The height of its middle</param>
        /// <param name="Toward">The height of its edge toward the lane, which is its whole length</param>
        /// <param name="Away">The height of its edge away from the lane, which is shorter by the slants</param>
        /// <param name="StartSlant">How far its start leans, or 0 for a straight one</param>
        /// <param name="EndSlant">How far its end leans, or 0 for a straight one</param>
        /// <param name="CutShort">True if it ends in the X of one that was cut short</param>
        /// <param name="EndMark">What is written at its end, or null for nothing</param>
        private readonly record struct BarPlace(float Left, float Right, float Middle, float Toward, float Away, float StartSlant, float EndSlant, bool CutShort, SKColor Color, TextPlace? EndMark);
        /// <summary>
        /// The box of the marks at one stop on one lane.
        /// </summary>
        /// <param name="Characters">What is written in it, a character at a time</param>
        private sealed record BoxPlace(float Left, float Right, List<CharacterPlace> Characters);
        /// <summary>
        /// One character of a mark.
        /// </summary>
        /// <param name="Left">Where it starts</param>
        private readonly record struct CharacterPlace(string Text, float Left, SKColor Color);
        /// <summary>
        /// What painting is done with.
        /// </summary>
        /// <param name="Fill">Paints shapes and writing. Its color is set before each use</param>
        /// <param name="Stroke">Paints lines. Its color and thickness are set before each use</param>
        /// <param name="Dashes">What makes a line dashed</param>
        /// <param name="Font">The font of names and times</param>
        /// <param name="MarkFont">The font of marks</param>
        private sealed record Tools(SKCanvas Canvas, SKPaint Fill, SKPaint Stroke, SKPathEffect Dashes, SKFont Font, SKFont MarkFont);

        /// <summary>
        /// Draws a chart.
        /// </summary>
        /// <returns>The image as a PNG file's bytes</returns>
        public static byte[] Draw(LaneList list)
        {
            using SKTypeface plain = SKTypeface.FromFamilyName(FontFamily);
            using SKTypeface bold = SKTypeface.FromFamilyName(FontFamily, SKFontStyle.Bold);
            using SKFont font = new(plain, FontSize) { Edging = SKFontEdging.Antialias };
            using SKFont markFont = new(bold, FontSize) { Edging = SKFontEdging.Antialias };
            Chart chart = Measure(list, font, markFont);
            return Paint(chart, font, markFont);
        }

        //Measuring, in the order it happens. Nothing from here to Paint draws anything.

        /// <summary>
        /// Works out where everything in the picture goes: first what the stops are, then where they are across, then where the lanes are down, then each lane's pieces.
        /// </summary>
        private static Chart Measure(LaneList list, SKFont font, SKFont markFont)
        {
            float cell = (float)Math.Ceiling(markFont.MeasureText("M"));
            List<Dictionary<double, List<LaneList.Mark>>> marks = MarksByMoment(list);
            List<Reach> reaches = Reaches(list, marks, cell);

            float nameWidth = list.Lanes.Max(lane => font.MeasureText(lane.Name));
            float laneLeft = Padding + nameWidth + NameGap;
            Across across = PlaceStops(reaches, laneLeft, font, out List<TimeLabel> times, out bool cut);

            List<List<List<BarSpan>>> barRows = [];
            foreach (LaneList.Lane lane in list.Lanes)
            {
                barRows.Add(BarRows(lane, across));
            }
            int timeRows = times.Max(time => time.Row) + 1;
            float lanesTop = Padding + timeRows * TimesHeight + TimesApart;
            List<float> middles = LaneMiddles(barRows, lanesTop, out float height);

            //The middle of a row of times. Row 0 is the one nearest the lanes
            float RowMiddle(int row) => lanesTop - TimesApart - row * TimesHeight - TimesHeight / 2;
            List<GuidePlace> guides = [];
            foreach (Stop stop in across.Stops)
            {
                //It starts under the stop's time, or under the nearest row if its time was left out
                int row = 0;
                foreach (TimeLabel time in times)
                {
                    if (time.Stop == stop)
                    {
                        row = time.Row;
                        break;
                    }
                }
                guides.Add(new GuidePlace(stop.At, lanesTop - TimesApart - row * TimesHeight));
            }
            List<TextPlace> timePlaces = [];
            foreach (TimeLabel time in times)
            {
                timePlaces.Add(new TextPlace(time.Label, time.Stop.At - time.Width / 2, RowMiddle(time.Row)));
            }
            TextPlace? moreStops = cut ? new TextPlace(More, across.LaneRight - font.MeasureText(More), RowMiddle(0)) : null;
            List<LanePlace> lanes = [];
            for (int i = 0; i < list.Lanes.Count; i++)
            {
                lanes.Add(MeasureLane(list.Lanes[i], marks[i], barRows[i], middles[i], across, cell, markFont));
            }
            return new Chart(across.LaneRight + Padding, height, guides, height - Padding, timePlaces, moreStops, lanes);
        }
        /// <summary>
        /// Sorts each lane's marks by the moment they are at.
        /// </summary>
        /// <returns>For each lane, in the list's order, the marks at each moment, in the order they were listed</returns>
        private static List<Dictionary<double, List<LaneList.Mark>>> MarksByMoment(LaneList list)
        {
            List<Dictionary<double, List<LaneList.Mark>>> marks = [];
            foreach (LaneList.Lane lane in list.Lanes)
            {
                Dictionary<double, List<LaneList.Mark>> byMoment = [];
                foreach (LaneList.Mark mark in lane.Marks)
                {
                    if (!byMoment.TryGetValue(mark.At, out List<LaneList.Mark>? here))
                    {
                        byMoment[mark.At] = here = [];
                    }
                    here.Add(mark);
                }
                marks.Add(byMoment);
            }
            return marks;
        }
        /// <summary>
        /// Finds every moment that something is listed at, each of which is a stop, and how much room each stop's marks take.
        /// </summary>
        /// <param name="marks">Each lane's marks, by moment (MarksByMoment)</param>
        /// <param name="cell">How wide one character of a mark is</param>
        /// <returns>The stops, nearest first. The room is that of the lane with the most written at the moment, and the first character is on the moment itself.
        /// Now is always the first, whether or not anything is listed at it</returns>
        private static List<Reach> Reaches(LaneList list, List<Dictionary<double, List<LaneList.Mark>>> marks, float cell)
        {
            SortedSet<double> moments = [0];
            foreach (LaneList.Lane lane in list.Lanes)
            {
                foreach (LaneList.Mark mark in lane.Marks)
                {
                    moments.Add(mark.At);
                }
                foreach (LaneList.Stretch stretch in lane.Bands.Concat(lane.Tints).Concat(lane.Faints).Concat(lane.Bars))
                {
                    if (stretch.From is double start)
                    {
                        moments.Add(start);
                    }
                    if (stretch.To is double end)
                    {
                        moments.Add(end);
                    }
                }
            }
            List<Reach> reaches = [];
            foreach (double time in moments)
            {
                int most = 0;
                foreach (Dictionary<double, List<LaneList.Mark>> lane in marks)
                {
                    if (lane.TryGetValue(time, out List<LaneList.Mark>? here))
                    {
                        most = Math.Max(most, Characters(here));
                    }
                }
                reaches.Add(most == 0 ? new Reach(time, 0f, 0f) : new Reach(time, cell / 2 + BoxPadding, most * cell - cell / 2 + BoxPadding));
            }
            return reaches;
        }
        /// <summary>
        /// Gives every stop its place across the picture, and every time its row above the lanes.
        /// It is to scale, unless the times can't be read that way, and then with the nearest stops a little further apart, as little as does it.
        /// </summary>
        /// <param name="laneLeft">Where the lanes start</param>
        /// <param name="times">The times that have a place above the lanes</param>
        /// <param name="cut">True if the furthest stops didn't fit and were left off</param>
        private static Across PlaceStops(List<Reach> reaches, float laneLeft, SKFont font, out List<TimeLabel> times, out bool cut)
        {
            float nearest = NearestStops;
            List<Stop> stops;
            while (true)
            {
                stops = Layout(reaches, laneLeft, nearest, out cut);
                times = Times(stops, font, out bool crowded);
                if (!crowded || nearest >= FurthestNearest)
                {
                    break;
                }
                nearest += NearestStep;
            }
            float laneRight = Math.Max(stops[^1].Right + LaneLead + (cut ? font.MeasureText(More) : 0), NarrowestPicture - Padding);
            return new Across(stops, laneLeft, laneRight);
        }
        /// <summary>
        /// Gives every stop its place across the picture, for one choice of how near two stops can be.
        /// </summary>
        /// <param name="reaches">Every stop, nearest first (Reaches)</param>
        /// <param name="laneLeft">Where the lanes start</param>
        /// <param name="nearest">The nearest two stops are drawn, edge to edge</param>
        /// <param name="cut">True if the furthest stops didn't fit and were left off</param>
        /// <returns>The stops, nearest first. Now is always the first, whether or not anything is listed at it</returns>
        private static List<Stop> Layout(List<Reach> reaches, float laneLeft, float nearest, out bool cut)
        {
            //The room the stops' marks take together, which is the same whatever the scale
            float marksWidth = 0;
            foreach (Reach reach in reaches)
            {
                marksWidth += reach.Left + reach.Right;
            }
            //Leave off the furthest stop, with its marks and the gap before it, until the rest fit at their nearest
            int count = reaches.Count;
            while (count > 1 && marksWidth + (count - 1) * nearest > WidestChart)
            {
                count--;
                marksWidth -= reaches[count].Left + reaches[count].Right;
            }
            cut = count < reaches.Count;
            List<double> gaps = [];
            for (int i = 1; i < count; i++)
            {
                gaps.Add(reaches[i].Time - reaches[i - 1].Time);
            }
            //The scale, in pixels for each unit of time: the largest that keeps the longest gap within LongestGap and the whole within ChartWidth.
            //A gap can't be drawn shorter than the nearest, so with many stops close together the chart is wider than ChartWidth whatever the scale
            double scale = 0;
            if (gaps.Count > 0)
            {
                float room = ChartWidth - marksWidth;
                double Width(double at) => gaps.Sum(gap => Math.Max(gap * at, nearest));
                double high = LongestGap / gaps.Max();
                double low = 0;
                if (Width(high) <= room)
                {
                    low = high;
                }
                for (int i = 0; i < ScaleSearches && low < high; i++)
                {
                    double middle = (low + high) / 2;
                    if (Width(middle) <= room)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }
                scale = low;
            }
            //Left to right: each stop is past the one before it by that one's marks, the gap, and its own marks
            List<Stop> stops = [];
            float at = laneLeft + LaneLead + reaches[0].Left;
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    at += reaches[i - 1].Right + (float)Math.Max(gaps[i - 1] * scale, nearest) + reaches[i].Left;
                }
                stops.Add(new Stop(reaches[i].Time, at, at - reaches[i].Left, at + reaches[i].Right));
            }
            return stops;
        }
        /// <summary>
        /// Gives each stop's time its place above the lanes: in the row nearest the lanes if it fits there after the one before it, or else in the row above.
        /// </summary>
        /// <param name="crowded">True if the times can't all be read: one fits in neither row and is left out,
        /// or the faint line down from one in the second row runs through or close by one in the first</param>
        /// <returns>Each time that has a place</returns>
        /// <remarks>Romaji added shortcutting</remarks>
        private static List<TimeLabel> Times(List<Stop> stops, SKFont font, out bool crowded)
        {
            List<TimeLabel> times = [];
            float[] rowEnds = [float.NegativeInfinity, float.NegativeInfinity];
            crowded = false;
            foreach (Stop stop in stops)
            {
                string label = stop.Time == 0 ? "now" : stop.Time.ToString("0.##", CultureInfo.CurrentCulture);
                float width = font.MeasureText(label);
                //See if this stop's label will fit at the end of either the top or bottom row
                int row = Array.FindIndex(rowEnds, end => stop.At - width / 2 >= end + TimesApart);
                if (row >= 0)
                {
                    times.Add(new TimeLabel(stop, label, width, row));
                    rowEnds[row] = stop.At + width / 2; //Mark that we've centered at stop.At and hence half the width
                }
                else
                {
                    crowded = true;
                }
            }
            if (crowded)
            {
                return times;
            }
            //If it isn't crowded yet, check the times
            foreach (TimeLabel above in times)
            {
                if (above.Row==0)
                {
                    continue; //Count only the ones in the top row for below
                }
                foreach (TimeLabel below in times)
                {
                    if (below.Row == 0 && Math.Abs(above.Stop.At - below.Stop.At) < below.Width / 2 + GuideClear)
                    {
                        crowded = true;
                        return times;
                    }
                }
            }
            //Getting here, we know it isn't crowded
            return times;
        }
        /// <summary>
        /// Where a stretch starts and ends across the picture.
        /// </summary>
        /// <param name="aroundMarks">True for a stretch of the lane itself, which starts before the marks at its first moment, so they are on it, and ends before those at its last.
        /// False for a bar, which is beside the lane and so starts and ends at the moments themselves</param>
        /// <returns>The two places, or null if it starts past the last stop drawn</returns>
        private static (float Left, float Right)? Span(LaneList.Stretch stretch, Across across, bool aroundMarks)
        {
            float left = across.LaneLeft;
            if (stretch.From is double start)
            {
                if (across.StopAt(start) is not Stop first)
                {
                    return null;
                }
                left = aroundMarks ? first.Left : first.At;
            }
            float right = across.LaneRight;
            if (stretch.To is double end && across.StopAt(end) is Stop last)
            {
                right = aroundMarks ? last.Left : last.At;
            }
            return (left, Math.Max(left, right));
        }
        /// <summary>
        /// Puts a lane's bars in rows, each in the first row it doesn't overlap another in, as in the chart in characters.
        /// </summary>
        /// <returns>The rows. Rows 0, 2, 4... go above the lane, nearest first, and rows 1, 3, 5... below</returns>
        private static List<List<BarSpan>> BarRows(LaneList.Lane lane, Across across)
        {
            List<List<BarSpan>> rows = [];
            foreach (LaneList.Stretch bar in lane.Bars.OrderBy(bar => bar.From ?? -1))
            {
                if (Span(bar, across, false) is not (float left, float right))
                {
                    continue;
                }
                right = Math.Max(right, left + ShortestBar);
                List<BarSpan>? row = rows.FirstOrDefault(row => row.All(other => right < other.Left || left > other.Right));
                if (row is null)
                {
                    rows.Add(row = []);
                }
                row.Add(new BarSpan(left, right, bar));
            }
            return rows;
        }
        /// <summary>
        /// Where each lane's line is down the picture. A lane takes its own height and that of the rows of bars above and below it.
        /// </summary>
        /// <param name="barRows">Each lane's rows of bars (BarRows)</param>
        /// <param name="lanesTop">Where the first lane's room starts, under the times</param>
        /// <param name="height">The height of the whole picture</param>
        private static List<float> LaneMiddles(List<List<List<BarSpan>>> barRows, float lanesTop, out float height)
        {
            height = lanesTop;
            List<float> middles = [];
            foreach (List<List<BarSpan>> rows in barRows)
            {
                int above = (rows.Count + 1) / 2;
                int below = rows.Count / 2;
                middles.Add(height + above * BarStep + LaneHeight / 2);
                height += above * BarStep + LaneHeight + below * BarStep + LaneGap;
            }
            height += Padding - LaneGap;
            return middles;
        }
        /// <summary>
        /// Works out where everything on one lane goes.
        /// </summary>
        /// <param name="marks">The lane's marks, by moment</param>
        /// <param name="barRows">The lane's bars, in rows (BarRows)</param>
        /// <param name="middle">The height of the lane's line</param>
        /// <param name="cell">How wide one character of a mark is</param>
        private static LanePlace MeasureLane(LaneList.Lane lane, Dictionary<double, List<LaneList.Mark>> marks, List<List<BarSpan>> barRows, float middle, Across across, float cell, SKFont markFont)
        {
            List<BandPlace> bands = [];
            foreach (LaneList.Stretch band in lane.Bands)
            {
                if (Span(band, across, true) is (float left, float right))
                {
                    bands.Add(new BandPlace(left, right, ColorOf(band.Color).WithAlpha(BandStrength)));
                }
            }
            List<BarPlace> bars = [];
            for (int row = 0; row < barRows.Count; row++)
            {
                foreach (BarSpan span in barRows[row])
                {
                    bars.Add(PlaceBar(span, row, middle, across, cell));
                }
            }
            List<BoxPlace> boxes = [];
            foreach (Stop stop in across.Stops)
            {
                if (marks.TryGetValue(stop.Time, out List<LaneList.Mark>? here))
                {
                    boxes.Add(PlaceBox(here, stop, cell, markFont));
                }
            }
            return new LanePlace(new TextPlace(lane.Name, Padding, middle), middle, bands, LinePieces(lane, across), bars, boxes);
        }
        /// <summary>
        /// Cuts a lane's line into pieces that are each the same all along: faint, or in a tint's color, or the lane's own.
        /// </summary>
        private static List<LinePiece> LinePieces(LaneList.Lane lane, Across across)
        {
            List<(float Left, float Right)> faints = [];
            foreach (LaneList.Stretch faint in lane.Faints)
            {
                if (Span(faint, across, true) is (float left, float right))
                {
                    faints.Add((left, right));
                }
            }
            List<(float Left, float Right, SKColor Color)> tints = [];
            foreach (LaneList.Stretch tint in lane.Tints)
            {
                if (Span(tint, across, true) is (float left, float right))
                {
                    tints.Add((left, right, ColorOf(tint.Color)));
                }
            }
            //The line changes only where a stretch starts or ends, so between two of those places next to each other it is whatever its middle is
            SortedSet<float> edges = [across.LaneLeft, across.LaneRight];
            foreach ((float left, float right) in faints)
            {
                edges.Add(left);
                edges.Add(right);
            }
            foreach ((float left, float right, _) in tints)
            {
                edges.Add(left);
                edges.Add(right);
            }
            List<LinePiece> pieces = [];
            float last = float.NaN;
            foreach (float edge in edges)
            {
                if (!float.IsNaN(last))
                {
                    float at = (last + edge) / 2;
                    SKColor color = Line;
                    foreach ((float left, float right, SKColor tint) in tints)
                    {
                        if (at > left && at < right)
                        {
                            color = tint;
                            break;
                        }
                    }
                    bool faint = false;
                    foreach ((float left, float right) in faints)
                    {
                        faint |= at > left && at < right;
                    }
                    pieces.Add(new LinePiece(last, edge, faint ? Faint : color, faint));
                }
                last = edge;
            }
            return pieces;
        }
        /// <summary>
        /// Works out a bar's shape from its two ends and its row.
        /// </summary>
        /// <param name="row">Its row beside the lane: 0, 2, 4... above it, nearest first, and 1, 3, 5... below</param>
        /// <param name="middle">The height of the lane's line</param>
        /// <param name="cell">How wide one character of a mark is</param>
        private static BarPlace PlaceBar(BarSpan span, int row, float middle, Across across, float cell)
        {
            LaneList.Stretch bar = span.Bar;
            bool above = row % 2 == 0;
            float away = LaneHeight / 2 + BarStep / 2 + (row / 2) * BarStep;
            float barMiddle = above ? middle - away : middle + away;
            bool cutShort = bar.EndMark == LaneList.CutShort;
            //One cut short ends in a point just before the moment, and one with a mark leaves room for it
            float right = bar.EndMark is null ? span.Right : Math.Max(span.Left + ShortestBar, cutShort ? span.Right - CutGap / 2 : span.Right - cell / 2 - BoxPadding);
            //Slanted at an end that is a start or an end, straight where it runs off the chart
            float startSlant = bar.From is null ? 0 : BarSlant;
            float endSlant = cutShort || bar.To is null || across.StopAt(bar.To.Value) is null ? 0 : BarSlant;
            float toward = above ? barMiddle + BarThickness / 2 : barMiddle - BarThickness / 2;
            float awayFrom = above ? barMiddle - BarThickness / 2 : barMiddle + BarThickness / 2;
            TextPlace? endMark = !cutShort && bar.EndMark is string written ? new TextPlace(written, span.Right - cell / 2, barMiddle) : null;
            return new BarPlace(span.Left, right, barMiddle, toward, awayFrom, startSlant, endSlant, cutShort, ColorOf(bar.Color), endMark);
        }
        /// <summary>
        /// Works out the box of the marks at one stop on one lane, and where each character in it goes.
        /// </summary>
        /// <param name="marks">The marks, in the order they are written</param>
        /// <param name="cell">How wide one character of a mark is</param>
        private static BoxPlace PlaceBox(List<LaneList.Mark> marks, Stop stop, float cell, SKFont markFont)
        {
            List<CharacterPlace> characters = [];
            float left = stop.At - cell / 2;
            foreach (LaneList.Mark mark in marks)
            {
                foreach (Rune rune in mark.Text.EnumerateRunes())
                {
                    //Each in the middle of a cell of its own, so marks line up from lane to lane even if the font has to borrow a character from another
                    string character = rune.ToString();
                    characters.Add(new CharacterPlace(character, left + (cell - markFont.MeasureText(character)) / 2, ColorOf(mark.Color)));
                    left += cell;
                }
            }
            return new BoxPlace(stop.At - cell / 2 - BoxPadding, stop.At - cell / 2 + Characters(marks) * cell + BoxPadding, characters);
        }

        //Painting, back to front. Nothing from here on decides where anything goes across or down, only its shape.

        /// <summary>
        /// Paints a measured chart: the faint lines down through the stops, the times, then each lane.
        /// </summary>
        /// <returns>The image as a PNG file's bytes</returns>
        private static byte[] Paint(Chart chart, SKFont font, SKFont markFont)
        {
            using SKBitmap bitmap = new((int)Math.Ceiling(chart.Width), (int)Math.Ceiling(chart.Height));
            using SKCanvas canvas = new(bitmap);
            canvas.Clear(Background);
            using SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
            using SKPaint stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Butt };
            using SKPathEffect dashes = SKPathEffect.CreateDash([DashLength, DashLength], 0);
            Tools tools = new(canvas, fill, stroke, dashes, font, markFont);

            stroke.Color = Guide;
            stroke.StrokeWidth = ThinLine;
            foreach (GuidePlace guide in chart.Guides)
            {
                canvas.DrawLine(guide.At, guide.Top, guide.At, chart.GuideBottom, stroke);
            }
            fill.Color = Text;
            foreach (TextPlace time in chart.Times)
            {
                Write(tools, time, font);
            }
            if (chart.MoreStops is TextPlace moreStops)
            {
                fill.Color = Line;
                Write(tools, moreStops, font);
            }
            foreach (LanePlace lane in chart.Lanes)
            {
                PaintLane(tools, lane);
            }
            using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        /// <summary>
        /// Paints one lane: its name, its bands, its line over them, its bars beside it, and its marks on top.
        /// </summary>
        private static void PaintLane(Tools tools, LanePlace lane)
        {
            tools.Fill.Color = Text;
            Write(tools, lane.Name, tools.Font);
            foreach (BandPlace band in lane.Bands)
            {
                tools.Fill.Color = band.Color;
                tools.Canvas.DrawRoundRect(new SKRect(band.Left, lane.Middle - BandHeight / 2, band.Right, lane.Middle + BandHeight / 2), Rounding, Rounding, tools.Fill);
            }
            tools.Stroke.StrokeWidth = LineThickness;
            foreach (LinePiece piece in lane.Line)
            {
                tools.Stroke.Color = piece.Color;
                tools.Stroke.PathEffect = piece.Dashed ? tools.Dashes : null;
                tools.Canvas.DrawLine(piece.Left, lane.Middle, piece.Right, lane.Middle, tools.Stroke);
            }
            tools.Stroke.PathEffect = null;
            foreach (BarPlace bar in lane.Bars)
            {
                PaintBar(tools, bar);
            }
            foreach (BoxPlace box in lane.Boxes)
            {
                PaintBox(tools, box, lane.Middle);
            }
        }
        /// <summary>
        /// Paints a bar, and what its end has: the X of one that was cut short, or a mark.
        /// </summary>
        private static void PaintBar(Tools tools, BarPlace bar)
        {
            tools.Fill.Color = bar.Color;
            using SKPath shape = BarOutline(bar);
            tools.Canvas.DrawPath(shape, tools.Fill);
            if (bar.CutShort)
            {
                PaintCut(tools, bar);
            }
            else if (bar.EndMark is TextPlace endMark)
            {
                Write(tools, endMark, tools.MarkFont);
            }
        }
        /// <summary>
        /// The outline of a bar: its edge toward the lane the whole length, and its edge away from the lane shorter by the slants.
        /// One that was cut short ends in a point instead, which is the left of the four points around its X (PaintCut).
        /// </summary>
        /// <returns>The outline, which whoever asked for it has to dispose of</returns>
        private static SKPath BarOutline(BarPlace bar)
        {
            using SKPathBuilder outline = new();
            outline.MoveTo(bar.Left, bar.Toward);
            if (bar.CutShort)
            {
                //The point, > , is as tall as the bar and half as long, so its sides are at the angle an X's strokes are
                float side = bar.Toward > bar.Middle ? CutPoint : -CutPoint;
                outline.LineTo(bar.Right - CutPoint, bar.Toward);
                outline.LineTo(bar.Right - CutPoint, bar.Middle + side);
                outline.LineTo(bar.Right, bar.Middle);
                outline.LineTo(bar.Right - CutPoint, bar.Middle - side);
                outline.LineTo(bar.Right - CutPoint, bar.Away);
            }
            else
            {
                outline.LineTo(bar.Right, bar.Toward);
                outline.LineTo(bar.Right - bar.EndSlant, bar.Away);
            }
            outline.LineTo(bar.Left + bar.StartSlant, bar.Away);
            outline.Close();
            return outline.Detach();
        }
        /// <summary>
        /// Paints the X that a bar which was cut short ends in. The X itself isn't painted: it is the space between four points that face each other.
        /// The bar's own end is the left one (BarOutline), and the three painted here are the right one, as big, and a smaller one above and one below.
        /// Those two have their flat sides on the bar's own edges, so nothing is taller than the bar, and the X is wider than it is tall.
        /// </summary>
        /// <remarks>
        /// The middle of the X is half of CutGap past the bar's point, which is the moment the bar was cut at.
        /// Each point's tip is half of CutGap from that middle, and its flat side is its size further out, and reaches its size to either side.
        /// </remarks>
        private static void PaintCut(Tools tools, BarPlace bar)
        {
            float center = bar.Right + CutGap / 2;
            float small = CutPoint - CutGap / 2;
            //Which way each of the three faces away from the middle, across and down, and its size
            foreach ((float across, float down, float size) in new (float, float, float)[] { (1, 0, CutPoint), (0, -1, small), (0, 1, small) })
            {
                using SKPathBuilder facing = new();
                facing.MoveTo(center + across * CutGap / 2, bar.Middle + down * CutGap / 2);
                facing.LineTo(center + across * (CutGap / 2 + size) + down * size, bar.Middle + down * (CutGap / 2 + size) + across * size);
                facing.LineTo(center + across * (CutGap / 2 + size) - down * size, bar.Middle + down * (CutGap / 2 + size) - across * size);
                facing.Close();
                using SKPath point = facing.Detach();
                tools.Canvas.DrawPath(point, tools.Fill);
            }
        }
        /// <summary>
        /// Paints the box of the marks at one stop on one lane, and the marks in it.
        /// </summary>
        /// <param name="middle">The height of the lane's line, which the box is centered on</param>
        private static void PaintBox(Tools tools, BoxPlace box, float middle)
        {
            SKRect edge = new(box.Left, middle - BoxHeight / 2, box.Right, middle + BoxHeight / 2);
            tools.Fill.Color = Box;
            tools.Canvas.DrawRoundRect(edge, Rounding, Rounding, tools.Fill);
            tools.Stroke.Color = Text;
            tools.Stroke.StrokeWidth = ThinLine;
            tools.Canvas.DrawRoundRect(edge, Rounding, Rounding, tools.Stroke);
            foreach (CharacterPlace character in box.Characters)
            {
                tools.Fill.Color = character.Color;
                Write(tools, new TextPlace(character.Text, character.Left, middle), tools.MarkFont);
            }
        }
        /// <summary>
        /// Paints a piece of writing, in the color the fill has.
        /// </summary>
        private static void Write(Tools tools, TextPlace place, SKFont font)
        {
            tools.Canvas.DrawText(place.Text, place.Left, Baseline(font, place.Middle), SKTextAlign.Left, font, tools.Fill);
        }

        //Small things used throughout.

        /// <summary>
        /// How many characters a piece of writing is. One that takes two chars (an emoji, say) is still one.
        /// </summary>
        private static int Characters(string text) => text.EnumerateRunes().Count();
        /// <summary>
        /// How many characters the marks at one moment on one lane are together, since they are written side by side.
        /// </summary>
        /// <remarks>
        /// A loop, where a Sum inside a Max inside a Select was shorter: each of those has many forms, the compiler tries the inner ones again for every form of the outer,
        /// and it said so (CS9236, over 200 times).
        /// </remarks>
        private static int Characters(List<LaneList.Mark> marks)
        {
            int characters = 0;
            foreach (LaneList.Mark mark in marks)
            {
                characters += Characters(mark.Text);
            }
            return characters;
        }
        /// <summary>
        /// The color a list names, or the chart's own bright color for no name or one that isn't known.
        /// </summary>
        private static SKColor ColorOf(string? name) => name is not null && Colors.TryGetValue(name, out SKColor color) ? color : Bright;
        /// <summary>
        /// Where the bottom of a line of writing goes for it to be centered on a height.
        /// </summary>
        private static float Baseline(SKFont font, float middle)
        {
            SKFontMetrics metrics = font.Metrics;
            return middle - (metrics.Ascent + metrics.Descent) / 2;
        }
    }
}
