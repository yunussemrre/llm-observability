import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { formatCost, formatCount, formatLatency, formatPercent } from "@/lib/format";
import type { MetricsOverview } from "@/lib/metrics";

function Kpi({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card className="gap-2 py-4">
      <CardHeader className="px-4">
        <CardTitle className="text-muted-foreground text-sm font-medium">{label}</CardTitle>
      </CardHeader>
      <CardContent className="px-4">
        <div className="text-2xl font-semibold tracking-tight">{value}</div>
        {hint && <div className="text-muted-foreground mt-1 text-xs">{hint}</div>}
      </CardContent>
    </Card>
  );
}

export function KpiCards({ overview }: { overview: MetricsOverview }) {
  return (
    <div className="grid grid-cols-2 gap-4 md:grid-cols-3 lg:grid-cols-6">
      <Kpi label="Traces" value={formatCount(overview.traceCount)} />
      <Kpi
        label="Error rate"
        value={formatPercent(overview.errorRate)}
        hint={`${formatCount(overview.errorTraceCount)} failed`}
      />
      <Kpi label="Cost" value={formatCost(overview.cost)} />
      <Kpi
        label="Tokens"
        value={formatCount(overview.inputTokens + overview.outputTokens)}
        hint={`${formatCount(overview.inputTokens)} in · ${formatCount(overview.outputTokens)} out`}
      />
      <Kpi label="Avg latency" value={formatLatency(overview.avgLatencyMs)} />
      <Kpi label="p95 latency" value={formatLatency(overview.p95LatencyMs)} />
    </div>
  );
}

export function KpiCardsSkeleton() {
  return (
    <div
      className="grid grid-cols-2 gap-4 md:grid-cols-3 lg:grid-cols-6"
      aria-busy="true"
      aria-label="Loading the key numbers"
    >
      {Array.from({ length: 6 }, (_, i) => (
        <Skeleton key={i} className="h-24 rounded-xl" />
      ))}
    </div>
  );
}
