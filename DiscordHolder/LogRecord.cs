using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace DiscordHolder
{
    /// <summary>
    /// Stores all the information about a run that is needed to make the JSON, that the engine code knows about.
    /// </summary>
    /// <remarks>Update this after the LogRecord in Epsilon Combat Engine, to be identical except for the namespace and the description here</remarks>
    internal record LogRecord
    {
        public const int CurrentFactsVersion = 1;
#pragma warning disable CA1822 // Mark members as static (Used for Serializing)
        public int FactsVersion => CurrentFactsVersion;
#pragma warning restore CA1822 // Mark members as static
        /// <summary>
        /// File name of the scenario, or null if it was a battle with no scenario.
        /// </summary>
        public string? Scenario { get; init; }
        public ulong Seed { get; init; }
        /// <summary>
        /// If the seed was from the scenario or from --seed. False if it was random
        /// </summary>
        public bool SetSeed { get; init; }
        /// <summary>
        /// Gets the ruleset associated with the current instance.
        /// </summary>
        public required string Ruleset { get; init; }
        /// <summary>
        /// Double or Integer, the number format used for the timeline in this run, since they have some differences in behavior.
        /// </summary>
        public required string TimelineNumberFormat { get; init; }
        /// <summary>
        /// TerminationType of the timeline, turned into a string to be JSON-serializable.
        /// </summary>
        public required string Outcome { get; init; }
        /// <summary>
        /// Gets the number of turns the player took.
        /// </summary>
        public int Turns { get; init; }
        /// <summary>
        /// If the scale of time was changed from the default, what it was changed to, or null if an integer timeline was used (which can't be scaled)
        /// </summary>
        public double? TimeScale { get; init; }
        /// <summary>
        /// How long the run took in timeline units. A string because a timeline could be an int or a double, and only one property should be used for the JSON. The string is always a number
        /// </summary>
        public string UsedTime { get; init; } = "";
        /// <summary>
        /// Gets the list of seconds spent on each prompt.
        /// </summary>
        public IReadOnlyList<double> PromptSeconds { get; init; } = [];
        /// <summary>
        /// How often the player asked for a description of an Option or a Preview. Might split in a later version into two counts
        /// </summary>
        public int QuestionMarkNUses { get; init; }
        /// <summary>
        /// How many times the player used the lane description feature manually, with the "l" key.
        /// </summary>
        public int LanesUses { get; init; }
        /// <summary>
        /// Gets the number of uses of the "coming up" feature manually. None exists yet, it currently always does it automatically, but this is here for when it does exist.
        /// </summary>
        public int ComingUpUses { get; init; }

        public static JsonSerializerOptions Options = new()
        {
            WriteIndented = false,           // one line for the sentinel
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never, // include nulls, so the bot sees the schema
        };
        public string ToJson()
        {
            return System.Text.Json.JsonSerializer.Serialize(this, Options);
        }
    }
}
