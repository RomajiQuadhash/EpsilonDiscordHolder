using Discord;
using Discord.WebSocket;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DiscordHolder
{
    /// <summary>
    /// The bot. /play starts the console program for whoever asked, in a thread of their own, and from then on each message they send there is a line typed into it.
    /// Where the program offers buttons (see ButtonLine), they are put under its output, and pressing one types its line.
    /// /stop ends it. Anyone can read a thread, so friends can watch a fight, but only the player's messages and presses reach the program.
    /// </summary>
    /// <remarks>
    /// Reading what players type needs the Message Content intent, which has to be switched on for the bot in Discord's developer portal.
    /// Claude written, Romaji approved
    /// </remarks>
    internal sealed class DiscordHost(HolderSettings settings, string token)
    {
        private const string PlayCommand = "play";
        private const string StopCommand = "stop";
        /// <summary>
        /// What a button's ID starts with. After it comes the button's place in its message, which is all that is needed to find its line again.
        /// </summary>
        private const string ButtonPrefix = "key:";
        /// <summary>
        /// Discord's limits: buttons in one row, buttons in one message (five rows), and characters on a button.
        /// </summary>
        private const int ButtonsInRow = 5;
        private const int ButtonsInMessage = 25;
        private const int ButtonNameLength = 80;
        /// <summary>
        /// Sent as the text of a message that is only buttons, so the message is never empty. A space that takes no room.
        /// </summary>
        private const string NoText = "\u200b";
        /// <summary>
        /// What a picture is called as a file. Discord shows it as an image because of how the name ends.
        /// </summary>
        private const string PictureFileName = "picture.png";
        private readonly DiscordSocketClient client = new(new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages | GatewayIntents.DirectMessages | GatewayIntents.MessageContent,
        });
        /// <summary>
        /// The running sessions, by the channel each is played in. Also the lock for itself, channelOf, and what each seat holds.
        /// </summary>
        private readonly Dictionary<ulong, PlayerSeat> sessions = [];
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
            //Said after every connection, the first and each one Discord.Net makes again by itself after a drop:
            //left unsaid, the bot can come back from a drop still shown as offline while it answers
            client.Connected += () =>
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await client.SetStatusAsync(UserStatus.Online);
                    }
                    catch (Exception e)
                    {
                        //The connection dropped again before it was sent. The next one says it
                        Console.WriteLine($"The status wasn't set: {e.Message}");
                    }
                });
                return Task.CompletedTask;
            };
            //Discord.Net wants its handlers back quickly, so the work goes to its own task
            client.SlashCommandExecuted += command =>
            {
                _ = Task.Run(() => OnCommandAsync(command));
                return Task.CompletedTask;
            };
            client.MessageReceived += OnMessageAsync;
            client.ButtonExecuted += button =>
            {
                _ = Task.Run(() => OnButtonAsync(button));
                return Task.CompletedTask;
            };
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
                running = [.. sessions.Values.Select(seat => seat.Session).OfType<ConsoleSession>()];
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
                if (sessions.TryGetValue(channel.Id, out PlayerSeat? there) && there.Owner != command.User.Id)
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
            PlayerSeat seat = new(command.User.Id, channel);
            SessionIdentity identity = new(
                    PlayerId: command.User.Id,
                    Username: (command.User as IGuildUser)?.Username ?? command.User.Username,
                    DisplayName: (command.User as IGuildUser)?.DisplayName ?? command.User.GlobalName,
                    Server: command.GuildId is ulong g ? client.GetGuild(g)?.Name ?? "Unknown server" : "Direct Message",
                    Cohort: "Unset",
                    BotStartedAt: DateTimeOffset.UtcNow);
            ConsoleSession session;
            try
            {
                session = ConsoleSession.Start(settings, message => PostAsync(seat, message), onComplete: (facts, result) => SaveSessionAsync(identity, facts, result));
                seat.Session = session;
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't start {settings.Command}: {e.Message}");
                return "The program couldn't be started. Whoever runs the bot has the reason in its console.";
            }
            lock (sessions)
            {
                sessions[channel.Id] = seat;
                channelOf[command.User.Id] = channel.Id;
            }
            _ = WatchAsync(seat, session);
            return channel.Id == command.ChannelId ? "Started. Make your picks here." : $"Started in <#{channel.Id}>. Make your picks there.";
        }
        /// <summary>
        /// Where a session asked for by a command is played: a thread of the player's own when asked in a server's channel, so each player's fight has its own place,
        /// and the place itself when asked in a thread or a direct message, or when a thread can't be made.
        /// The player's thread from an earlier /play is used again if the channel still has it, so a channel doesn't fill with threads of the same name.
        /// </summary>
        private async Task<IMessageChannel> ChannelForAsync(SocketSlashCommand command)
        {
            //In a direct message the channel may not be known yet
            IMessageChannel here = command.Channel is IMessageChannel known ? known : await command.User.CreateDMChannelAsync();
            if (here is IThreadChannel || here is not ITextChannel text)
            {
                return here;
            }
            string player = (command.User as IGuildUser)?.DisplayName ?? command.User.GlobalName ?? command.User.Username;
            string name = $"{player}'s session";
            try
            {
                if (await EarlierThreadAsync(text, name, command.User.Id) is IThreadChannel earlier)
                {
                    return earlier;
                }
            }
            catch (Exception e)
            {
                //Looking through closed threads needs Read Message History. Without it a new thread is made, as before
                Console.WriteLine($"Couldn't look for an earlier thread in #{text.Name}, so a new one is made: {e.Message}");
            }
            try
            {
                IThreadChannel thread = await text.CreateThreadAsync(name, ThreadType.PublicThread, ThreadArchiveDuration.OneHour);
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
        /// The thread an earlier /play made for a player in a channel: one this bot made, with the name a new one would get, that nobody else is playing in.
        /// Open threads are looked at first, then those Discord has closed for being quiet, and a closed one is opened again.
        /// </summary>
        /// <remarks>
        /// A thread is known as the player's by its name, which comes from their name in the server. So after a change of name they get a new thread,
        /// and two players with the same name would share one, though never at the same time.
        /// </remarks>
        /// <returns>The thread, or null if there is none to use again</returns>
        private async Task<IThreadChannel?> EarlierThreadAsync(ITextChannel text, string name, ulong player)
        {
            bool Usable(IThreadChannel thread)
            {
                lock (sessions)
                {
                    return thread.Name == name && thread.OwnerId == client.CurrentUser.Id && !thread.IsLocked
                        && !(sessions.TryGetValue(thread.Id, out PlayerSeat? seat) && seat.Owner != player);
                }
            }
            if (text is not SocketTextChannel channel)
            {
                return null;
            }
            if (channel.Threads.FirstOrDefault(thread => !thread.IsArchived && Usable(thread)) is IThreadChannel open)
            {
                return open;
            }
            //The most recently closed ones only. A player whose thread is further back than that gets a new one
            if ((await channel.GetPublicArchivedThreadsAsync(50, null, null)).FirstOrDefault(Usable) is IThreadChannel closed)
            {
                await closed.ModifyAsync(properties => properties.Archived = false);
                return closed;
            }
            return null;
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
        private async Task WatchAsync(PlayerSeat seat, ConsoleSession session)
        {
            await session.Completion;
            IMessageChannel channel = seat.Channel;
            lock (sessions)
            {
                //Not if the player has already started another in the same place
                if (sessions.TryGetValue(channel.Id, out PlayerSeat? entry) && entry == seat)
                {
                    sessions.Remove(channel.Id);
                }
                if (channelOf.TryGetValue(seat.Owner, out ulong at) && at == channel.Id && !sessions.ContainsKey(at))
                {
                    channelOf.Remove(seat.Owner);
                }
            }
            //Nothing is left to answer them
            await RetireAsync(TakeLive(seat));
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
            PlayerSeat? seat = null;
            lock (sessions)
            {
                if (sessions.TryGetValue(message.Channel.Id, out PlayerSeat? entry) && entry.Owner == message.Author.Id)
                {
                    seat = entry;
                }
            }
            //One line at a time, as a terminal would take it. A message with no text (a picture, say) is nothing to type
            string line = message.Content.Split('\n')[0].Trim();
            if (seat?.Session is ConsoleSession session && line.Length > 0)
            {
                if (session.Survey is not null)
                {
                    line = message.Content.Trim().ReplaceLineEndings(" [n] ");
                }
                session.Send(line);
                //The question has been answered by typing, so its buttons go. Not waited for: it is only tidying
                _ = RetireAsync(TakeLive(seat));
            }
            return Task.CompletedTask;
        }
        /// <summary>
        /// Posts a message of a session's output, with its picture under the text and the buttons the program offers under that.
        /// </summary>
        private async Task PostAsync(PlayerSeat seat, ConsoleMessage message)
        {
            (string text, byte[]? picture, IReadOnlyList<ConsoleButton> buttons) = message;
            if (buttons.Count == 0)
            {
                await SendAsync(seat.Channel, text, picture, null);
                return;
            }
            //New buttons mean a new question, so any still up from the one before are done with
            await RetireAsync(TakeLive(seat));
            List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> posted = [];
            //More than one message holds go under messages of their own, in the same order
            foreach (ConsoleButton[] group in buttons.Chunk(ButtonsInMessage))
            {
                //The text and the picture go with the first, and a message has to have something in it besides buttons
                bool first = posted.Count == 0;
                string content = first && text.Length > 0 ? text : first && picture is not null ? "" : NoText;
                posted.Add((await SendAsync(seat.Channel, content, first ? picture : null, Components(group, null)), group));
            }
            lock (sessions)
            {
                seat.Live = posted;
            }
        }
        /// <summary>
        /// Sends one message: text, with a picture under it if there is one, and buttons under that if there are any.
        /// </summary>
        private static async Task<IUserMessage> SendAsync(IMessageChannel channel, string text, byte[]? picture, MessageComponent? components)
        {
            if (picture is null)
            {
                return await channel.SendMessageAsync(text, components: components, allowedMentions: AllowedMentions.None);
            }
            using MemoryStream file = new(picture);
            return await channel.SendFileAsync(file, PictureFileName, text, components: components, allowedMentions: AllowedMentions.None);
        }
        /// <summary>
        /// Types a pressed button's line into its session, and shows on the message which one was pressed.
        /// </summary>
        private async Task OnButtonAsync(SocketMessageComponent press)
        {
            try
            {
                PlayerSeat? seat;
                IReadOnlyList<ConsoleButton>? buttons = null;
                List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> others = [];
                lock (sessions)
                {
                    if (sessions.TryGetValue(press.Channel.Id, out seat) && seat.Owner == press.User.Id)
                    {
                        buttons = seat.Live.FirstOrDefault(live => live.Message.Id == press.Message.Id).Buttons;
                        if (buttons is not null)
                        {
                            others = [.. seat.Live.Where(live => live.Message.Id != press.Message.Id)];
                            seat.Live = [];
                        }
                    }
                }
                if (seat is not null && seat.Owner != press.User.Id)
                {
                    await press.RespondAsync("Only the player whose fight this is can press these.", ephemeral: true);
                    return;
                }
                if (seat?.Session is not ConsoleSession session || buttons is null
                    || !int.TryParse(press.Data.CustomId.AsSpan(ButtonPrefix.Length), out int index) || index < 0 || index >= buttons.Count)
                {
                    //From a question already answered, or a session that has ended (the bot may have been restarted since)
                    await press.RespondAsync("Those buttons are from an earlier question.", ephemeral: true);
                    return;
                }
                session.Send(buttons[index].Key);
                //This is also the answer Discord waits for, without which the press shows as failed
                await press.UpdateAsync(message => message.Components = Components(buttons, index));
                await RetireAsync(others);
            }
            catch (Exception e)
            {
                Console.WriteLine($"A button press failed: {e.Message}");
            }
        }
        /// <summary>
        /// Takes a seat's live buttons from it, so that they can only be answered or retired once.
        /// </summary>
        private List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> TakeLive(PlayerSeat seat)
        {
            lock (sessions)
            {
                List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> live = seat.Live;
                seat.Live = [];
                return live;
            }
        }
        /// <summary>
        /// Takes the buttons off messages whose question is no longer the one being asked, so that nobody presses one by mistake.
        /// </summary>
        private static async Task RetireAsync(List<(IUserMessage Message, IReadOnlyList<ConsoleButton> Buttons)> retired)
        {
            foreach ((IUserMessage message, _) in retired)
            {
                try
                {
                    await message.ModifyAsync(properties => properties.Components = new ComponentBuilder().Build());
                }
                catch (Exception e)
                {
                    //The message may be gone. The press would be refused anyway, so this is only untidy
                    Console.WriteLine($"Couldn't take old buttons off a message: {e.Message}");
                }
            }
        }
        /// <summary>
        /// Buttons as Discord shows them, five to a row, in the order given.
        /// </summary>
        /// <param name="pressed">The place of the one that was pressed, to show them all as used with that one marked, or null while they can still be pressed</param>
        private static MessageComponent Components(IReadOnlyList<ConsoleButton> buttons, int? pressed)
        {
            ComponentBuilder builder = new();
            for (int i = 0; i < buttons.Count; i++)
            {
                string name = buttons[i].Name.Length > ButtonNameLength ? buttons[i].Name[..(ButtonNameLength - 3)] + "..." : buttons[i].Name;
                //Picks stand out from the rest (about, back, options), which are every key that isn't a number above 0
                bool pick = int.TryParse(buttons[i].Key, out int number) && number > 0;
                ButtonStyle style = pressed == i ? ButtonStyle.Success : pick && pressed is null ? ButtonStyle.Primary : ButtonStyle.Secondary;
                builder.WithButton(name, $"{ButtonPrefix}{i}", style, disabled: pressed is not null, row: i / ButtonsInRow);
            }
            return builder.Build();
        }
        private async Task SaveSessionAsync(SessionIdentity identity, LogRecord facts, SurveyResult result)
        {
            try
            {
                string folder = settings.DataDirectory;
                string path = Path.Combine(folder, $"{identity.PlayerId}.json");

                // Read once: the array we append to doubles as the source for the attempt count.
                JsonArray array = await ReadArrayAsync(path, identity.PlayerId);

                int attempts = 0;
                foreach (JsonNode? entry in array)
                {
                    if (entry is JsonObject obj
                        && obj["Facts"] is JsonObject f
                        && f["Scenario"]?.GetValue<string>() == facts.Scenario)
                    {
                        attempts++;
                    }
                }

                SessionReport report = new(
                    SessionId: Guid.NewGuid().ToString("N"),
                    PlayerId: identity.PlayerId,
                    Username: identity.Username,
                    DisplayName: identity.DisplayName,
                    Server: identity.Server,
                    Cohort: identity.Cohort,
                    ScenariosPlayed: array.Count, 
                    AttemptNumber: attempts + 1,                     // all-time, this one included
                    BotStartedAt: identity.BotStartedAt,
                    FactsReceivedAt: DateTimeOffset.UtcNow,
                    SurveyAnsweredAt: result.AnsweredAt,
                    Facts: facts,
                    Survey: result);

                array.Add(JsonNode.Parse(report.ToJson()));

                Directory.CreateDirectory(folder);
                string temp = path + ".tmp";
                await File.WriteAllTextAsync(temp,
                    array.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, path, overwrite: true);

            }
            catch (Exception e)
            {
                // A reporting failure must not block the player; the console is where it's looked into.
                Console.WriteLine($"A session report couldn't be written for {identity.PlayerId} ({facts.Scenario}): {e}");
            }
        }
        private static async Task<JsonArray> ReadArrayAsync(string path, ulong playerId)
        {
            if (!File.Exists(path))
            {
                return [];
            }
            try
            {
                string text = await File.ReadAllTextAsync(path);
                if (string.IsNullOrWhiteSpace(text))
                {
                    return [];
                }
                return JsonNode.Parse(text)?.AsArray() ?? [];
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException)
            {
                // Preserve what's there rather than silently discarding it.
                string aside = $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddTHHmmssZ}";
                try
                {
                    File.Move(path, aside);
                    Console.WriteLine($"A session file couldn't be read and was kept as {aside}: {e.Message}");
                }
                catch (Exception moveError)
                {
                    Console.WriteLine($"A session file couldn't be read or moved aside ({path}): {moveError.Message}");
                }
                return [];
            }
        }
        /// <summary>
        /// All the key parts of the player saved for later.
        /// </summary>
        /// <param name="PlayerId"></param>
        /// <param name="Username"></param>
        /// <param name="DisplayName"></param>
        /// <param name="Server"></param>
        /// <param name="Cohort"></param>
        /// <param name="BotStartedAt"></param>
        private sealed record SessionIdentity(
            ulong PlayerId,
            string Username,
            string? DisplayName,
            string Server,
            string Cohort,
            DateTimeOffset BotStartedAt);
    }
}
