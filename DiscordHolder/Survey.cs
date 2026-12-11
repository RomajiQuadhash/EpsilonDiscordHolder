using Discord;
using System.Text;

namespace DiscordHolder
{
    /// <summary>
    /// The end-of-fight questions, asked in the session's own thread. To everything outside it, it behaves like the console program did:
    /// it takes a line of input through <see cref="Send"/> (a typed message or a button's key), and it prints its output through
    /// <see cref="ConsoleSession.PostAsync"/>, in the same [name|key] button lines the program uses. So the bot's posting, button,
    /// and retiring machinery all keep working unchanged.
    /// </summary>
    /// <remarks>
    /// Every question can be skipped. If everything is skipped, the result still exists, with every answer null and
    /// <see cref="SurveyResult.StepsAnswered"/> 0 — a player who was asked and declined, which is not the same as a survey
    /// that never appeared (in which case the whole <see cref="SurveyResult"/> is null). A timeout records whatever was
    /// answered so far, the same way.
    /// Deepseek written, Romaji approved after some edits
    /// </remarks>
    internal sealed class Survey(LogRecord record, ConsoleSession session)
    {
        /// <summary>The questions, in the order they are asked. Each is one step of <see cref="step"/>.</summary>
        private enum Question { Fun, Clarity, PlayAgain, Confusing, Exciting, Finished }

        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

        private readonly LogRecord record = record;
        private readonly ConsoleSession session = session;
        private readonly CancellationTokenSource abandoned = new();
        private readonly TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private Question step = Question.Fun;
        private SurveyResult result = new(
            Fun: null,
            Clarity: null,
            PlayAgain: null,
            ConfusingMoment: null,
            ExcitingMoment: null,
            StepsAnswered: 0,
            AnsweredAt: null);

        private int finishClaimed;

        /// <summary>
        /// True once the survey has recorded its result, whether by answering, skipping, or timing out. Nothing more is asked after that.
        /// </summary>
        public bool Done => Volatile.Read(ref finishClaimed) != 0;

        /// <summary>
        /// Asks the first question and starts the timeout. Returns once the first question is posted; the rest follow on answers.
        /// </summary>
        public async Task StartAsync()
        {
            _ = TimeOutAsync();
            await AskAsync();
        }

        /// <summary>
        /// Takes one line the player sent: a typed message, or a button's key. Ignored once the survey is done.
        /// </summary>
        public void Send(string line)
        {
            if (Done)
            {
                return;
            }
            string text = line.Trim();
            switch (step)
            {
                case Question.Fun when TakeRating(text, out int? fun):
                    result = result with { Fun = fun, StepsAnswered = result.StepsAnswered + 1 };
                    Advance(Question.Clarity);
                    break;
                case Question.Clarity when TakeRating(text, out int? clarity):
                    result = result with { Clarity = clarity, StepsAnswered = result.StepsAnswered + 1 };
                    Advance(Question.PlayAgain);
                    break;
                case Question.PlayAgain when TakeAgain(text, out string? again):
                    result = result with { PlayAgain = again, StepsAnswered = result.StepsAnswered + 1 };
                    Advance(Question.Confusing);
                    break;
                case Question.Confusing when IsSkip(text) || text.Length > 0:
                    result = result with
                    {
                        ConfusingMoment = IsSkip(text) ? null : text,
                        StepsAnswered = result.StepsAnswered + 1,
                    };
                    Advance(Question.Exciting);
                    break;
                case Question.Exciting when IsSkip(text) || text.Length > 0:
                    result = result with
                    {
                        ExcitingMoment = IsSkip(text) ? null : text,
                        StepsAnswered = result.StepsAnswered + 1,
                    };
                    Advance(Question.Finished);
                    break;
                    // Anything else (a stray word, a button from an earlier question) is ignored, and the same question stays up.
            }
        }

        /// <summary>
        /// Moves to the next question, or finishes when there is none.
        /// </summary>
        private void Advance(Question next)
        {
            step = next;
            if (next == Question.Finished)
            {
                _ = FinishAsync();
                return;
            }
            _ = AskAsync();
        }

        /// <summary>
        /// Posts the current question, with its buttons. Uses the session's own posting path, so the output is fenced, chunked,
        /// and given buttons exactly as the program's would be.
        /// </summary>
        private async Task AskAsync()
        {
            string prompt = step switch
            {
                Question.Fun => "How fun was that fight? \n[1|1] [2|2] [3|3] [4|4] [5|5] [Skip|.]",
                Question.Clarity => "How clear was it what was happening and what to do? \n[1|1] [2|2] [3|3] [4|4] [5|5] [Skip|.]",
                Question.PlayAgain => "Would you play this scenario again? \n[Yes|y] [Maybe|m] [No|n] [Skip|.]",
                Question.Confusing => "What was the most confusing moment? Type a sentence, or skip. \n[Skip|.]",
                Question.Exciting => "What was the most exciting moment? Type a sentence, or skip. \n[Skip|.]",
                _ => ""
            };
            await session.SurveyPost(prompt);
        }

        /// <summary>
        /// Records whatever has been answered when the player has been quiet for <see cref="Timeout"/>.
        /// </summary>
        private async Task TimeOutAsync()
        {
            try
            {
                await Task.Delay(Timeout, abandoned.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }
            if (Done)
            {
                return;
            }
            await session.SurveyPost("The survey timed out, so what you answered has been saved.");
            await FinishAsync();
        }

        /// <summary>
        /// Hands the result back, once. The session then posts anything the program printed while the survey was open.
        /// </summary>
        private async Task FinishAsync()
        {
            if (Interlocked.Exchange(ref finishClaimed, 1) != 0)
            {
                return;
            }
            abandoned.Cancel();
            result = result with { AnsweredAt = DateTimeOffset.UtcNow };
            await session.EndSurveyAsync(record, result);
            finished.TrySetResult();
        }
        public Task AbandonAsync() => FinishAsync();
        /// <summary>
        /// A rating line: a number from 1 to 5, or skip, which leaves it unanswered but counts as answered.
        /// </summary>
        private static bool TakeRating(string text, out int? rating)
        {
            if (IsSkip(text))
            {
                rating = null;
                return true;
            }
            if (int.TryParse(text, out int value) && value is >= 1 and <= 5)
            {
                rating = value;
                return true;
            }
            rating = null;
            return false;
        }

        /// <summary>
        /// A would-play-again line: yes, maybe, or no, or skip.
        /// </summary>
        private static bool TakeAgain(string text, out string? again)
        {
            if (IsSkip(text))
            {
                again = null;
                return true;
            }
            string lowered = text.ToLowerInvariant();
            if (lowered is "yes" or "maybe" or "no")
            {
                again = lowered;
                return true;
            }
            if (lowered is "y" or "m" or "n")
            {
                again = lowered switch { "y" => "yes", "m" => "maybe", _ => "no" };
                return true;
            }
            again = null;
            return false;
        }

        private static bool IsSkip(string text) =>
             text.Equals(".", StringComparison.OrdinalIgnoreCase)
             || text.Equals("skip", StringComparison.OrdinalIgnoreCase);
    }
}