# Plan: pictures beyond text

This is for whoever takes the timeline in Discord further than it is now. It says what there is, what a drawn picture would need, and which repository should do which part. Nothing here is built. EpsilonCombatEngine is ECE below and EpsilonDiscordHolder is EDH.

## What there is now

With `--discord`, TestMachine writes the timeline's times and lanes between `[image:ansi]` and `[/image]`, with its colors as ANSI escape codes. EDH draws those lines as a terminal would show them and posts the image. The README here and `TestMachine/Discord.md` in ECE are the reference.

- **ECE writes what a terminal would show.** The same characters and colors, and nothing only a bot can read.
- **EDH makes the picture.**

## The rule for what comes next

**ECE writes what a person can read at a terminal. EDH does the drawing.** (Romaji's decision.)

- **TestMachine is a terminal program.** Something it writes that only an image converter can read, such as SVG, is of no use anywhere else, and can't be checked by reading it.
- **EDH is the program that exists for Discord**, so what is only for Discord belongs in it: the image library, the font, the sizes, the look.
- **What a person can read, another program can use too.** A list of what is on the timeline is what any other front end would need, a game's own screen included. A drawing is of use to nobody but the thing that shows it.

## What can be done with no new kind of picture

Anything TestMachine can write as text can already be a picture. None of these need a change in EDH:

- **The fighters' health lines** (`PrintEveryone`) as a picture, with the bars colored by how full they are.
- **"Coming up"** in the same picture as the lanes, so the two are read together.
- **More colors in the lanes**, such as each side in its own.

Try these first. They may be enough, and each is a few lines in TestMachine.

## Two steps to a drawn picture

### Step 1: EDH draws the same characters as shapes

ECE changes nothing. EDH still gets the chart as text, and draws some characters as shapes instead of letters:

- a run of `-` as one unbroken line, and `_` as a fainter one
- a run of `=` with its `/` and `\` as one solid bar with rounded ends
- `[` and `]` around a stop as a box
- the letters and numbers as they are

It is still on the grid of characters, so it is no more to scale than the text is. But it reads as a map and not as typing, and it costs one repository. It is a second kind for the same lines, `[image:chart]` say, or a setting in `holder.json` for how `ansi` is drawn. The first is better: a program that wants plain terminal text as a picture can still have it.

EDH learns what a few characters stand for in a chart. It learns nothing about a fight.

### Step 2: ECE writes what is on the timeline, and EDH lays it out and draws it

This is for a picture that is not held to a grid: true to scale or nearer to it, wider than 64 columns, with overlaps shown as they are.

ECE writes the chart's facts as lines a person can read, and EDH does everything else. A sketch, not a format yet:

```
[image:lanes]
lane Ana
  mark 18 X* gray
lane Bo
  mark 0 >
  mark 18 X* gray
lane Brute
  mark 2 S*
  band 2 13 yellow
  bar 2 12 red
[/image]
```

The words are about a chart, not about a fight:

| word | what it is | what the engine uses it for |
|---|---|---|
| `lane` | a line with a name | a fighter |
| `mark` | letters at a moment, in a color | a turn, a hit, a Stagger, a knock out, a status starting |
| `band` | a color behind a stretch of the lane | how it stood: Guard Staggered or Broken, has a status |
| `bar` | something running over a stretch, beside the lane | a damage phase. Two that overlap are drawn one beside the other |
| a faint stretch | the lane drawn fainter from one moment to another | down |

Times are how far away, with 0 for now, as in the text chart.

- **A new letter or color is a change in ECE alone**, since letters and colors are written, not known to EDH. EDH never learns what `S` means. The legend stays text, written by TestMachine, for the same reason.
- **A new kind of thing on the chart is a change in both.** This is the cost of the rule, and it should be rare: the five words above cover everything the chart shows today.
- **If the picture can't be drawn, the lines are posted as they are**, and can still be read. SVG could not do that.
- **With no bot, they are still of use**: to a test that checks what a fight's timeline holds, or to another program that shows it.

## What each repository would need for step 2

### ECE

- **Split `LaneChart` into working out and drawing.** Today it works out what is on the timeline and writes characters in the same methods. The first half would give the facts (each lane's marks, bands, bars and faint stretches, with their times), and then there are two writers: the text chart, which is what there is now, and the list of facts. This is worth doing by itself, since the text drawer gets simpler.
- **Writing the list** between `[image:lanes]` and `[/image]`. `DiscordPicture` already writes markers.
- **Which of the two to write.** With `--discord`, the list in place of the text chart. A flag that writes the list at a terminal too (`--lane-facts`, say) costs nothing and lets it be read and tested with no bot.
- **`TestMachine/Discord.md`** is the reference for the words, as it is for buttons.

ECE gains no library and no knowledge of fonts, pixels or Discord.

### EDH

- **A second kind in `PictureBlock`.** It reads the kind after the colon already and only takes `ansi`. Each kind would go to its own drawer.
- **A reader for the list**, which refuses what it doesn't understand by posting the lines as text and saying why in the bot's terminal.
- **The layout, which is the larger part.** Where each moment goes across the picture, how a long wait is squeezed so it doesn't push everything else together, what happens when two marks would land on each other, and which bars go on which side of a lane. `LaneChart` in ECE has answers to all of these for a grid of characters, and they are a good place to start, but they are written again here and need not be the same.
- **The drawing**, with SkiaSharp, which EDH already has. `AnsiPicture` shows the rest: draw at twice the size it is to be read at, on a dark background, and give back PNG bytes.
- **A design.** What a lane, a mark, a band and a bar look like. It is decided here, and can be changed with no change to ECE.
- **Nothing else.** Posting a picture under its text, keeping the buttons under the last message, holding a half-printed picture until its end has come, and `--local` saving it to a file all work on any kind already.

### What EDH's README would have to say differently

It says the bot never needs to change when the engine does. After step 2 that is true of fights, scenarios, choices, letters and colors, and not of the chart gaining a new kind of thing. It would also say that EDH draws lane charts, for any program that writes one.

## What was considered and left

- **ECE writes SVG, and EDH turns it into a PNG.** It keeps every choice about the look in ECE, and EDH would need almost nothing. It was left because SVG is of no use at a terminal or to any other program, and because it puts Discord's needs into TestMachine.
- **ECE makes the PNG.** It was left for the same reason, and because it puts an image library, with native files for each kind of machine, into ECE.
- **Inkscape.** Nothing here needs it, since nothing is SVG. (Inkview only shows a file. Inkscape itself converts one, but is a large install and takes a second or more to start for each picture.)

## Further off

- **One picture that changes.** Discord lets a bot replace a message's picture. A fight could have one board message that is redrawn each turn in place of a new picture each time. EDH would need a way for the program to say "this picture replaces the last one", such as a name on the marker (`[image:lanes board]`), and to remember which message holds it.
- **The Continue after a timeline** exists because text pushes the picture away. With a board that changes in place, it may not be needed.
- **Animation.** Discord shows GIFs. Nothing here plans for it.

## In short

| Step | Where | Size |
|---|---|---|
| More of the output as `ansi` pictures | ECE | small |
| Step 1: draw the chart's characters as shapes | EDH | small to medium |
| Split `LaneChart` into facts and a text drawer | ECE | medium |
| Write the facts as a list | ECE | small |
| Step 2: read the list, lay it out, draw it | EDH | large, mostly layout and design |
| A board that changes in place | both | medium |
