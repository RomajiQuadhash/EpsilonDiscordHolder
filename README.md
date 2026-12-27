# EpsilonDiscordHolder

A Discord bot that holds a console program up to Discord. A player types `/play`, the bot starts the program for them in a thread of their own, posts what it prints, and types each message they send into it.

It was made so friends can try the [EpsilonCombatEngine](https://github.com/RomajiQuadhash/EpsilonCombatEngine)'s TestMachine without installing anything. It is its own repository because it is not part of the engine: it only starts the built program, passes text, and draws the pictures the program asks for, so it doesn't need to change when the engine's fights, scenarios or rules do. What it runs is in `holder.json`.

## How it plays

- `/play` in a server channel starts the program in a thread named after the player. It makes the thread the first time and uses it again after that, opening it again if Discord had closed it for being quiet. In a thread or a direct message to the bot, it starts right there.
- Every message the player sends in that place is one line typed into the program. Only the player's messages count, so others can watch and talk in the thread.
- Where the program offers buttons, they are under its message, and pressing one types its line. Only the player can press them. Typing still works everywhere, and some things are only typed: a scenario is picked from TestMachine's menu by its number.
- Buttons last until their question is answered. Pressing one shows which was pressed and grays the rest. Typing the answer takes them away.
- Discord won't send an empty message, so where the program says "Press Enter" there is a button for it, and any message does too.
- `/stop` ends it. So does `q` at TestMachine's menu, starting another with `/play`, or typing nothing for `idleMinutes`.
- A player has one session at a time, and there are `maxSessions` places in all, since each session is a process on the machine the bot runs on.

The bot only runs while its program is running on your machine. Friends can play when it is up.

## Setting it up

### 1. Publish TestMachine for the bot

Double-click `republish.cmd` in this folder, or run it from a terminal. It expects EpsilonCombatEngine in the folder next to this one, and does this for you:

```
dotnet publish ..\EpsilonCombatEngine\TestMachine -c Release -o machine
```

This puts a copy of TestMachine and its scenarios in `machine/`, which is not in git. The bot runs that copy, so working on the engine never disturbs a fight someone is in.

Run it again to give players a newer build. It builds the engine as it is on disk, committed or not.

- **The bot can stay up.** It starts the program anew for each `/play`, so the next one gets the new copy.
- **A fight in progress can't.** Its TestMachine holds the old files open, so the script stops and says so if one is running. Wait for it, or end it with `/stop`.
- **To know the copy is new,** read the script's last lines. It ends with `Done. The bot's copy was built` and a date and time, which is when the program's file was last written. A build that changed something gives the time you ran it. A build that found nothing changed leaves the older time, since the copy was already current. A failed build says so and shows the reason.

### 2. Try it without Discord

```
dotnet run --project DiscordHolder -- --local
```

This runs one session in the terminal and prints each message as the bot would post it, code fences and all. If TestMachine's menu comes up, the settings are right.

### 3. Make the bot in Discord

1. Go to https://discord.com/developers/applications and make a New Application.
2. Under **Bot**, switch on **Message Content Intent**. Without it the bot can't read what players type in a server, and Discord refuses the connection.
3. Under **Bot**, press Reset Token and copy the token. It is the bot's password: anyone who has it can act as the bot, so it only ever goes in a token file, which git ignores.
4. Under **OAuth2 > URL Generator**, tick the scopes `bot` and `applications.commands`, and the bot permissions View Channels, Send Messages, Create Public Threads, Send Messages in Threads and Read Message History. The last is for finding a player's thread again once Discord has closed it: without it they get a new thread each time. Open the URL it makes and add the bot to your server.

### 4. Run it

Make a file called `holder.env` next to `holder.json`, with one line:

```
DISCORD_BOT_TOKEN=the token
```

Git ignores every `.env` file here, so the token can't be committed. Then:

```
dotnet run --project DiscordHolder -c Release
```

Ctrl+C stops it, and every session with it. `/play` can take a few minutes to show up in Discord the first time.

With no token file, the token is read from the environment variable `DISCORD_BOT_TOKEN`. The file comes first, because it belongs to one bot and the variable would be the same for every bot started on the machine.

### Two bots at once

Each bot is its own application in Discord, with its own token, and its own settings file here. The token file has the settings file's name:

| settings | token |
| --- | --- |
| `holder.json` | `holder.env` |
| `other.json` | `other.env` |

Start each in its own terminal: `dotnet run --project DiscordHolder -c Release` for the first, and `dotnet run --project DiscordHolder -c Release -- other.json` for the second. They can run the same program or different ones, and each counts its own `maxSessions`.

## holder.json

| key | what it is |
| --- | --- |
| `command` | The program each session runs. A relative path is from the folder `holder.json` is in. |
| `arguments` | What it is started with, one per entry. Players can't change them. `--discord` has TestMachine offer buttons and pictures (below), and `--describe` has it list its timeline for the bot to draw. `["--discord", "--describe", "--exact"]` would also start it showing exact fractions. |
| `workingDirectory` | Where it is started. Left out, it is the program's own folder. |
| `maxSessions` | How many can run at once. |
| `idleMinutes` | How long a session can go untouched before it is stopped. |
| `channel` | The name of the only channel in a server where `/play` works, without the `#`. Each fight is a thread in it, and `/play` in one of those threads counts as being in the channel. Empty for anywhere. Direct messages to the bot are never limited. |
| `playDescription` | What `/play` says it does in Discord's list of commands. |
| `intro` | Posted at the start of each session, for what a player needs to know that the program doesn't say. |

A different file can be given as the first argument: `dotnet run --project DiscordHolder -- other.json`.

## Buttons

A program offers buttons by printing a line made of nothing but them, each `[name|key]`, with single spaces between, just before it waits for a line of input:

```
[Quick Shot|1] [Heavy Blow|2] [About a choice|?]
```

The bot takes that line out of what it posts and puts the buttons under the message. Pressing one types its key, exactly as if the player had sent it as a message. If what the program printed holds more than one such line, only the last is used, since the earlier ones were for questions already answered.

TestMachine prints these lines when it is started with `--discord`, and then doesn't print the player's line back at them, since their message is already there. `TestMachine/Discord.md` in the engine's repository is the reference for the format and for where TestMachine offers what. A program that prints no such lines is played by typing alone.

Discord allows 25 buttons under a message, five to a row. More than that go under further messages of their own, in the same order. A name over 80 characters is cut.

Buttons last until the player answers, by pressing or typing, or until newer buttons are posted, and not just until the next output. A screen longer than one message is posted in parts, and going by output alone would retire the buttons as soon as the next part arrived.

## Pictures

A phone wraps a code block wider than its screen, and a program's console colors never reach the bot. So a program can ask for part of its output to be posted as a picture, by printing a line that is only `[image:ansi]` before it and a line that is only `[/image]` after it:

```
[image:ansi]
Ana       ---[--]---------------[X*]
Brute     ---[S*]---------------[--]
[/image]
```

The bot draws those lines as a terminal would show them, light Consolas on a dark background with every character the same width, and posts the image under the text that came before it, in the same message. What comes after starts a new message. Discord makes a picture smaller to fit a phone, and a tap opens it at full size.

- **Colors are ANSI escape codes in the text**, the ones a terminal understands: `ESC[0m` for none, 30 to 37 and 90 to 97 for the characters, 40 to 47 and 100 to 107 for what is behind them. Other escape codes are dropped.
- **Space that every line starts with is left off**, and so are blank lines at the top and bottom.
- **`ansi` is the kind of picture.** The other kind is `lanes`, below. A block of a kind the bot doesn't know is posted as text, markers and all.
- **A picture that can't be drawn is posted as text**, without its color codes, and the reason is written in the bot's terminal.
- **With `--local`, each picture is saved as a file** in the temporary folder and its path is printed, since a terminal can't show it.

TestMachine does this for its timeline when it is started with `--discord` and without `--describe`. `TestMachine/Discord.md` in the engine's repository says where.

### Lane charts

The other kind of picture is `lanes`: not text to be shown as it is, but a list of what is on a chart, which the bot lays out and draws. A lane is a line with a name, time runs left to right from now, and things are on a lane at moments or over stretches:

```
[image:lanes]
lane Ana
  mark 18 X
  faint 18..
lane Brute
  mark 2 S
  band 2..13 yellow
  bar 2..12 red
[/image]
```

| line | what is drawn |
| --- | --- |
| `lane Brute` | A lane with that name. The lines after it, until the next `lane`, are on it. |
| `mark 2 S` | `S` in a box on the lane, 2 from now. Marks at the same moment on a lane share a box, in the order listed. A color can follow. |
| `band 2..13 yellow` | That color behind the lane, from 2 to 13. |
| `tint 5..9 cyan` | The lane's own line in that color. |
| `faint 18..` | The lane's line dashed and dim. |
| `bar 2..12 red` | A long flat shape beside the lane, above it, or below it when it overlaps one already above. Its ends slant, with the longer side toward the lane, so it isn't taken for a band. With `cut` after the color (`bar 2..18 red cut`) it was cut short, and ends in an X: four points around a gap shaped like one. Any other word there is written at its end as a mark. |

- **A moment is how far away it is**, a number, with 0 for now. Above the lanes the bot writes each one, and `now` for 0.
- **A stretch is `from..to`.** With nothing before the dots it began before now, and with nothing after them it has no end that is known. Both run to the edge of the chart.
- **The colors are** `red`, `yellow`, `green`, `cyan`, `blue`, `magenta`, `white` and `gray`. Any other name is drawn in white.
- **The chart is to scale**, with one scale for the whole picture, and one long wait is never drawn longer than about half the chart. Stops that don't fit are left off the far end, and `...` says so.
- **Stops very close together are moved apart only as far as the times above them need to be read.** The times go in two rows. If one fits in neither, or the line down from one in the top row would run into a time in the bottom row, the nearest stops are drawn a little further apart, and again, until they can be read. The remarks in `LanePicture.cs` have the rules.
- **The bot doesn't know what a mark or a color stands for.** The program writes its own key after the list, as text.
- **A list with a line the bot can't read is posted as text**, as it is, and the reason is written in the bot's terminal.

TestMachine lists its timeline this way when it is started with `--describe`, with or without the bot, and `holder.json` starts it so. Taking `--describe` out of `arguments` goes back to a picture of the chart TestMachine draws in characters.

## Posting a document to a channel

The same program can put a Markdown document into a channel as a run of messages, so the channel reads as the document. It was made for the engine's `scenario/Difficulty.md`.

See what would be posted first. This prints the messages and posts nothing, and needs no token:

```
dotnet run --project DiscordHolder -- --post ..\EpsilonCombatEngine\scenario\Difficulty.md --dry-run
```

Then post it, to the channel with that name in the bot's server:

```
dotnet run --project DiscordHolder -- --post ..\EpsilonCombatEngine\scenario\Difficulty-players.md --channel difficulty --replace
```

The players' instructions are `posts/how-to-play.md` in this repository, and they go in the channel `how-to-play`. After changing them, post the new copy in place of the old:

```
dotnet run --project DiscordHolder -- --post posts\how-to-play.md --channel how-to-play --replace
```

- **It can be run while the bot is up.** It uses the bot's token but not its connection, so the two don't get in each other's way.
- **`--replace` posts a newer version in place of the old.** It first deletes the messages the bot posted in that channel before, looking back 100 messages, and nobody else's. Without it the new copy goes under the old one.
- **Discord shows most Markdown as it is**, so headings, bold, lists and code are untouched. It has no tables, so a table becomes a list: one item for each row, cells separated by dots, a cell that is only a number given its column's heading (`Rank 4`), and the first other cell made bold.
- **A new message starts at each `#` and `##` heading**, and wherever the next paragraph wouldn't fit in Discord's 2000 characters. A list too long for one message is cut between its items.
- **The bot needs to see the channel and post in it.** For `--replace` it also needs Read Message History there.
- **A channel only the bot can post in reads best**, since nothing then lands between the messages. In the channel's permissions, deny Send Messages to everyone and allow it to the bot.

## What players can and can't reach

A player's text only ever goes to the program's input, one line per message, and a button only ever sends the key the program gave it. They can't choose the program, its arguments or its folder. With TestMachine that means the menu, its options and the fight's picks, and nothing else.

## Things to know

- **Wide lines wrap on a phone.** The output is posted as code blocks so the columns line up, and TestMachine's choice lines are over 100 characters. It reads best on a desktop. The timeline is a picture, so it doesn't wrap.
- **The menu is two messages.** Discord allows 2000 characters in a message, so long output is cut between lines. Buttons go under the last one.
- **An `--auto` fight is many messages**, and Discord slows a bot that posts quickly, so it arrives in bursts.

## The code

- `Program.cs` reads the settings and starts the bot, or one local session.
- `HolderSettings.cs` is `holder.json`.
- `ConsoleSession.cs` is one run of the program: it gathers output until the program goes quiet, makes messages of it, and types lines in. It knows nothing of Discord.
- `OutputChunker.cs` cuts output into messages.
- `ButtonLine.cs` finds the button lines in output, and `ConsoleButton.cs` is one button.
- `PictureBlock.cs` finds the pictures in output. `AnsiPicture.cs` draws one that is terminal text. `LaneList.cs` reads one that is a lane chart, and `LanePicture.cs` lays it out and draws it. `ConsoleMessage.cs` is one message to post: text, picture and buttons.
- `DiscordHost.cs` is the bot: the commands, the threads, the buttons, and who is playing where.
- `MarkdownPosts.cs` cuts a Markdown document into messages, and `ChannelPoster.cs` posts them to a channel.
- `PlayerSeat.cs` is one player's place: their session, where it is played, and the buttons that can still be pressed.
