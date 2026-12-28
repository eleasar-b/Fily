using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Collects the errors a server logs, each with its exception.</summary>
internal sealed class ErrorLog(LogLevel minimumLevel = LogLevel.Error) : ILoggerProvider, ILogger
{
    /// <summary>Gets the logged errors.</summary>
    public ConcurrentQueue<string> Entries { get; } = new();

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return this;
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel >= minimumLevel;
    }

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            Entries.Enqueue(formatter(state, exception) + Environment.NewLine + exception);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
