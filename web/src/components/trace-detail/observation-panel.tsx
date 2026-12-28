import { ContentSection } from "@/components/trace-detail/content-section";
import { Badge } from "@/components/ui/badge";
import { formatCost, formatDateTime, formatDuration } from "@/lib/format";
import type { ObservationNode } from "@/lib/trace-detail";

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-muted-foreground text-xs">{label}</dt>
      <dd className="text-sm">{children}</dd>
    </div>
  );
}

function tokens(node: ObservationNode): string {
  if (node.inputTokens === null && node.outputTokens === null && node.totalTokens === null)
    return "–";
  const part = (value: number | null) => (value === null ? "?" : value.toLocaleString("en-US"));
  const total =
    node.totalTokens === null ? "" : ` (total ${node.totalTokens.toLocaleString("en-US")})`;
  return `${part(node.inputTokens)} → ${part(node.outputTokens)}${total}`;
}

/** Everything about the selected observation: facts, the error, and the recorded content. */
export function ObservationPanel({ node }: { node: ObservationNode }) {
  const failed = node.status === "error";

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-2">
        <h2 className="text-lg font-semibold">{node.name ?? `(${node.type})`}</h2>
        <Badge variant="secondary">{node.type}</Badge>
        {failed ? (
          <Badge variant="destructive">Error</Badge>
        ) : (
          <Badge variant="outline">Success</Badge>
        )}
      </div>

      {(failed || node.errorMessage) && (
        <div role="alert" className="border-destructive/50 bg-destructive/10 rounded-lg border p-3">
          <div className="text-destructive text-sm font-semibold">This step failed</div>
          <p className="mt-1 text-sm break-words whitespace-pre-wrap">
            {node.errorMessage ?? "No error message was recorded."}
          </p>
        </div>
      )}

      <dl className="grid grid-cols-2 gap-x-4 gap-y-3 sm:grid-cols-3">
        <Fact label="Started">{formatDateTime(node.startTime)}</Fact>
        <Fact label="Duration">{formatDuration(node.durationMs)}</Fact>
        <Fact label="Model">{node.model ?? "–"}</Fact>
        <Fact label="Provider">{node.provider ?? "–"}</Fact>
        <Fact label="Tokens (in → out)">{tokens(node)}</Fact>
        <Fact label="Cost">{node.cost === null ? "–" : formatCost(node.cost)}</Fact>
      </dl>

      <ContentSection title="Input" value={node.input} />
      <ContentSection title="Output" value={node.output} />
      <ContentSection title="Parameters" value={node.modelParameters} defaultOpen={false} />
      <ContentSection title="Metadata" value={node.metadata} defaultOpen={false} />
    </div>
  );
}
