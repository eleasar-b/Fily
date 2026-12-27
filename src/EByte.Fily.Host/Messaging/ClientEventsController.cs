using System.Runtime.CompilerServices;
using EByte.Fily.Contracts.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Messaging;

/// <summary>
/// The stream of events that the web UI keeps open. It belongs to the host: a stream in a plug-in would
/// keep that plug-in from unloading.
/// </summary>
/// <param name="clientEvents">Gives the events.</param>
/// <param name="hostApplicationLifetime">Tells when the host stops.</param>
[ApiController]
[Tags("Fily")]
internal sealed class ClientEventsController(ClientEvents clientEvents, IHostApplicationLifetime hostApplicationLifetime) : ControllerBase
{
    // Connecting again checks the session, which an open stream does not.
    private static readonly TimeSpan _streamLifetime = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Streams the names of events for the signed-in person as Server-Sent Events, such as
    /// <c>storage-changed</c>: a hint to load that data again. <c>connected</c> comes first, and again when
    /// events may have been lost: load everything. <c>ping</c> only keeps the connection open. The stream
    /// ends after 10 minutes; connect again.
    /// </summary>
    /// <param name="cancellationToken">Ends the stream.</param>
    /// <returns>The events.</returns>
    [HttpGet("/api/events")]
    public ServerSentEventsResult<string> GetEvents(CancellationToken cancellationToken)
    {
        // nginx collects responses before it passes them on unless this header says otherwise.
        Response.Headers["X-Accel-Buffering"] = "no";
        return TypedResults.ServerSentEvents(ReadUntilEndAsync(HttpContext.GetUserAccount().Id, cancellationToken));
    }

    private async IAsyncEnumerable<string> ReadUntilEndAsync(Guid userId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Ends the stream when the host stops too: the shutdown waits for open requests.
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, hostApplicationLifetime.ApplicationStopping);
        cancellationTokenSource.CancelAfter(_streamLifetime);
        await foreach (var eventName in clientEvents.ReadAsync(userId, cancellationTokenSource.Token))
        {
            yield return eventName;
        }
    }
}
