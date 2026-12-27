# How to play

This is a sandbox for a combat engine where everything happens on one timeline. Nobody takes turns in a fixed order: every attack takes time to wind up, lands at a moment, and its damage can keep running after that. Who acts next is whoever's moment comes first.

### Starting a fight
- Type `/play` in the game channel. You get a thread of your own, and the menu of scenarios.
- **Type a scenario's number** to play it. Everything else has a button, and you can always type what a button stands for.
- Only your presses and messages reach your fight, so others can watch your thread and talk in it.
- `/stop` ends it. So does **Quit** at the menu. `/play` again brings you back to the same thread.

### Where to start
The **Examples** each teach one thing and play the same way every time: read the text before each, then find the move that wins. The **Battles** are full fights with no single answer. The stars in the #difficulty channel explain how hard they are.

Some Examples or Battles might be missing that are listed in the #difficulty channel. This is because I swap out scenarios during different testing runs to get more testing on the other scenarios. Pick any that you see.
## How a fight goes

1. Time runs until someone's turn comes. Each line of the log is one thing happening, with its time on the left.
2. On your turn you pick what to do, then (if there's a choice) at whom.
3. Your choice winds up, lands, runs for its own time, and after a delay your next turn comes. Meanwhile everyone else's attacks keep landing.
4. The fight ends when one side is all knocked out, or someone dies.

After a fight is a survey and back to the menu.

### Damage, Defense and Guard
- **Defense** divides all damage.
- **Guard** adds to it, but only against damage over time.
- Damage over time chips the Guard as it starts. Chip it to 0 and it is **Staggered**.
- Another source of damage starting while it is Staggered **Breaks** it, and then damage over time ignores it.
- Note that breaking guard makes **all** damage over time ignore Guard, even those that already started, so it can lead to huge damage even if a weak attack broke it.

So the way through a Guard is **two attacks whose damage overlaps**. The same is true of your own Guard: keep enemy attacks from overlapping on you.

### Speed
Speed changes show up in a few examples and in a way that might not be fully intuitive. I'm considering speed a more advanced mechanic.

**What does Speed affect?**
Speed impacts your *windup* (before an attack lands) and *recovery* (after the attack lands but before it's your turn again). It does **not** affect damage phases. It also doesn't change the duration of the phases as it happens, only being checked at the start of the phase.

**Why did a speed boost not decrease my windup/recovery?**
Because you are already at max speed. Note that it isn't useless though, since it makes everyone else who isn't as fast as you slower.
The effective value is the "Speed Fraction" (SF), which is your speed divided by the fastest in the battle. If it's less than 1, your windup or recovery is slowed down, by 1/SF (with a maximum by the ruleset, default 3).

## Reading your turn

**At the top** is everyone as they stand: health, the Guard's state, when each one's turn comes, stat changes, meters (MP, Charge) and statuses. `*` marks your side.

**Meters** are any numbers that can change over time. Beyond health, MP is the main one you use (used to cast spells, passively refills) and Charge is the main one enemies use. There's also progression, which represents something like a "phase change". 

**"Coming up"** lists what is already on its way, soonest first: attacks that will land, damage and statuses that will end, and turns. Reading it should be your primary way to keep up with the fight.

**Each choice** shows `[lands in N, next in N]`: how long until it would land, and until you would decide again. After that comes a prediction of what it leads to, against doing nothing:
- the damage each fighter takes. `Brute -30 (10 without it)` means 30 with this choice and 10 if you did nothing.
- who goes down and how soon. `KO in 4, not in 6` means sooner than otherwise.
- Guard changes.

Every time is how long from now. A prediction assumes every hit lands and nobody decides anything more, so it is a guide, not a promise: it holds until someone's next turn.

**About a choice** shows what a choice does in full, and the timeline as it would be if you took it. Typing `?2` does the same for choice 2 at once.

### The marks in the log
- `>>` someone chose what to do
- `!!` someone went down or came back
- `**` a Guard changed
- `~` damage or healing started or ended
- `+` a status or stat change began, and `-` it ended

## Lanes
Press **Timeline** on your turn to see them once, or switch them on under **Options** at the menu to see them every turn (only if you really like them). Each fighter gets a line, drawn like a subway map: the stops are the moments where something happens, and above them is how far away each is (now, then 4, 10).
- At a stop, in a box: `>` a turn, `*` a hit, `S` Staggered, `B` Broken, `X` knocked out, `^` back up. Several at once share a box.
- Damage running on a fighter is a red bar above its line, and one that overlaps it is below the line.
- A yellow band behind the line is a Staggered Guard, and a red band a Broken one. The line is dashed while the fighter is down.
- Lowercase letters represent statuses.

Bars above and below the lines show upcoming or current damage phases.

Consider Lanes a preview: a full game would show this as an interactive timeline with ownership and previews built in, which an image in a Discord chat can't do. For now, treat "Coming up" as the main way to read the fight and use Lanes when you want to see an overlap and see when things happen instead of read them.

# Survey
At the end of each scenario, there is a short survey. These results are saved for future analysis. Completing the surveys really helps me out as I can't read every fight everyone has.
The free response questions are especially useful since I can respond to it now, instead of later when I'm analyzing all the data. 
Given that these sessions are being run on my computer, if it gets too difficult for new people to get a session, I may kick people to make sure there's enough space, prioritizing those who have not answered surveys.