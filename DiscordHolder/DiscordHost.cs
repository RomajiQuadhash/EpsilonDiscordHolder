using Discord;
using Discord.WebSocket;

namespace DiscordHolder
{
    /// <summary>
    /// The bot. /play starts the console program for whoever asked, in a thread of their own, and from then on each message they send there is a line typed into it.
    /// /stop ends it. Anyone can read a thread, so friends can watch a fight, but only the player's messages reach the program.
    /// </summary>
    /// <remarks>
    /// Reading what players type needs the Message Content intent, which has to be switched on for the bot in Discord's developer portal.
    /// Claude written, Romaji approved
    /// </remarks>
    internal sealed class DiscordHost(HolderSettings settings, string token)
    {
        private const string PlayCommand = "play";
        private const string StopCommand = "stop";
        private readonly DiscordSocketClient client = new(new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages | GatewayIntents.DirectMessages | GatewayIntents.MessageContent,
        });
        /// <summary>
        /// The running sessions, by the channel each is played in. Also the lock for itself and channelOf.
        /// </summary>
        private readonly Dictionary<ulong, (ulong Owner, ConsoleSession Session)> sessions = [];
        /// <summary>
        /// The channel each player's session is in. A player has one session at a time.
        /// </summary>
        private readonly Dictionary<ulong, ulong> channelOf = [];
        /// <summary>
        /// Connects and serves players until Ctrl+C, then stops every session. It also ends if Discord refuses the bot outright.
        /// </summary>
        /// <returns>False if it ended because Discord refused the bot</returns>
        /// <exception cref="ArgumentException">If the token isn't the shape of a bot's token</exception>
        public async Task<bool> RunAsync()
        {
            //Discord.Net only logs a token it can tell is wrong and then tries to connect with it for ever, so it is checked here first
            TokenUtils.ValidateToken(TokenType.Bot, token);
            TaskCompletionSource closing = new();
            bool refused = false;
            client.Log += message =>
            {
                //Two refusals that trying again can't mend. Left alone, Discord.Net would reconnect every second and fill the console
                //A close from Discord's side comes wrapped in the socket's own exception
                Exception? cause = message.Exception is System.Net.WebSockets.WebSocketException { InnerException: Exception inner } ? inner : message.Exception;
                string? refusal = cause switch
                {
                    Discord.Net.HttpException { HttpCode: System.Net.HttpStatusCode.Unauthorized } =>
                        "Discord refused the token. It may be mistyped, or have been reset in the developer portal since.",
                    Discord.Net.WebSocketClosedException { CloseCode: 4014 } =>
                        "Discord refused the connection because the Message Content Intent is off. Switch it on under Bot in the developer portal.",
                    _ => null,
                };
                Console.WriteLine(refusal ?? message.ToString());
                if (refusal is not null)
                {
                    refused = true;
                    closing.TrySetResult();
                }
                return Task.CompletedTask;
            };
            client.Ready += RegisterCommandsAsync;
            //Discord.Net wants its handlers back quickly, so the work goes to its own task
            client.SlashCommandExecuted += command =>
            {
                _ = Task.Run(() => OnCommandAsync(command));
                return Task.CompletedTask;
            };
            client.MessageReceived += OnMessageAsync;
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                closing.TrySetResult();
            };
            await client.LoginAsync(TokenType.Bot, token);
            await client.StartAsync();
            Console.WriteLine("Running. Ctrl+C to stop.");
            await closing.Task;
            List<ConsoleSession> running;
            lock (sessions)
            {
                running = [.. sessions.Values.Select(entry => entry.Session)];
            }
            foreach (ConsoleSession session in running)
            {
                session.Stop("the bot was shut down");
            }
            //Each session's last message goes out before the connection does
            await Task.WhenAny(Task.WhenAll(running.Select(session => session.Completion)), Task.Delay(3000));
            await Task.Delay(500);
            await client.StopAsync();
            return !refused;
        }
        private async Task RegisterCommandsAsync()
        {
            try
            {
                await client.BulkOverwriteGlobalApplicationCommandsAsync(
                [
                    new SlashCommandBuilder().WithName(PlayCommand).WithDescription(settings.PlayDescription)
                        .WithContextTypes(InteractionContextType.Guild, InteractionContextType.BotDm).Build(),
                    new SlashCommandBuilder().WithName(StopCommand).WithDescription("Stop your running session")
                        .WithContextTypes(InteractionContextType.Guild, InteractionContextType.BotDm).Build(),
                ]);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't register the commands: {e.Message}");
            }
        }
        private async Task OnCommandAsync(SocketSlashCommand command)
        {
            try
            {
                //Only the one who asked sees the answer, so the channel isn't filled with them
                await command.DeferAsync(ephemeral: true);
                string answer = command.CommandName switch
                {
                    PlayCommand => await PlayAsync(command),
                    StopCommand => Stop(command.User.Id),
                    _ => "I don't know that command.",
                };
                await command.FollowupAsync(answer, ephemeral: true);
            }
            catch (Exception e)
            {
                Console.WriteLine($"/{command.CommandName} failed: {e}");
            }
        }
        /// <summary>
        /// Starts a session for whoever sent the command.
        /// </summary>
        /// <returns>What to tell them</returns>
        private async Task<string> PlayAsync(SocketSlashCommand command)
        {
            string wanted = settings.Channel.TrimStart('#');
            if (wanted.Length > 0 && command.Channel is SocketGuildChannel place)
            {
                SocketGuildChannel asked = place is SocketThreadChannel inThread ? inThread.ParentChannel : place;
                if (!asked.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                {
                    //As a link when the server has such a channel, so it is one click away
                    SocketTextChannel? there = place.Guild.TextChannels.FirstOrDefault(channel =>
                        channel is not SocketThreadChannel && channel.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase));
                    return $"/{PlayCommand} only works in {(there is null ? $"a channel called #{wanted}, and this server has none" : $"<#{there.Id}>")}.";
                }
            }
            lock (sessions)
            {
                if (!channelOf.ContainsKey(command.User.Id) && sessions.Count >= settings.MaxSessions)
                {
                    return $"All {settings.MaxSessions} places are taken. Try again when someone has finished.";
                }
            }
            IMessageChannel channel = await ChannelForAsync(command);
            lock (sessions)
            {
                if (sessions.TryGetValue(channel.Id, out (ulong Owner, ConsoleSession Session) there) && there.Owner != command.User.Id)
                {
                    return "Someone else is playing here. Use /play in a channel, and you get a thread of your own.";
                }
            }
            //One session each: starting again ends the one before
            Stop(command.User.Id);
            if (settings.Intro.Length > 0)
            {
                await channel.SendMessageAsync(settings.Intro, allowedMentions: AllowedMentions.None);
            }
            ConsoleSession session;
            try
            {
                session = ConsoleSession.Start(settings, text => channel.SendMessageAsync(text, allowedMentions: AllowedMentions.None));
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't start {settings.Command}: {e.Message}");
                return "The program couldn't be started. Whoever runs the bot has the reason in its console.";
            }
            lock (sessions)
            {
                sessions[channel.Id] = (command.User.Id, session);
                channelOf[command.User.Id] = channel.Id;
            }
            _ = WatchAsync(channel, command.User.Id, session);
            return channel.Id == command.ChannelId ? "Started. Type your picks here." : $"Started in <#{channel.Id}>. Type your picks there.";
        }
        /// <summary>
        /// Where a session asked for by a command is played: a new thread when asked in a server's channel, so each player's fight has its own place,
        /// and the place itself when asked in a thread or a direct message, or when a thread can't be made.
        /// </summary>
        private static async Task<IMessageChannel> ChannelForAsync(SocketSlashCommand command)
        {
            //In a direct message the channel may not be known yet
            IMessageChannel here = command.Channel is IMessageChannel known ? known : await command.User.CreateDMChannelAsync();
            if (here is IThreadChannel || here is not ITextChannel text)
            {
                return here;
            }
            string player = (command.User as IGuildUser)?.DisplayName ?? command.User.GlobalName ?? command.User.Username;
            try
            {
                IThreadChannel thread = await text.CreateThreadAsync($"{player}'s session", ThreadType.PublicThread, ThreadArchiveDuration.OneHour);
                if (command.User is IGuildUser member)
                {
                    await thread.AddUserAsync(member);
                }
                return thread;
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't make a thread in #{text.Name}, so the session is in the channel itself: {e.Message}");
                return here;
            }
        }
        /// <summary>
        /// Stops a player's session, if they have one.
        /// </summary>
        /// <returns>What to tell them</returns>
        private string Stop(ulong player)
        {
            ConsoleSession? session = null;
            lock (sessions)
            {
                if (channelOf.TryGetValue(player, out ulong channel))
                {
                    session = sessions[channel].Session;
                }
            }
            if (session is null)
            {
                return "You have nothing running. /play starts it.";
            }
            session.Stop("it was stopped");
            return "Stopped.";
        }
        /// <summary>
        /// Waits for a session to end, then frees its place and says so where it was played.
        /// </summary>
        private async Task WatchAsync(IMessageChannel channel, ulong owner, ConsoleSession session)
        {
            await session.Completion;
            lock (sessions)
            {
                //Not if the player has already started another in the same place
                if (sessions.TryGetValue(channel.Id, out (ulong Owner, ConsoleSession Session) entry) && entry.Session == session)
                {
                    sessions.Remove(channel.Id);
                }
                if (channelOf.TryGetValue(owner, out ulong at) && at == channel.Id && !sessions.ContainsKey(at))
                {
                    channelOf.Remove(owner);
                }
            }
            try
            {
                string why = session.StopReason is string reason ? $"The session ended: {reason}." : "The program ended.";
                await channel.SendMessageAsync($"{why} /{PlayCommand} starts another.", allowedMentions: AllowedMentions.None);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't say a session had ended: {e.Message}");
            }
        }
        /// <summary>
        /// Types a player's message into their session, if it was sent where the session is played.
        /// </summary>
        private Task OnMessageAsync(SocketMessage message)
        {
            if (message.Author.IsBot)
            {
                return Task.CompletedTask;
            }
            ConsoleSession? session = null;
            lock (sessions)
            {
                if (sessions.TryGetValue(message.Channel.Id, out (ulong Owner, ConsoleSession Session) entry) && entry.Owner == message.Author.Id)
                {
                    session = entry.Session;
                }
            }
            //One line at a time, as a terminal would take it. A message with no text (a picture, say) is nothing to type
            string line = message.Content.Split('\n')[0].Trim();
            if (session is not null && line.Length > 0)
            {
                session.Send(line);
            }
            return Task.CompletedTask;
        }
    }
}
