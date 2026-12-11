using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace DiscordHolder
{
    internal static class FactsLine
    {
        private const string Prefix = "@@facts ";

        /// <summary>
        /// Takes the facts line out of a piece of output.
        /// </summary>
        /// <param name="facts">The last facts line's data. Null if the fact is the wrong version or not a JSON fact.</param>
        /// <returns>The output without its facts lines</returns>
        public static string Extract(string text, out LogRecord? facts)
        {
            facts = null;
            List<string> kept = [];
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    string rawFacts = line[Prefix.Length..].Trim();
                    try
                    {
                        using JsonDocument docFact = JsonDocument.Parse(rawFacts);
                        if (docFact.RootElement.ValueKind != JsonValueKind.Object)
                        {
                            //Not a LogRecord, just a hidden message
                            Console.WriteLine(line); //expose it on the console, not in Discord
                            continue; 
                        }
                        if (!docFact.RootElement.TryGetProperty("FactsVersion", out var versionProp))
                        {
                            Console.WriteLine($"Facts version missing. JSON: {rawFacts}");
                            //By putting it in kept, we show this on discord.
                            kept.Add("Survey can't be given, notify admin");
                            continue;
                        }
                        if (versionProp.GetInt32() != LogRecord.CurrentFactsVersion)
                        {
                            Console.WriteLine($"Facts version {versionProp.GetInt32()} but this only supports {LogRecord.CurrentFactsVersion}. JSON: {rawFacts}");
                            kept.Add("Discord bot needs to be updated, notify admin");
                            continue;
                        }
                        //Have we already collected facts? We shouldn't be here again.
                        if (facts is not null)
                        {
                            Console.WriteLine($"Excess facts found, JSON: {rawFacts}");
                            kept.Add("Admin needs to fix the data reporting. The survey will appear anyway, but let the admin know to fix this.");
                            continue;
                        }
                        //Finally, it is ready.
                        facts = docFact.Deserialize<LogRecord>();
                    }
                    catch (JsonException ex)
                    {
                        //Something is wrong with the JSON.
                        Console.WriteLine($"[FactsLine] Ignored malformed @@facts: {ex.Message}");
                        //Add a discord message
                        kept.Add("Tell the admin to check the console for error details.");
                        continue;
                    }
                }
                else
                {
                    kept.Add(line);
                }
            }
            return string.Join('\n', kept);
        }
    }
}
