namespace DiscordHolder
{
    /// <summary>
    /// Holds a console program up to Discord: a bot that starts the program for each player who asks and passes text between the two.
    /// It was made to let friends try the EpsilonCombatEngine's TestMachine, but it knows nothing about it: what it runs is in holder.json.
    /// </summary>
    /// <remarks>
    /// Usage: DiscordHolder [holder.json] [--local]
    /// The bot's token is read from the token file next to the settings file, with the same name and ending in .env (holder.env for holder.json),
    /// as the line DISCORD_BOT_TOKEN=the token. Git ignores every .env file here, so it can't be committed.
    /// With no token file, it is read from the environment variable DISCORD_BOT_TOKEN. The file comes first because it belongs to one bot,
    /// and the variable would be the same for every bot started on the machine.
    /// --local runs one session in this terminal with no Discord at all, printing each message as the bot would post it. It is for checking the settings.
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
            string? given = args.FirstOrDefault(arg => !arg.StartsWith("--"));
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
            string tokenFile = Path.ChangeExtension(path, TokenFileExtension);
            string? token;
            try
            {
                token = TokenFrom(tokenFile);
            }
            catch (IOException e)
            {
                Console.WriteLine($"Couldn't read {tokenFile}: {e.Message}");
                return 1;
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
        /// </summary>
        static async Task<int> RunLocalAsync(HolderSettings settings)
        {
            ConsoleSession session;
            try
            {
                session = ConsoleSession.Start(settings, (message, buttons) =>
                {
                    Console.WriteLine(message);
                    if (buttons.Count > 0)
                    {
                        Console.WriteLine($"(buttons: {string.Join("  ", buttons.Select(button => $"{button.Name} = {button.Key}"))})");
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
