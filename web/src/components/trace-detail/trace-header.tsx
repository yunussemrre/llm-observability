import Link from "next/link";
import { ContentSection } from "@/components/trace-detail/content-section";
import { Badge } from "@/components/ui/badge";
import { formatCost, formatDateTime, formatDuration, formatTokens } from "@/lib/format";
import type { TraceDetail } from "@/lib/trace-detail";

export function TraceHeader({ trace, projectId }: { trace: TraceDetail; projectId: string }) {
  return (
    <div className="flex flex-col gap-4">
      <Link
        href={`/traces?project=${projectId}`}
        className="text-muted-foreground text-sm hover:underline"
      >
        ← Traces
      </Link>
      <div className="flex flex-wrap items-center gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">{trace.name ?? "(unnamed)"}</h1>
        {trace.hasError ? (
          <Badge variant="destructive">Error</Badge>
        ) : (
          <Badge variant="outline">Success</Badge>
        )}
        {trace.tags.map((tag) => (
          <Badge key={tag} variant="secondary">
            {tag}
          </Badge>
        ))}
      </div>
      <dl className="grid grid-cols-2 gap-x-6 gap-y-3 sm:grid-cols-3 lg:grid-cols-6">
        <Stat label="Started">{formatDateTime(trace.startTime)}</Stat>
        <Stat label="Duration">{formatDuration(trace.durationMs)}</Stat>
        <Stat label="User">{trace.userId ?? "–"}</Stat>
        <Stat label="Session">{trace.sessionId ?? "–"}</Stat>
        <Stat label="Tokens (in → out)">
          {formatTokens(trace.totalInputTokens, trace.totalOutputTokens)}
        </Stat>
        <Stat label="Cost">{formatCost(trace.totalCost)}</Stat>
      </dl>
      {trace.metadata !== null && trace.metadata !== undefined && (
        <ContentSection title="Trace metadata" value={trace.metadata} defaultOpen={false} />
      )}
    </div>
  );
}

function Stat({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-muted-foreground text-xs">{label}</dt>
      <dd className="text-sm break-words">{children}</dd>
    </div>
  );
}
