# Plan: pictures beyond text

This is for whoever takes the timeline in Discord further. It says what there is, the rule that decided which repository does what, what was left out and why, and what could come next. EpsilonCombatEngine is ECE below and EpsilonDiscordHolder is EDH.

## The rule

**ECE writes what a person can read at a terminal. EDH does the drawing.** (Romaji's decision.)

- **TestMachine is a terminal program.** Something it writes that only an image converter can read, such as SVG, is of no use anywhere else, and can't be checked by reading it.
- **EDH is the program that exists for Discord**, so what is only for Discord belongs in it: the image library, the font, the sizes, the look.
- **What a person can read, another program can use too.** A list of what is on the timeline is what any other front end would need, a game's own screen included.

## What there is now

Two kinds of picture. The README here and `TestMachine/Discord.md` in ECE are the reference for both.

| | `ansi` | `lanes` |
|---|---|---|
| TestMachine is started with | `--discord` | `--discord --describe` |
| ECE writes | the chart it draws in characters, with ANSI colors | a list of what is on each lane: `lane`, `mark`, `band`, `tint`, `faint`, `bar` |
| EDH | draws the characters as a terminal would show them | lays the chart out, to scale, and draws it |
| In EDH | `AnsiPicture` | `LaneList` reads it, `LanePicture` draws it |
| In ECE | `LaneChart` | `LaneDescription` |

`holder.json` starts TestMachine with `--describe`, so `lanes` is what players see. Taking it out goes back to `ansi`, with no other change.

In ECE, `LaneFacts` works out what is on the timeline once, and both writers take it from there.

### What each side knows

- **EDH knows what a lane chart is**, and nothing about fights. It has never heard of a Guard, and doesn't know what `S` or yellow stands for. TestMachine writes the key, as text.
- **A new mark or color is a change in ECE alone.**
- **A new kind of line is a change in both**, and the bot has to be restarted for it. This is the cost of the rule. The six there are cover everything the chart in characters shows.

## What was considered and left

- **EDH draws the chart's characters as shapes** (a run of `-` as a line, `/===\` as a bar). It would have been a smaller step, with no change to ECE, but it stays on the grid of characters and so is no more to scale. It was skipped for `lanes`.
- **ECE writes SVG, and EDH turns it into a PNG.** It keeps every choice about the look in ECE. It was left because SVG is of no use at a terminal or to any other program, and because it puts Discord's needs into TestMachine.
- **ECE makes the PNG.** Left for the same reason, and because it puts an image library, with native files for each kind of machine, into ECE.
- **Inkscape.** Nothing needs it, since nothing is SVG. (Inkview only shows a file. Inkscape itself converts one, but is a large install and takes a second or more to start for each picture.)

## What could come next

- **Healing as a bar.** Only damage phases are bars. A heal over time could be a green one. `LaneRecorder` in ECE would have to keep them, and nothing changes in EDH.
- **Which side a lane is on.** The fighters' health lines mark the players' side with `*`. The chart doesn't show sides. It would be a new kind of line, or a color after the lane's name.
- **The fighters' health lines as a picture**, with the bars colored by how full they are. As an `ansi` picture it is a few lines in TestMachine and nothing in EDH.
- **One picture that changes.** Discord lets a bot replace a message's picture. A fight could have one board message that is redrawn each turn in place of a new picture each time. EDH would need a way for the program to say "this picture replaces the last one", such as a name on the marker (`[image:lanes board]`), and to remember which message holds it.
- **The Continue after a timeline** exists because text pushes the picture away. With a board that changes in place, it may not be needed.
- **The look.** Sizes, colors and shapes are the constants at the top of `LanePicture.cs`, and the layout's rules are in its remarks. None of it needs ECE.
