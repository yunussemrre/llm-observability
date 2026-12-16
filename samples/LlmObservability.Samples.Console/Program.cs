using System.ClientModel;
using LlmObservability.Sdk;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenAI;

// Sample: two calls (one plain, one streaming) grouped into one trace and sent to the observability server.
// Works with OpenAI and with Ollama (OpenAI-compatible API). Settings come from user-secrets, see CLAUDE.md.
//   OpenAI:ApiKey    required for OpenAI, not needed for Ollama
//   OpenAI:Endpoint  empty = real OpenAI, "http://localhost:11434/v1" = Ollama
//   OpenAI:Model     default gpt-4o-mini (OpenAI); set it for Ollama, e.g. llama3.2

var builder = Host.CreateApplicationBuilder(args);
var configuration = builder.Configuration;

// Keep the console readable: the SDK's HttpClient logs every request at Information level.
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

// The host reads user-secrets only in the Development environment, and "dotnet run" defaults to Production.
configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);

var endpoint = configuration["OpenAI:Endpoint"];
var apiKey = configuration["OpenAI:ApiKey"];
var model = configuration["OpenAI:Model"] is { Length: > 0 } configured ? configured : "gpt-4o-mini";

if (string.IsNullOrWhiteSpace(endpoint) && string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine("Set OpenAI:ApiKey for OpenAI, or OpenAI:Endpoint (e.g. http://localhost:11434/v1) for Ollama.");
    return 1;
}

builder.Services.AddLlmObservability(configuration.GetSection(LlmObservabilityConstants.ConfigurationSection));

builder.Services
    .AddChatClient(_ =>
    {
        var options = new OpenAIClientOptions();
        if (!string.IsNullOrWhiteSpace(endpoint))
        {
            options.Endpoint = new Uri(endpoint);
        }

        // Ollama ignores the key, but the OpenAI client requires a non-empty one.
        var credential = new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? "ollama" : apiKey);
        return new OpenAIClient(credential, options).GetChatClient(model).AsIChatClient();
    })
    .UseLlmObservability();

using var host = builder.Build();
await host.StartAsync();

var chat = host.Services.GetRequiredService<IChatClient>();
var tracer = host.Services.GetRequiredService<ILlmTracer>();

using (var trace = tracer.StartTrace("sample-console", userId: "sample-user", tags: ["sample"]))
{
    Console.WriteLine($"Trace {trace.Id}, model {model}");

    var answer = await chat.GetResponseAsync("In one sentence: what is an LLM trace?");
    Console.WriteLine($"\nAnswer: {answer.Text}");

    Console.Write("\nStreaming: ");
    await foreach (var update in chat.GetStreamingResponseAsync("Name three uses of LLM observability, briefly."))
    {
        Console.Write(update.Text);
    }

    Console.WriteLine();
}

// Stopping the host sends what is still queued (5 s limit).
await host.StopAsync();
return 0;
