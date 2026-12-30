using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameZombie.Net
{
    internal enum MailboxState : byte { Opening, Open, Failed }

    /// <summary>Passes short texts on between all who know a topic. Nothing is kept, and a text may get lost. For one thread.</summary>
    internal interface IMailbox : IDisposable
    {
        /// <summary>Failed is not the end: it goes on trying.</summary>
        MailboxState State { get; }
        /// <summary>The last thing that went wrong, for the log. Null when nothing has. It names no topic.</summary>
        string Trouble { get; }
        void Post(string text);
        /// <summary>Also gets what this end has posted itself.</summary>
        bool TryTake(out string text);
    }

    /// <summary>Several mailboxes as one: what one of them passes on has arrived.</summary>
    internal sealed class Mailboxes : IMailbox
    {
        private readonly List<IMailbox> _all = new List<IMailbox>();

        public Mailboxes(IEnumerable<string> servers, string topic)
        {
            foreach (string server in servers) _all.Add(new NtfyMailbox(server, topic));
        }

        public MailboxState State
        {
            get
            {
                var best = MailboxState.Failed;
                foreach (IMailbox box in _all)
                    if (box.State == MailboxState.Open) return MailboxState.Open;
                    else if (box.State == MailboxState.Opening) best = MailboxState.Opening;
                return best;
            }
        }

        public string Trouble
        {
            get
            {
                foreach (IMailbox box in _all) if (box.Trouble != null) return box.Trouble;
                return null;
            }
        }

        public void Post(string text)
        {
            foreach (IMailbox box in _all) if (box.State == MailboxState.Open) box.Post(text);
        }

        public bool TryTake(out string text)
        {
            foreach (IMailbox box in _all) if (box.TryTake(out text)) return true;
            text = null;
            return false;
        }

        public void Dispose()
        {
            foreach (IMailbox box in _all) box.Dispose();
        }
    }

    /// <summary>
    /// A topic on a server that speaks ntfy (https://docs.ntfy.sh). One request stays open and brings a line of JSON for every
    /// text; every text that leaves is a request of its own. The server is asked to keep nothing and to tell no phone.
    /// It sees the address of this machine, the topic and texts it cannot read.
    /// </summary>
    internal sealed class NtfyMailbox : IMailbox
    {
        // The server says something every 45 seconds. It allows 60 requests at once and 250 texts a day, and asks not to be hurried.
        private const int QuietSeconds = 75, PostSeconds = 10, ConnectSeconds = 12, FirstWaitSeconds = 2, LongestWaitSeconds = 60, BusyWaitSeconds = 60;
        private const int PostsAtOnce = 12, LongestLine = 8192, MostWaiting = 64;
        private const float SecondsPerPost = 20f;

        private static readonly Regex Message = new Regex("\"event\"\\s*:\\s*\"message\"", RegexOptions.CultureInvariant);
        private static readonly Regex Body = new Regex("\"message\"\\s*:\\s*\"([A-Za-z0-9_-]{16,4096})\"", RegexOptions.CultureInvariant);

        private readonly Uri _topic, _stream;
        private readonly Task<HttpClient> _client;
        private readonly ConcurrentQueue<string> _in = new ConcurrentQueue<string>();
        private readonly CancellationTokenSource _end = new CancellationTokenSource();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private volatile MailboxState _state;
        private volatile string _trouble;
        private float _allowance = PostsAtOnce;
        private double _allowed;

        public NtfyMailbox(string server, string topic)
        {
            _topic = new Uri(server.TrimEnd('/') + "/" + topic);
            _stream = new Uri(_topic + "/json");
            // The first one of a game loads a good part of the network library, and nobody shall notice that.
            _client = Task.Run(OpenClient);
            Task.Run(Listen);
        }

        private HttpClient OpenClient()
        {
            // The open request holds one connection, and by default there are only two.
            ServicePointManager.FindServicePoint(_topic).ConnectionLimit = 8;
            return new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
        }

        public MailboxState State => _state;
        public string Trouble => _trouble;

        public bool TryTake(out string text) => _in.TryDequeue(out text);

        public void Post(string text)
        {
            double now = _clock.Elapsed.TotalSeconds;
            _allowance = Math.Min(PostsAtOnce, _allowance + (float)(now - _allowed) / SecondsPerPost);
            _allowed = now;
            if (_allowance < 1f || _end.IsCancellationRequested) return;
            _allowance -= 1f;
            Task.Run(() => Send(text));
        }

        private async Task Send(string text)
        {
            try
            {
                HttpClient client = await _client.ConfigureAwait(false);
                using (var request = new HttpRequestMessage(HttpMethod.Post, _topic) { Content = new StringContent(text, Encoding.ASCII) })
                using (var patience = CancellationTokenSource.CreateLinkedTokenSource(_end.Token))
                {
                    request.Headers.TryAddWithoutValidation("Cache", "no");
                    request.Headers.TryAddWithoutValidation("Firebase", "no");
                    patience.CancelAfter(TimeSpan.FromSeconds(PostSeconds));
                    using (HttpResponseMessage response = await client.SendAsync(request, patience.Token).ConfigureAwait(false))
                        if (!response.IsSuccessStatusCode) _trouble = "post: HTTP " + (int)response.StatusCode;
                }
            }
            catch (Exception error)
            {
                if (!_end.IsCancellationRequested) _trouble = "post: " + Named(error);
            }
        }

        private async Task Listen()
        {
            int wait = FirstWaitSeconds;
            while (!_end.IsCancellationRequested)
            {
                int pause = wait;
                try
                {
                    HttpClient client = await _client.ConfigureAwait(false);
                    using (var request = new HttpRequestMessage(HttpMethod.Get, _stream))
                    using (var patience = CancellationTokenSource.CreateLinkedTokenSource(_end.Token))
                    {
                        patience.CancelAfter(TimeSpan.FromSeconds(ConnectSeconds));
                        using (HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, patience.Token).ConfigureAwait(false))
                        {
                            if (response.IsSuccessStatusCode)
                            {
                                patience.CancelAfter(Timeout.InfiniteTimeSpan);
                                using (Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                    if (await Read(stream).ConfigureAwait(false)) pause = wait = FirstWaitSeconds;
                                _trouble = "the server hung up";
                            }
                            else
                            {
                                _trouble = "listen: HTTP " + (int)response.StatusCode;
                                if ((int)response.StatusCode == 429) pause = BusyWaitSeconds;
                            }
                        }
                    }
                }
                catch (Exception error)
                {
                    _trouble = "listen: " + Named(error);
                }
                if (_end.IsCancellationRequested) return;
                _state = MailboxState.Failed;
                wait = Math.Min(LongestWaitSeconds, wait * 2);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(pause), _end.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        /// <summary>Until the stream ends or nothing comes any more. True when it worked for a while.</summary>
        private async Task<bool> Read(Stream stream)
        {
            var buffer = new byte[2048];
            var line = new StringBuilder();
            bool opened = false;
            while (true)
            {
                Task<int> read = stream.ReadAsync(buffer, 0, buffer.Length, _end.Token);
                if (await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(QuietSeconds), _end.Token)).ConfigureAwait(false) != read)
                {
                    // Closing the stream ends the read, and nobody waits for what it says.
                    _ = read.ContinueWith(late => late.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    return opened;
                }
                int count = await read.ConfigureAwait(false);
                if (count <= 0) return opened;
                for (int i = 0; i < count; i++)
                {
                    if (buffer[i] != '\n')
                    {
                        if (line.Length < LongestLine) line.Append((char)buffer[i]);
                        continue;
                    }
                    if (line.Length > 1 && line.Length < LongestLine)
                    {
                        // The first line says that the topic is open from now on.
                        opened = true;
                        _state = MailboxState.Open;
                        if (TryReadLine(line.ToString(), out string text) && _in.Count < MostWaiting) _in.Enqueue(text);
                    }
                    line.Clear();
                }
            }
        }

        /// <summary>Texts of this game need no escapes, so anything that has some is of somebody else.</summary>
        internal static bool TryReadLine(string line, out string text)
        {
            Match body = Message.IsMatch(line) ? Body.Match(line) : System.Text.RegularExpressions.Match.Empty;
            text = body.Success ? body.Groups[1].Value : null;
            return body.Success;
        }

        /// <summary>The innermost reason, without the address that was asked for.</summary>
        private static string Named(Exception error)
        {
            while (error.InnerException != null) error = error.InnerException;
            string name = error.GetType().Name;
            // A machine that does not know who has signed the server is told apart from one without a network. The text names no address.
            return name + (error is System.Net.Sockets.SocketException socket ? " " + socket.SocketErrorCode : name.StartsWith("Tls", StringComparison.Ordinal) ? " " + error.Message : "");
        }

        public void Dispose()
        {
            if (_end.IsCancellationRequested) return;
            _end.Cancel();
            _client.ContinueWith(made => made.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        }
    }
}
