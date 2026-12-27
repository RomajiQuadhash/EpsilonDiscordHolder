using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace DiscordHolder
{
    internal sealed record SurveyResult(
    int? Fun,
    int? Clarity,
    string? PlayAgain,
    string? ConfusingMoment,
    string? ExcitingMoment,
    int StepsAnswered,
    DateTimeOffset? AnsweredAt,
    string Method = "discord")
    {
        public const int CurrentSurveyVersion = 1;
#pragma warning disable CA1822 // Mark members as static (Used for Serializing)
        public int SurveyVersion => CurrentSurveyVersion;
#pragma warning restore CA1822 // Mark members as static

    }

    internal sealed record SessionReport(
        string SessionId,                     // matches LogRecord session if you add one; else new GUID here
        ulong PlayerId,                       // Discord numeric id — the file name
        string Username,
        string? DisplayName,
        string Server,                        // the actual server name.
        string Cohort,
        int ScenariosPlayed,
        int AttemptNumber,                    // What attempt is it at this scenario, across all time
        DateTimeOffset BotStartedAt,          // Or when the program started, when they opened it. Just here it's a bot
        DateTimeOffset FactsReceivedAt,       // When this session ends
        DateTimeOffset? SurveyAnsweredAt,
        LogRecord Facts,
        SurveyResult? Survey)
    {
        public const int CurrentReportVersion = 2; //Not necessarilly the same as Facts Version or Survey version. This is for all the things in SessionReport itself.
        public const string ThisPlayerSource = "discord";
#pragma warning disable CA1822 // Mark members as static (Used for Serializing)
        public int ReportVersion => CurrentReportVersion;
        /// <summary>
        /// Where the player information came from. Here, always discord
        /// </summary>
        public string PlayerSource => ThisPlayerSource;
#pragma warning restore CA1822 // Mark members as static
        public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true, //this is for reading
            DefaultIgnoreCondition = JsonIgnoreCondition.Never, // stable key set
        };
    }
}