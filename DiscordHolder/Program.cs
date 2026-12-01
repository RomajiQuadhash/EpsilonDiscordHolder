namespace DiscordHolder
{
    /// <summary>
    /// Holds a console program up to Discord: a bot that starts the program for each player who asks and passes text between the two.
    /// It was made to let friends try the EpsilonCombatEngine's TestMachine, but it knows nothing about it: what it runs is in holder.json.
    /// </summary>
    /// <remarks>
    /// Usage: DiscordHolder [holder.json] [--local]
    /// The bot's token is read from the environment variable DISCORD_BOT_TOKEN, so it is never in a file that could be committed.
    /// --local runs one session in this terminal with no Discord at all, printing each message as the bot would post it. It is for checking the settings.
    /// Claude written, Romaji approved.
    /// </remarks>
    internal class Program
    {
        /// <summary>
        /// The environment variable the bot's token is read from.
        /// </summary>
        private const string TokenVariable = "DISCORD_BOT_TOKEN";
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
            string? token = Environment.GetEnvironmentVariable(TokenVariable);
            if (string.IsNullOrWhiteSpace(token))
            {
                Console.WriteLine($"Set the environment variable {TokenVariable} to the bot's token first. The README says where to get one.");
                return 1;
            }
            await new DiscordHost(settings, token.Trim()).RunAsync();
            return 0;
        }
        /// <summary>
        /// Plays one session in this terminal: what is typed here goes to the program, and each message it would post is printed.
        /// </summary>
        static async Task<int> RunLocalAsync(HolderSettings settings)
        {
            ConsoleSession session;
            try
            {
                session = ConsoleSession.Start(settings, message =>
                {
                    Console.WriteLine(message);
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
