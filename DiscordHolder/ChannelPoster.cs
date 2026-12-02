using Discord;
using Discord.Rest;

namespace DiscordHolder
{
    /// <summary>
    /// Posts a list of messages to a channel, by its name, and ends. It is how a document gets into Discord: see MarkdownPosts.
    /// </summary>
    /// <remarks>
    /// It asks Discord over the web and never opens the connection the running bot uses, so it can be used while the bot is up, with the same token,
    /// and the two don't answer each other's players.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static class ChannelPoster
    {
        /// <summary>
        /// How far back in the channel the bot's earlier messages are looked for when replacing them. It is the most Discord gives in one request.
        /// </summary>
        private const int Lookback = 100;
        /// <summary>
        /// Posts the messages, in order, to the one channel with that name among the servers the bot is in.
        /// </summary>
        /// <param name="channelName">The channel's name, with or without the #</param>
        /// <param name="replace">True to first delete the messages this bot posted there before, so that posting a newer version of a document leaves one copy.
        /// Nobody else's messages are touched</param>
        /// <returns>False if nothing was posted, with the reason written to the console</returns>
        /// <exception cref="ArgumentException">If the token isn't the shape of a bot's token</exception>
        /// <exception cref="Discord.Net.HttpException">If Discord refuses the token, or the bot isn't allowed to post or delete there</exception>
        public static async Task<bool> PostAsync(string token, string channelName, IReadOnlyList<string> messages, bool replace)
        {
            TokenUtils.ValidateToken(TokenType.Bot, token);
            using DiscordRestClient client = new();
            await client.LoginAsync(TokenType.Bot, token);
            string wanted = channelName.TrimStart('#');
            List<(RestGuild Guild, RestTextChannel Channel)> found = [];
            foreach (RestGuild guild in await client.GetGuildsAsync())
            {
                foreach (RestTextChannel channel in await guild.GetTextChannelsAsync())
                {
                    //A voice channel's chat and a thread are text channels too, and not a place for a document
                    if (channel is not RestVoiceChannel and not RestThreadChannel && channel.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add((guild, channel));
                    }
                }
            }
            if (found.Count != 1)
            {
                Console.WriteLine(found.Count == 0
                    ? $"The bot can see no channel called #{wanted}. Make it first, and check the bot can view it."
                    : $"There is a #{wanted} in more than one server ({string.Join(", ", found.Select(place => place.Guild.Name))}), so it isn't clear which is meant.");
                return false;
            }
            RestTextChannel target = found[0].Channel;
            if (replace)
            {
                int deleted = 0;
                foreach (IMessage earlier in await target.GetMessagesAsync(Lookback).FlattenAsync())
                {
                    if (earlier.Author.Id == client.CurrentUser.Id)
                    {
                        await earlier.DeleteAsync();
                        deleted++;
                    }
                }
                Console.WriteLine($"Deleted {deleted} of the bot's earlier messages in #{target.Name}.");
            }
            foreach (string message in messages)
            {
                await target.SendMessageAsync(message, allowedMentions: AllowedMentions.None);
            }
            Console.WriteLine($"Posted {messages.Count} messages to #{target.Name} in {found[0].Guild.Name}.");
            return true;
        }
    }
}
