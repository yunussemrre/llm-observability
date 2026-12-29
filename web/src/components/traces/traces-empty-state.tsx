import Link from "next/link";
import { Button } from "@/components/ui/button";

const SNIPPET = `// appsettings.json / user-secrets
//   "LlmObservability": { "Endpoint": "http://localhost:5080", "ApiKey": "llmobs_..." }

builder.Services.AddLlmObservability(builder.Configuration.GetSection("LlmObservability"));

builder.Services
    .AddChatClient(sp => /* your IChatClient, e.g. OpenAI or Ollama */)
    .UseLlmObservability();`;

/** Shown when the project has no traces at all: how to connect the SDK. */
export function NoTracesYet() {
  return (
    <div className="border-border flex flex-col gap-4 rounded-lg border p-6">
      <div>
        <h2 className="text-lg font-semibold">No traces yet</h2>
        <p className="text-muted-foreground text-sm">
          Connect the .NET SDK to this server and make an LLM call. Traces show up here within a few
          seconds.
        </p>
      </div>
      <pre className="bg-muted overflow-x-auto rounded-md p-4 text-xs">{SNIPPET}</pre>
      <p className="text-muted-foreground text-sm">
        The API key belongs to this project. Create one on the{" "}
        <Link href="/settings" className="underline">
          Settings
        </Link>{" "}
        page.
      </p>
    </div>
  );
}

/** Shown when filters are set and nothing matches. */
export function NoMatchingTraces({ onClear }: { onClear: () => void }) {
  return (
    <div className="border-border flex flex-col items-start gap-3 rounded-lg border p-6">
      <div>
        <h2 className="text-lg font-semibold">No traces match</h2>
        <p className="text-muted-foreground text-sm">Try other filters or a wider date range.</p>
      </div>
      <Button variant="outline" size="sm" onClick={onClear}>
        Clear filters
      </Button>
    </div>
  );
}
