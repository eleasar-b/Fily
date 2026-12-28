using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// A mail server on a free local port, without TLS. It keeps the lines clients send, accepts the sign-in of
/// <c>fily</c> with the password <c>s3cret</c>, refuses mail to <see cref="UnknownRecipient"/> and hangs up on
/// <c>QUIT</c> without an answer.
/// </summary>
internal sealed class FakeSmtpServer : IAsyncDisposable
{
    /// <summary>A recipient the server refuses.</summary>
    public const string UnknownRecipient = "unknown@example.com";

    private static readonly string _signIn = "AUTH PLAIN " + Convert.ToBase64String(Encoding.UTF8.GetBytes("\0fily\0s3cret"));

    private readonly TcpListener _tcpListener = new(IPAddress.Loopback, 0);
    private readonly Task _runTask;

    /// <summary>Starts the server.</summary>
    public FakeSmtpServer()
    {
        _tcpListener.Start();
        _runTask = RunAsync();
    }

    /// <summary>Gets the port the server listens on.</summary>
    public int Port => ((IPEndPoint)_tcpListener.LocalEndpoint).Port;

    /// <summary>Gets every line that clients have sent, commands and mails.</summary>
    public ConcurrentQueue<string> Lines { get; } = new();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _tcpListener.Stop();
        await _runTask;
        _tcpListener.Dispose();
    }

    private async Task RunAsync()
    {
        while (true)
        {
            try
            {
                using var tcpClient = await _tcpListener.AcceptTcpClientAsync();
                await ServeAsync(tcpClient.GetStream());
            }
            catch (IOException)
            {
                // The client hung up; the next one may come.
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task ServeAsync(NetworkStream networkStream)
    {
        using var streamReader = new StreamReader(networkStream);
        await using var streamWriter = new StreamWriter(networkStream) { AutoFlush = true, NewLine = "\r\n" };
        await streamWriter.WriteLineAsync("220 fake");
        var isInMail = false;
        while (await streamReader.ReadLineAsync() is { } line)
        {
            Lines.Enqueue(line);
            if (isInMail)
            {
                isInMail = line != ".";
                if (!isInMail)
                {
                    await streamWriter.WriteLineAsync("250 accepted");
                }

                continue;
            }

            if (line == "QUIT")
            {
                return;
            }

            isInMail = line == "DATA";
            await streamWriter.WriteLineAsync(Answer(line));
        }
    }

    private static string Answer(string line)
    {
        return line switch
        {
            "DATA" => "354 go on",
            _ when line.StartsWith("EHLO", StringComparison.Ordinal) => "250-fake\r\n250 AUTH PLAIN",
            _ when line.StartsWith("AUTH", StringComparison.Ordinal) => line == _signIn ? "235 welcome" : "535 wrong user name or password",
            _ when line.StartsWith("RCPT", StringComparison.Ordinal) && line.Contains(UnknownRecipient, StringComparison.Ordinal) => "550 no such mailbox",
            _ => "250 ok",
        };
    }
}
