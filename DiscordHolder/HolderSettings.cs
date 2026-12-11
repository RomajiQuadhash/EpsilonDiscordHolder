using System.Text.Json;

namespace DiscordHolder
{
    /// <summary>
    /// What the holder runs and how much of it: the console program, its arguments, and the limits on sessions.
    /// Read from holder.json. The bot's token is not in it, so the file can be committed: the token comes from the environment.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal sealed class HolderSettings
    {
        /// <summary>
        /// The name of the settings file looked for when no path is given.
        /// </summary>
        public const string FileName = "holder.json";

        public string DataDirectory = Path.Combine(GetRepoRoot(), "data");
        /// <summary>
        /// The program to start for each session. A relative path is taken from the folder the settings file is in.
        /// </summary>
        public string Command { get; set; } = "";
        /// <summary>
        /// The arguments it is started with, one per entry. Players can't change them: only what they type afterwards reaches the program.
        /// </summary>
        public List<string> Arguments { get; set; } = [];
        /// <summary>
        /// The folder the program is started in. A relative path is taken from the folder the settings file is in. Left out, it is the program's own folder.
        /// </summary>
        public string? WorkingDirectory { get; set; }
        /// <summary>
        /// How many sessions can run at once. Each is a process on this machine, so this is what keeps a busy server from filling it.
        /// </summary>
        public int MaxSessions { get; set; } = 8;
        /// <summary>
        /// How many minutes a session can go without its player typing before it is stopped, so a fight someone walked away from doesn't hold a place forever.
        /// </summary>
        public int IdleMinutes { get; set; } = 30;
        /// <summary>
        /// What /play is said to do, in Discord's list of commands.
        /// </summary>
        public string PlayDescription { get; set; } = "Start the program in a thread of your own";
        /// <summary>
        /// The name of the only channel in a server where /play works, without the #, so fights stay in one place. A thread counts as the channel it is in.
        /// Empty for anywhere. Direct messages to the bot are never limited by it.
        /// </summary>
        public string Channel { get; set; } = "";
        /// <summary>
        /// Posted at the start of each session, before the program's own output. For what a player needs to know that the program doesn't say.
        /// </summary>
        public string Intro { get; set; } = "";
        /// <summary>
        /// Finds the settings file: the path given, or holder.json in the working directory or the program's own, or in a folder above either.
        /// </summary>
        /// <returns>The file's full path, or null if there is none</returns>
        public static string? Find(string? given)
        {
            if (given is not null)
            {
                return File.Exists(given) ? Path.GetFullPath(given) : null;
            }
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? at = new(start); at is not null; at = at.Parent)
                {
                    string candidate = Path.Combine(at.FullName, FileName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            return null;
        }
        /// <summary>
        /// Reads a settings file and makes its relative paths full ones, from the folder the file is in.
        /// </summary>
        /// <exception cref="FormatException">If the file isn't valid, or names no command</exception>
        public static HolderSettings Load(string path)
        {
            HolderSettings? settings;
            try
            {
                settings = JsonSerializer.Deserialize<HolderSettings>(File.ReadAllText(path), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                });
            }
            catch (JsonException e)
            {
                throw new FormatException($"{path} isn't valid: {e.Message}");
            }
            if (settings is null || settings.Command.Length == 0)
            {
                throw new FormatException($"{path} has no \"command\".");
            }
            string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
            //A bare name like "dotnet" is left for the PATH to find. Anything with a folder in it is a path
            if (settings.Command.Contains('/') || settings.Command.Contains('\\'))
            {
                settings.Command = Path.GetFullPath(settings.Command, folder);
            }
            settings.WorkingDirectory = settings.WorkingDirectory is null
                ? (Path.IsPathFullyQualified(settings.Command) ? Path.GetDirectoryName(settings.Command) : folder)
                : Path.GetFullPath(settings.WorkingDirectory, folder);
            return settings;
        }
        /// <summary>
        /// Locates the repository root directory.
        /// </summary>
        /// <remarks>The search starts from the application base directory and walks up through its parent
        /// directories.</remarks>
        /// <returns>The directory containing a README.md file or a <c>.git</c> folder; otherwise, the application base directory.</returns>
        public static string GetRepoRoot()
        {
            string? dir = AppContext.BaseDirectory;
            while (dir is not null)
            {
                // Look for a marker that means "this is the repo root". 
                // Checking for the readme file or the .git folder are the most reliable.
                if (Directory.GetFiles(dir, "README.md").Length > 0 || Directory.Exists(Path.Combine(dir, ".git")))
                {
                    return dir;
                }
                dir = Path.GetDirectoryName(dir);
            }

            // Fallback if it can't find the root (e.g., published as a standalone exe)
            return AppContext.BaseDirectory;
        }
    }
}
