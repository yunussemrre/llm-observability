"use client";

import { useQuery } from "@tanstack/react-query";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useMemo } from "react";
import { KpiCards, KpiCardsSkeleton } from "@/components/overview/kpi-cards";
import { ModelsTable } from "@/components/overview/models-table";
import { OverviewSection } from "@/components/overview/overview-section";
import { UsersTable } from "@/components/overview/users-table";
import { UsageChart } from "@/components/overview/usage-chart";
import { TracesTable } from "@/components/traces/traces-table";
import {
  RANGES,
  fetchModels,
  fetchOverview,
  fetchTimeseries,
  fetchTopTraces,
  fetchUsers,
  parseRange,
  pivotByDay,
  rangeFrom,
  type RangeId,
} from "@/lib/metrics";
import { fetchProjects } from "@/lib/traces";

const selectClass = "border-input h-9 rounded-md border bg-transparent px-3 text-sm";

/** The overview page: the project and the date range live in the URL, a change refetches every section. */
export function OverviewView() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const projects = useQuery({ queryKey: ["projects"], queryFn: fetchProjects });
  const range = parseRange(searchParams.get("range"));

  function update(next: { project?: string; range?: RangeId }) {
    const params = new URLSearchParams();
    const project = next.project ?? searchParams.get("project");
    if (project) params.set("project", project);
    params.set("range", next.range ?? range);
    router.replace(`${pathname}?${params.toString()}`);
  }

  if (projects.isPending) {
    return <p className="text-muted-foreground text-sm">Loading…</p>;
  }

  if (projects.isError) {
    return (
      <p role="alert" className="text-sm text-red-600 dark:text-red-400">
        Could not load the projects: {projects.error.message}
      </p>
    );
  }

  if (projects.data.length === 0) {
    return (
      <p className="text-muted-foreground text-sm">
        There is no project yet. Start the server in the Development environment on an empty
        database to get a default project and an API key.
      </p>
    );
  }

  const selected =
    projects.data.find((p) => p.id === searchParams.get("project")) ?? projects.data[0]!;

  return (
    <div className="flex flex-col gap-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold tracking-tight">Overview</h1>
        <div className="flex items-center gap-3">
          {projects.data.length > 1 ? (
            <select
              aria-label="Project"
              className={selectClass}
              value={selected.id}
              onChange={(e) => update({ project: e.target.value })}
            >
              {projects.data.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
          ) : (
            <span className="text-muted-foreground text-sm">{selected.name}</span>
          )}
          <select
            aria-label="Date range"
            className={selectClass}
            value={range}
            onChange={(e) => update({ range: parseRange(e.target.value) })}
          >
            {RANGES.map((r) => (
              <option key={r.id} value={r.id}>
                {r.label}
              </option>
            ))}
          </select>
        </div>
      </div>
      <OverviewBody projectId={selected.id} range={range} />
    </div>
  );
}

function OverviewBody({ projectId, range }: { projectId: string; range: RangeId }) {
  const overview = useQuery({
    queryKey: ["metrics", "overview", projectId, range],
    queryFn: () => fetchOverview(projectId, range),
  });
  const timeseries = useQuery({
    queryKey: ["metrics", "timeseries", projectId, range],
    queryFn: () => fetchTimeseries(projectId, range),
  });
  const models = useQuery({
    queryKey: ["metrics", "models", projectId, range],
    queryFn: () => fetchModels(projectId, range),
  });
  const users = useQuery({
    queryKey: ["metrics", "users", projectId, range],
    queryFn: () => fetchUsers(projectId, range),
  });
  const topTraces = useQuery({
    queryKey: ["metrics", "top-traces", projectId, range],
    queryFn: () => fetchTopTraces(projectId, range),
  });

  // Fixed per range, so the chart does not rebuild on every render.
  const window = useMemo(() => ({ from: rangeFrom(range), to: new Date() }), [range]);
  const cost = useMemo(
    () => pivotByDay(timeseries.data ?? [], "cost", window.from, window.to),
    [timeseries.data, window],
  );
  const calls = useMemo(
    () => pivotByDay(timeseries.data ?? [], "calls", window.from, window.to),
    [timeseries.data, window],
  );

  if (overview.isError) {
    return (
      <div
        role="alert"
        className="border-border flex flex-col items-start gap-3 rounded-lg border p-6"
      >
        <p className="text-sm text-red-600 dark:text-red-400">
          Could not load the overview: {overview.error.message}
        </p>
        <button className="text-sm underline" onClick={() => void overview.refetch()}>
          Retry
        </button>
      </div>
    );
  }

  if (overview.isPending) {
    return <KpiCardsSkeleton />;
  }

  if (overview.data.traceCount === 0) {
    return (
      <div className="border-border flex flex-col gap-1 rounded-lg border border-dashed p-8">
        <h2 className="text-lg font-semibold">No traces in this period</h2>
        <p className="text-muted-foreground text-sm">
          Pick a longer date range, or send some traffic through the SDK. The demo batch in
          samples/demo-data fills the dashboard in one command.
        </p>
      </div>
    );
  }

  const sectionState = (q: { isPending: boolean; isError: boolean; data?: unknown[] }) =>
    q.isPending ? "loading" : q.isError ? "error" : q.data!.length === 0 ? "empty" : "ready";

  return (
    <div className="flex flex-col gap-8">
      <KpiCards overview={overview.data} />

      <div className="grid gap-8 lg:grid-cols-2">
        <OverviewSection
          title="Cost per day"
          description="Stacked by model, UTC days."
          state={sectionState(timeseries)}
          empty="No model calls in this period."
          error={timeseries.error?.message}
          onRetry={() => void timeseries.refetch()}
        >
          <UsageChart rows={cost.rows} models={cost.models} metric="cost" />
        </OverviewSection>
        <OverviewSection
          title="Calls per day"
          description="Stacked by model, UTC days."
          state={sectionState(timeseries)}
          empty="No model calls in this period."
          error={timeseries.error?.message}
          onRetry={() => void timeseries.refetch()}
        >
          <UsageChart
            rows={calls.rows}
            models={calls.models}
            metric="calls"
            colorOrder={cost.models}
          />
        </OverviewSection>
      </div>

      <OverviewSection
        title="Models"
        description="Most expensive first."
        state={sectionState(models)}
        empty="No model calls in this period."
        error={models.error?.message}
        onRetry={() => void models.refetch()}
      >
        <ModelsTable models={models.data ?? []} />
      </OverviewSection>

      <OverviewSection
        title="Users"
        description="Usage per user id, most expensive first. Set a user id when you start a trace to see it here."
        state={sectionState(users)}
        empty="No traces in this period."
        error={users.error?.message}
        onRetry={() => void users.refetch()}
      >
        <UsersTable users={users.data ?? []} projectId={projectId} />
      </OverviewSection>

      <OverviewSection
        title="Most expensive traces"
        description="Top 10 by cost. Traces without a known cost are not listed."
        state={sectionState(topTraces)}
        empty="No trace has a cost in this period. Costs are calculated for models in the price table."
        error={topTraces.error?.message}
        onRetry={() => void topTraces.refetch()}
      >
        <TracesTable projectId={projectId} items={topTraces.data ?? []} />
      </OverviewSection>
    </div>
  );
}
