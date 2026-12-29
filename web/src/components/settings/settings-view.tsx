"use client";

import { useQuery } from "@tanstack/react-query";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { ApiKeysPanel } from "@/components/settings/api-keys-panel";
import { formatDateTime } from "@/lib/format";
import { fetchProjects } from "@/lib/traces";

const selectClass = "border-input h-9 rounded-md border bg-transparent px-3 text-sm";

/** The settings page: project info and its API keys. The selected project lives in the URL. */
export function SettingsView() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const projects = useQuery({ queryKey: ["projects"], queryFn: fetchProjects });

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
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold tracking-tight">Settings</h1>
        {projects.data.length > 1 && (
          <select
            aria-label="Project"
            className={selectClass}
            value={selected.id}
            onChange={(e) => router.replace(`${pathname}?project=${e.target.value}`)}
          >
            {projects.data.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </select>
        )}
      </div>

      <section aria-label="Project" className="flex flex-col gap-3">
        <h2 className="text-lg font-semibold">Project</h2>
        <dl className="grid grid-cols-[8rem_1fr] gap-y-2 text-sm">
          <dt className="text-muted-foreground">Name</dt>
          <dd>{selected.name}</dd>
          <dt className="text-muted-foreground">Id</dt>
          <dd>
            <code className="text-xs">{selected.id}</code>
          </dd>
          <dt className="text-muted-foreground">Created</dt>
          <dd>{formatDateTime(selected.createdAt)}</dd>
        </dl>
      </section>

      <ApiKeysPanel key={selected.id} projectId={selected.id} />
    </div>
  );
}
