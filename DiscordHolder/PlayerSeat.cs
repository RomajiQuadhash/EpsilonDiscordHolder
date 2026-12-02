using Discord;

namespace DiscordHolder
{
    /// <summary>
    /// One player's place at the bot: who they are, where they play, the session they play in, and the buttons that can still be pressed.
    /// </summary>
    /// <remarks>
    /// It only holds these together. DiscordHost reads and changes it, under the same lock as its list of seats.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <param name="owner">The player. Only their messages and presses reach the session</param>
    /// <param name="channel">The thread or direct message the session is played in</param>
    internal sealed class PlayerSeat(ulong owner, IMessageChannel channel)
    {
        public ulong Owner { get; } = owner;
        public IMessageChannel Channel { get; } = channel;
        /// <summary>
        /// The running program. Null only for the moment between the seat being made and the program starting,
        /// since the session needs the seat to post to before it exists.
        /// </summary>
        public ConsoleSession? Session { get; set; }
        /// <summary>
        /// The messages whose buttons are for the question the program is asking now, each with its buttons in the order they show.
        /// More than one message only when there are more buttons than one message can hold. Empty once the question has been answered.
        /// </summary>
        public List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> Live { get; set; } = [];
    }
}
