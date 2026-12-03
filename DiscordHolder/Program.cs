namespace DiscordHolder
{
    /// <summary>
    /// Holds a console program up to Discord: a bot that starts the program for each player who asks and passes text between the two.
    /// It was made to let friends try the EpsilonCombatEngine's TestMachine, but it knows nothing about it: what it runs is in holder.json.
    /// </summary>
    /// <remarks>
    /// Usage: DiscordHolder [holder.json] [--local]
    ///        DiscordHolder [holder.json] --post document.md --channel name [--replace] [--dry-run]
    /// The bot's token is read from the token file next to the settings file, with the same name and ending in .env (holder.env for holder.json),
    /// as the line DISCORD_BOT_TOKEN=the token. Git ignores every .env file here, so it can't be committed.
    /// With no token file, it is read from the environment variable DISCORD_BOT_TOKEN. The file comes first because it belongs to one bot,
    /// and the variable would be the same for every bot started on the machine.
    /// --local runs one session in this terminal with no Discord at all, printing each message as the bot would post it. It is for checking the settings.
    /// --post posts a Markdown document to the channel with that name, as a run of messages, and ends. It can be used while the bot is running.
    /// --replace first deletes what the bot posted in that channel before, so a newer version leaves one copy. --dry-run prints the messages and posts nothing.
    /// Claude written, Romaji approved.
    /// </remarks>
    internal class Program
    {
        /// <summary>
        /// The environment variable the bot's token is read from.
        /// </summary>
        private const string TokenVariable = "DISCORD_BOT_TOKEN";
        /// <summary>
        /// What a token file ends with. It has the settings file's name and is next to it (holder.env for holder.json),
        /// so two bots, each with its own settings file, each have their own token.
        /// </summary>
        private const string TokenFileExtension = ".env";
        static async Task<int> Main(string[] args)
        {
            string? document = ValueOf(args, "--post");
            string? channel = ValueOf(args, "--channel");
            //Not the document or the channel's name, which also don't start with dashes
            string? given = args.Where((arg, i) => !arg.StartsWith("--") && !(i > 0 && args[i - 1] is "--post" or "--channel")).FirstOrDefault();
            string? path = HolderSettings.Find(given);
            if (path is null)
            {
                Console.WriteLine(given is null ? $"There is no {HolderSettings.FileName} here or in a folder above." : $"There is no file at {given}.");
                return 1;
            }
            HolderSettings settings;
            try
            {
                settings = HolderSettings.Load(path);
            }
            catch (Exception e) when (e is FormatException or IOException)
            {
                Console.WriteLine(e.Message);
                return 1;
            }
            Console.WriteLine($"Settings from {path}");
            if (args.Contains("--post"))
            {
                return await PostAsync(path, document, channel, args.Contains("--replace"), args.Contains("--dry-run"));
            }
            Console.WriteLine($"Each session runs: {settings.Command} {string.Join(' ', settings.Arguments)}");
            if (Path.IsPathFullyQualified(settings.Command) && !File.Exists(settings.Command))
            {
                Console.WriteLine("That program isn't there. The README says how to publish it.");
                return 1;
            }
            if (args.Contains("--local"))
            {
                return await RunLocalAsync(settings);
            }
            if (TokenFor(path) is not string token)
            {
                return 1;
            }
            try
            {
                return await new DiscordHost(settings, token).RunAsync() ? 0 : 1;
            }
            catch (Exception e) when (e is ArgumentException or Discord.Net.HttpException)
            {
                //A token that is mistyped, or was reset in the developer portal since
                Console.WriteLine($"Discord didn't take the token: {e.Message}");
                return 1;
            }
        }
        /// <summary>
        /// What follows an option on the command line, as in --channel name.
        /// </summary>
        /// <returns>The value, or null if the option isn't there or nothing follows it</returns>
        static string? ValueOf(string[] args, string option)
        {
            int at = Array.IndexOf(args, option);
            return at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("--") ? args[at + 1] : null;
        }
        /// <summary>
        /// The bot's token for a settings file: from its token file, or else from the environment. Says where it came from, or why there is none.
        /// </summary>
        /// <returns>The token, or null if there is none</returns>
        static string? TokenFor(string settingsPath)
        {
            string tokenFile = Path.ChangeExtension(settingsPath, TokenFileExtension);
            string? token;
            try
            {
                token = TokenFrom(tokenFile);
            }
            catch (IOException e)
            {
                Console.WriteLine($"Couldn't read {tokenFile}: {e.Message}");
                return null;
            }
            if (token is not null)
            {
                Console.WriteLine($"Token from {tokenFile}");
            }
            else
            {
                token = Environment.GetEnvironmentVariable(TokenVariable)?.Trim();
            }
            if (string.IsNullOrEmpty(token))
            {
                Console.WriteLine($"There is no token. Put the line {TokenVariable}=the token in {tokenFile}, or set the environment variable {TokenVariable}. The README says where to get one.");
                return null;
            }
            return token;
        }
        /// <summary>
        /// Posts a Markdown document to a channel as a run of messages, or with dryRun only prints them, each under a line saying how long it is.
        /// </summary>
        /// <returns>The program's exit code</returns>
        static async Task<int> PostAsync(string settingsPath, string? document, string? channel, bool replace, bool dryRun)
        {
            if (document is null || !File.Exists(document))
            {
                Console.WriteLine(document is null ? "--post needs the document after it: --post document.md" : $"There is no file at {document}.");
                return 1;
            }
            IReadOnlyList<string> messages = MarkdownPosts.Convert(File.ReadAllText(document));
            if (dryRun)
            {
                //A document may hold characters the console's own encoding hasn't got, which would print as question marks
                Console.OutputEncoding = System.Text.Encoding.UTF8;
                for (int i = 0; i < messages.Count; i++)
                {
                    Console.WriteLine($"=== message {i + 1} of {messages.Count}, {messages[i].Length} characters ===");
                    Console.WriteLine(messages[i]);
                }
                Console.WriteLine($"=== nothing was posted: {messages.Count} messages would be ===");
                return 0;
            }
            if (channel is null)
            {
                Console.WriteLine("--post needs the channel to post in: --channel name");
                return 1;
            }
            if (TokenFor(settingsPath) is not string token)
            {
                return 1;
            }
            try
            {
                return await ChannelPoster.PostAsync(token, channel, messages, replace) ? 0 : 1;
            }
            catch (Exception e) when (e is ArgumentException or Discord.Net.HttpException)
            {
                //A wrong token, or the bot isn't allowed to post (or, with --replace, to read the channel's history) there
                Console.WriteLine($"Discord refused: {e.Message}");
                return 1;
            }
        }
        /// <summary>
        /// The token a token file gives: the value of its line DISCORD_BOT_TOKEN=value, with or without quotes around the value.
        /// Blank lines, lines starting with # and lines for other names are passed over.
        /// </summary>
        /// <returns>The token, or null if there is no such file or it has no such line</returns>
        static string? TokenFrom(string file)
        {
            if (!File.Exists(file))
            {
                return null;
            }
            foreach (string line in File.ReadAllLines(file))
            {
                string[] parts = line.Split('=', 2);
                if (parts.Length == 2 && parts[0].Trim() == TokenVariable)
                {
                    string value = parts[1].Trim().Trim('"', '\'').Trim();
                    return value.Length == 0 ? null : value;
                }
            }
            return null;
        }
        /// <summary>
        /// Plays one session in this terminal: what is typed here goes to the program, and each message it would post is printed,
        /// with the buttons that would be under it listed as what each says and the line it sends.
        /// A picture is saved as a file in the temporary folder, and where it is is printed.
        /// </summary>
        static async Task<int> RunLocalAsync(HolderSettings settings)
        {
            ConsoleSession session;
            try
            {
                int pictures = 0;
                session = ConsoleSession.Start(settings, message =>
                {
                    Console.WriteLine(message.Text);
                    if (message.Picture is byte[] picture)
                    {
                        //A terminal can't show it, so it is saved where it can be opened and looked at
                        string folder = Path.Combine(Path.GetTempPath(), "DiscordHolder");
                        Directory.CreateDirectory(folder);
                        string file = Path.Combine(folder, $"picture-{++pictures}.png");
                        File.WriteAllBytes(file, picture);
                        Console.WriteLine($"(picture: {file})");
                    }
                    if (message.Buttons.Count > 0)
                    {
                        Console.WriteLine($"(buttons: {string.Join("  ", message.Buttons.Select(button => $"{button.Name} = {button.Key}"))})");
                    }
                    return Task.CompletedTask;
                });
            }
            catch (Exception e)
            {
                Console.WriteLine($"Couldn't start it: {e.Message}");
                return 1;
            }
            //Reading the terminal blocks, so it has a thread of its own, one that doesn't keep the holder alive once the program has ended
            new Thread(() =>
            {
                while (Console.ReadLine() is string line)
                {
                    session.Send(line);
                }
                session.CloseInput();
            })
            { IsBackground = true }.Start();
            await session.Completion;
            Console.WriteLine(session.StopReason is string reason ? $"The session ended: {reason}." : "The program ended.");
            return 0;
        }
    }
}
