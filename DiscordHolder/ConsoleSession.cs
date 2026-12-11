using System.Diagnostics;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

namespace DiscordHolder
{
    /// <summary>
    /// One run of the console program, for one player. What the program prints is gathered and handed on in pieces, and each line the player sends is typed into it.
    /// It knows nothing of Discord: where the output goes is a function it is given, so it can be tried from a terminal too.
    /// </summary>
    /// <remarks>
    /// Output is handed on once the program has been quiet for a moment, and not line by line, because a prompt ends with no line break
    /// and a message per line would run into Discord's limit on how fast a bot can post.
    /// Claude written, Romaji approved
    /// </remarks>
    internal sealed class ConsoleSession
    {
        /// <summary>
        /// How long the program has to print nothing before what it has printed is handed on. Long enough that a burst of output stays together,
        /// short enough that a prompt doesn't feel slow.
        /// </summary>
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(350);
        private readonly Process process;
        private readonly Func<ConsoleMessage, Task> post;
        private readonly TimeSpan idleLimit;
        /// <summary>
        /// What the program has printed and hasn't been handed on yet. Also the lock for lastOutput and lastInput.
        /// </summary>
        private readonly StringBuilder pending = new();
        private DateTime lastOutput = DateTime.UtcNow;
        private DateTime lastInput = DateTime.UtcNow;
        private string? stopReason;
        /// <summary>
        /// Done once the program has ended and everything it printed has been handed on. It never fails.
        /// </summary>
        public Task Completion { get; }
        /// <summary>
        /// Why the session was stopped, in words for the player, or null if the program ended by itself.
        /// </summary>
        public string? StopReason
        {
            get
            {
                lock (pending)
                {
                    return stopReason;
                }
            }
        }
        /// <summary>
        /// The currently pending survey
        /// </summary>
        public Survey? Survey { get; set; }
        /// <summary>
        /// Callback when the survey completes
        /// </summary>
        private readonly Func<LogRecord, SurveyResult, Task>? onComplete;
        private readonly List<ConsoleButton> heldMenuButtons = [];
        private ConsoleSession(Process process, Func<ConsoleMessage, Task> post, TimeSpan idleLimit, Func<LogRecord, SurveyResult, Task>? onComplete)
        {
            this.process = process;
            this.post = post;
            this.idleLimit = idleLimit;
            this.onComplete = onComplete;
            Completion = RunAsync();
        }
        /// <summary>
        /// Starts the program.
        /// </summary>
        /// <param name="post">Called with each message of output, one at a time and in order: its text, already cut and fenced for Discord,
        /// and a picture to go under it where the program printed one.
        /// With it come the buttons the program offers for its next line of input: with the last message of what it printed, and none with the others.
        /// The text is empty if the program printed a picture or buttons with no text before them</param>
        /// <param name="onComplete">Callback run when a scenario completes</param>
        /// <exception cref="System.ComponentModel.Win32Exception">If the program can't be started</exception>
        public static ConsoleSession Start(HolderSettings settings, Func<ConsoleMessage, Task> post,
                                   Func<LogRecord, SurveyResult, Task>? onComplete = null)
        {
            ProcessStartInfo info = new()
            {
                FileName = settings.Command,
                WorkingDirectory = settings.WorkingDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                //Without a byte order mark, which the program would read as part of the first line
                StandardInputEncoding = new UTF8Encoding(false),
            };
            foreach (string argument in settings.Arguments)
            {
                info.ArgumentList.Add(argument);
            }
            Process process = Process.Start(info) ?? throw new InvalidOperationException($"{settings.Command} didn't start.");
            return new ConsoleSession(process, post, TimeSpan.FromMinutes(settings.IdleMinutes), onComplete);
        }
        /// <summary>
        /// Types a line into the program. Does nothing if it has already ended.
        /// </summary>
        public void Send(string line)
        {
            lock (pending)
            {
                lastInput = DateTime.UtcNow;
            }
            if (Survey is { } survey)
            {
                survey.Send(line);
                return;
            }
            try
            {
                process.StandardInput.WriteLine(line);
                process.StandardInput.Flush();
            }
            catch (Exception e) when (e is IOException or InvalidOperationException)
            {
            }
        }
        /// <summary>
        /// Tells the program there is nothing more to read, as the end of a piped file would.
        /// </summary>
        public void CloseInput()
        {
            try
            {
                process.StandardInput.Close();
            }
            catch (Exception e) when (e is IOException or InvalidOperationException)
            {
            }
        }
        /// <summary>
        /// Ends the program now, along with anything it started. Does nothing if it has already ended.
        /// </summary>
        /// <param name="reason">Why, in words for the player. The first reason given is the one kept</param>
        public void Stop(string reason)
        {
            lock (pending)
            {
                stopReason ??= reason;
            }
            try
            {
                process.Kill(true);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }
        }
        private async Task RunAsync()
        {
            //Off the caller's thread at once, so starting a session never waits on the program's first output
            await Task.Yield();
            Task readers = Task.WhenAll(PumpAsync(process.StandardOutput), PumpAsync(process.StandardError));
            while (true)
            {
                bool ended = readers.IsCompleted;

                //Check for the survey
                if (Survey is not null)
                {
                    if (ended)
                    {
                        await Survey.AbandonAsync();   // flush partial, write report before the seat is freed
                        break;
                    }
                    await Task.Delay(100);             // hold: no Take, no post; pending accumulates
                    continue;
                }

                //Now run the normal one
                string? text = Take(ended);
                if (text is not null)
                {
                    try
                    {
                        List<ConsoleMessage> messages = Messages(text, out LogRecord? log);
                        bool startingSurvey = log is not null;
                        
                        foreach (ConsoleMessage message in messages)
                        {
                            if (startingSurvey && message.Buttons.Count>0)
                            {
                                heldMenuButtons.AddRange(message.Buttons);
                                await post( message with { Buttons = [] });
                            }
                            else
                            {
                                await post(message);
                            }
                        }
                        if (log is not null) //Would do "startingSurvey" if C# was able to tell that means log is not null.
                        {
                            Survey = new(log, this);
                            _ = Survey.StartAsync();
                        }
                    }
                    catch (Exception e)
                    {
                        //Nowhere left to show the output (the thread was deleted, say), so there is nothing to play on
                        Console.WriteLine($"A session's output couldn't be posted, so it was stopped: {e.Message}");
                        Stop("its output couldn't be posted");
                    }
                }
                else if (ended)
                {
                    break;
                }
                else
                {
                    bool idle;
                    lock (pending)
                    {
                        idle = DateTime.UtcNow - lastInput > idleLimit;
                    }
                    if (idle)
                    {
                        Stop($"nothing was typed for {idleLimit.TotalMinutes:0} minutes");
                    }
                    await Task.Delay(100);
                }
            }
            try
            {
                await process.WaitForExitAsync();
            }
            catch (InvalidOperationException)
            {
            }
            process.Dispose();
        }
        /// <summary>
        /// The messages a piece of output becomes, in order. A picture goes under the text printed before it, in the same message,
        /// and what was printed after it starts a new one. The buttons go under the last.
        /// </summary>
        /// <param name="log">What log record exists from this message.</param>
        private static List<ConsoleMessage> Messages(string output, out LogRecord? log)
        {
            string shown = ButtonLine.Extract(output, out IReadOnlyList<ConsoleButton> buttons);
            shown = FactsLine.Extract(shown, out log);
            List<ConsoleMessage> messages = [];
            foreach ((string? text, string? kind, IReadOnlyList<string>? picture) in PictureBlock.Split(shown))
            {
                if (picture is null)
                {
                    messages.AddRange(OutputChunker.Split(text!).Select(part => new ConsoleMessage(part, null, [])));
                    continue;
                }
                byte[]? image = null;
                try
                {
                    image = kind == PictureBlock.Lanes ? LanePicture.Draw(LaneList.Read(picture)) : AnsiPicture.Draw(picture);
                }
                catch (Exception e)
                {
                    Console.WriteLine($"A picture couldn't be drawn, so it was posted as text: {e.Message}");
                }
                if (image is null)
                {
                    //Nothing in it to draw, which leaves no text either, or it couldn't be drawn, and the lines are still worth reading
                    messages.AddRange(OutputChunker.Split(AnsiPicture.Plain(picture)).Select(part => new ConsoleMessage(part, null, [])));
                }
                else if (messages.Count > 0 && messages[^1].Picture is null)
                {
                    messages[^1] = messages[^1] with { Picture = image };
                }
                else
                {
                    messages.Add(new ConsoleMessage("", image, []));
                }
            }
            if (buttons.Count > 0)
            {
                if (messages.Count == 0)
                {
                    messages.Add(new ConsoleMessage("", null, buttons));
                }
                else
                {
                    messages[^1] = messages[^1] with { Buttons = buttons };
                }
            }
            return messages;
        }
        /// <summary>
        /// Reads one of the program's streams into pending until it closes. By characters and not lines, so a prompt with no line break arrives.
        /// </summary>
        private async Task PumpAsync(StreamReader reader)
        {
            char[] buffer = new char[4096];
            try
            {
                int read;
                while ((read = await reader.ReadAsync(buffer)) > 0)
                {
                    lock (pending)
                    {
                        pending.Append(buffer, 0, read);
                        lastOutput = DateTime.UtcNow;
                    }
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
            }
        }
        /// <summary>
        /// Takes the output that is ready to hand on: all of it once the program has gone quiet or ended,
        /// or the whole lines of it while it is still printing and a message's worth has built up.
        /// A picture the program hasn't finished printing is left, with what follows it, until it has.
        /// </summary>
        /// <returns>The text, or null if nothing is ready</returns>
        private string? Take(bool ended)
        {
            lock (pending)
            {
                if (pending.Length == 0)
                {
                    return null;
                }
                int take = pending.Length;
                if (!ended && DateTime.UtcNow - lastOutput < Quiet)
                {
                    //Several messages' worth, so a long fight an AI plays shows as it goes, while a screen and its prompt, which come in one burst,
                    //stay together and the buttons end up under the prompt
                    if (pending.Length < OutputChunker.Limit * 4)
                    {
                        return null;
                    }
                    take = pending.ToString().LastIndexOf('\n') + 1;
                    if (take == 0)
                    {
                        return null;
                    }
                }
                string text = pending.ToString(0, take);
                if (!ended && PictureBlock.UnfinishedStart(text) is int unfinished and >= 0)
                {
                    //A picture is drawn from all of its lines, so one that is still being printed waits for the rest
                    if (unfinished == 0)
                    {
                        return null;
                    }
                    text = text[..unfinished];
                }
                pending.Remove(0, text.Length);
                return text;
            }
        }
        #region Survey mode
        /// <summary>
        /// Called by the survey once it has its result. Clears survey mode, gives the process a fresh idle window,
        /// and hands the record and result to whoever writes the session report. Then the output the program
        /// printed while the survey was open is posted.
        /// </summary>
        /// <param name="record">The facts of the fight the survey was about</param>
        /// <param name="result">What the player answered, or all nulls if they skipped everything</param>
        internal async Task EndSurveyAsync(LogRecord record, SurveyResult result)
        {
            if (Survey is null)
            {
                return;   // already ended, or never started
            }
            Survey = null;
            try
            {
                if (onComplete is not null) await onComplete(record, result); // DiscordHost builds and writes the SessionReport here
            }
            catch (Exception e)
            {
                Console.WriteLine($"A session report callback threw: {e}");
            }
            finally
            {
                lock (pending) { lastInput = DateTime.UtcNow; }
            }
            //Can we auto advance? If so, send it.
            if (heldMenuButtons.Count==1)
            {
                try
                {
                    process.StandardInput.WriteLine(heldMenuButtons[0].Key);
                    process.StandardInput.Flush();
                }
                catch (Exception e) when (e is IOException or InvalidOperationException)
                {

                    //The process ended already
                }
            }
            //If there's somehow multiple buttons, ask the user.
            if (heldMenuButtons.Count > 1)
            {
                await post(new ConsoleMessage("Select an option:", null, heldMenuButtons));
            }
            heldMenuButtons.Clear();
        }
        public async Task SurveyPost(string prompt)
        {
            foreach (ConsoleMessage message in Messages(prompt, out LogRecord? _))
            {
                await post(message);
            }
        }
        #endregion
    }
}
