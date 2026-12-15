namespace LlmObservability.Sdk;

/// <summary>
/// Groups LLM calls into one named trace. Get it from DI after <c>services.AddLlmObservability(...)</c>.
/// Calls made while no trace is open each get their own automatic trace.
/// </summary>
/// <example>
/// <code>
/// using var trace = tracer.StartTrace("support-reply", userId: "u-42");
/// var draft = await chatClient.GetResponseAsync(question);   // recorded under "support-reply"
/// var final = await chatClient.GetResponseAsync(polish);     // same trace
/// </code>
/// </example>
public interface ILlmTracer
{
    /// <summary>
    /// Opens a trace for the current async flow. Every call made through an observed chat client until the trace
    /// is disposed (including in tasks started from here) is recorded under it. Dispose it to end the trace;
    /// an enclosing trace, if any, becomes current again.
    /// </summary>
    /// <param name="name">What the trace does, e.g. "support-reply". Required.</param>
    /// <param name="userId">Your app's user id, to filter traces by user.</param>
    /// <param name="sessionId">Your app's session or conversation id.</param>
    /// <param name="tags">Free-form labels (at most 50 are kept).</param>
    /// <param name="metadata">Extra values stored as JSON with the trace.</param>
    /// <returns>The open trace. Dispose it (best with <c>using</c>) when the work is done.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    ILlmTrace StartTrace(
        string name,
        string? userId = null,
        string? sessionId = null,
        IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, object?>? metadata = null);
}

/// <summary>An open trace. Disposing it ends the trace and queues it for sending.</summary>
public interface ILlmTrace : IDisposable
{
    /// <summary>The trace id, e.g. to write into your own logs and find the trace in the dashboard.</summary>
    Guid Id { get; }

    /// <summary>The name given to <see cref="ILlmTracer.StartTrace"/>.</summary>
    string Name { get; }
}
