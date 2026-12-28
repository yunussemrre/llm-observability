"use client";

import { useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useMemo } from "react";
import { ObservationPanel } from "@/components/trace-detail/observation-panel";
import { ObservationTree } from "@/components/trace-detail/observation-tree";
import { TraceHeader } from "@/components/trace-detail/trace-header";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import {
  computeTimelines,
  defaultObservationId,
  fetchTraceDetail,
  flattenTree,
  type TraceDetail,
} from "@/lib/trace-detail";

/** The trace page. The project and the selected observation are in the URL (`?project=&obs=`). */
export function TraceDetailView({ id }: { id: string }) {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const projectId = searchParams.get("project");

  const trace = useQuery({
    queryKey: ["trace", projectId, id],
    queryFn: () => fetchTraceDetail(projectId!, id),
    enabled: projectId !== null,
    retry: (count, error) => !(error instanceof ApiError && error.status === 404) && count < 1,
  });

  if (projectId === null) {
    return <Notice title="Project missing" text="Open the trace from the trace list." />;
  }

  if (trace.isPending) {
    return (
      <div role="status" aria-label="Loading trace" className="flex flex-col gap-3">
        <div className="bg-muted h-8 w-64 animate-pulse rounded-md" />
        <div className="bg-muted h-64 animate-pulse rounded-md" />
      </div>
    );
  }

  if (trace.error instanceof ApiError && trace.error.status === 404) {
    return (
      <Notice
        title="Trace not found"
        text="It does not exist in this project."
        projectId={projectId}
      />
    );
  }

  if (trace.isError) {
    return (
      <div
        role="alert"
        className="border-border flex flex-col items-start gap-3 rounded-lg border p-6"
      >
        <p className="text-sm text-red-600 dark:text-red-400">
          Could not load the trace: {trace.error.message}
        </p>
        <Button variant="outline" size="sm" onClick={() => void trace.refetch()}>
          Retry
        </Button>
      </div>
    );
  }

  function select(observationId: string) {
    router.replace(`${pathname}?project=${projectId}&obs=${observationId}`, { scroll: false });
  }

  return (
    <Loaded
      trace={trace.data}
      projectId={projectId}
      selectedParam={searchParams.get("obs")}
      onSelect={select}
    />
  );
}

function Loaded({
  trace,
  projectId,
  selectedParam,
  onSelect,
}: {
  trace: TraceDetail;
  projectId: string;
  selectedParam: string | null;
  onSelect: (id: string) => void;
}) {
  const rows = useMemo(() => flattenTree(trace.observations), [trace]);
  const timelines = useMemo(() => computeTimelines(trace, rows), [trace, rows]);
  const selectedId = rows.some((row) => row.node.id === selectedParam)
    ? selectedParam
    : defaultObservationId(rows);
  const selected = rows.find((row) => row.node.id === selectedId)?.node;

  return (
    <div className="flex flex-col gap-6">
      <TraceHeader trace={trace} projectId={projectId} />
      {rows.length === 0 ? (
        <p className="text-muted-foreground text-sm">This trace has no observations (yet).</p>
      ) : (
        <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
          <div>
            <ObservationTree
              rows={rows}
              timelines={timelines}
              selectedId={selectedId}
              onSelect={onSelect}
            />
          </div>
          <div>{selected && <ObservationPanel node={selected} />}</div>
        </div>
      )}
    </div>
  );
}

function Notice({ title, text, projectId }: { title: string; text: string; projectId?: string }) {
  return (
    <div className="border-border flex flex-col items-start gap-3 rounded-lg border p-6">
      <div>
        <h1 className="text-lg font-semibold">{title}</h1>
        <p className="text-muted-foreground text-sm">{text}</p>
      </div>
      <Link
        href={projectId ? `/traces?project=${projectId}` : "/traces"}
        className="text-sm underline"
      >
        Back to the trace list
      </Link>
    </div>
  );
}
