"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { TracesFilters } from "@/components/traces/traces-filters";
import { TracesPanel } from "@/components/traces/traces-panel";
import { emptyFilters, fetchProjects, type TraceFilters, type TraceStatus } from "@/lib/traces";

const selectClass = "border-input h-9 rounded-md border bg-transparent px-3 text-sm";

function readFilters(params: URLSearchParams): TraceFilters {
  const status = params.get("status");
  return {
    search: params.get("search") ?? "",
    status: (status === "success" || status === "error" ? status : "") satisfies TraceStatus,
    model: params.get("model") ?? "",
    from: params.get("from") ?? "",
    to: params.get("to") ?? "",
  };
}

/** The traces page: the filters and the selected project live in the URL, so a link shows the same list. */
export function TracesView() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const [resetCount, setResetCount] = useState(0); // remounts the filter bar so its text fields are cleared
  const projects = useQuery({ queryKey: ["projects"], queryFn: fetchProjects });

  const filters = readFilters(searchParams);

  function clearFilters(project?: string) {
    setResetCount((count) => count + 1);
    update({ project, filters: emptyFilters });
  }

  function update(next: { project?: string; filters?: TraceFilters }) {
    const params = new URLSearchParams();
    const project = next.project ?? searchParams.get("project");
    if (project) params.set("project", project);
    for (const [key, value] of Object.entries(next.filters ?? filters)) {
      if (value) params.set(key, value);
    }
    const query = params.toString();
    router.replace(query ? `${pathname}?${query}` : pathname);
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
    <div className="flex flex-col gap-6">
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold tracking-tight">Traces</h1>
        {projects.data.length > 1 ? (
          <select
            aria-label="Project"
            className={selectClass}
            value={selected.id}
            onChange={(e) => clearFilters(e.target.value)}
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
      </div>
      <TracesFilters
        key={resetCount}
        filters={filters}
        onChange={(next) => update({ filters: next })}
        onClear={() => clearFilters()}
      />
      <TracesPanel
        projectId={selected.id}
        filters={filters}
        onClearFilters={() => clearFilters()}
      />
    </div>
  );
}
