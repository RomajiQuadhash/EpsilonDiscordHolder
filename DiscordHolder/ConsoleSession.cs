using System.Diagnostics;
using System.Text;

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
        private ConsoleSession(Process process, Func<ConsoleMessage, Task> post, TimeSpan idleLimit)
        {
            this.process = process;
            this.post = post;
            this.idleLimit = idleLimit;
            Completion = RunAsync();
        }
        /// <summary>
        /// Starts the program.
        /// </summary>
        /// <param name="post">Called with each message of output, one at a time and in order: its text, already cut and fenced for Discord,
        /// and a picture to go under it where the program printed one.
        /// With it come the buttons the program offers for its next line of input: with the last message of what it printed, and none with the others.
        /// The text is empty if the program printed a picture or buttons with no text before them</param>
        /// <exception cref="System.ComponentModel.Win32Exception">If the program can't be started</exception>
        public static ConsoleSession Start(HolderSettings settings, Func<ConsoleMessage, Task> post)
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
            return new ConsoleSession(process, post, TimeSpan.FromMinutes(settings.IdleMinutes));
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
                string? text = Take(ended);
                if (text is not null)
                {
                    try
                    {
                        foreach (ConsoleMessage message in Messages(text))
                        {
                            await post(message);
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
        private static List<ConsoleMessage> Messages(string output)
        {
            string shown = ButtonLine.Extract(output, out IReadOnlyList<ConsoleButton> buttons);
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
    }
}
