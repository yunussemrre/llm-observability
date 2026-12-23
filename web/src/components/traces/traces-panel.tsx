"use client";

import { useInfiniteQuery } from "@tanstack/react-query";
import { NoMatchingTraces, NoTracesYet } from "@/components/traces/traces-empty-state";
import { TracesTable, TracesTableSkeleton } from "@/components/traces/traces-table";
import { Button } from "@/components/ui/button";
import { fetchTraces, hasActiveFilters, type TraceFilters } from "@/lib/traces";

/** The trace list of one project: loads pages, shows the loading, error and empty states. */
export function TracesPanel({
  projectId,
  filters,
  onClearFilters,
}: {
  projectId: string;
  filters: TraceFilters;
  onClearFilters: () => void;
}) {
  const query = useInfiniteQuery({
    queryKey: ["traces", projectId, filters],
    queryFn: ({ pageParam }) => fetchTraces(projectId, filters, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (lastPage) => lastPage.nextCursor ?? undefined,
  });

  if (query.isPending) {
    return <TracesTableSkeleton />;
  }

  if (query.isError) {
    return (
      <div
        role="alert"
        className="border-border flex flex-col items-start gap-3 rounded-lg border p-6"
      >
        <p className="text-sm text-red-600 dark:text-red-400">
          Could not load the traces: {query.error.message}
        </p>
        <Button variant="outline" size="sm" onClick={() => void query.refetch()}>
          Retry
        </Button>
      </div>
    );
  }

  const items = query.data.pages.flatMap((page) => page.items);

  if (items.length === 0) {
    return hasActiveFilters(filters) ? (
      <NoMatchingTraces onClear={onClearFilters} />
    ) : (
      <NoTracesYet />
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <TracesTable projectId={projectId} items={items} />
      {query.hasNextPage && (
        <div className="flex justify-center">
          <Button
            variant="outline"
            onClick={() => void query.fetchNextPage()}
            disabled={query.isFetchingNextPage}
          >
            {query.isFetchingNextPage ? "Loading…" : "Load more"}
          </Button>
        </div>
      )}
    </div>
  );
}
