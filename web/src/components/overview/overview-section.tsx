import type { ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";

/** A titled block of the overview page with its own loading, error and empty state. */
export function OverviewSection({
  title,
  description,
  state,
  empty,
  error,
  onRetry,
  children,
}: {
  title: string;
  description?: string;
  state: "loading" | "error" | "empty" | "ready";
  empty: string;
  error?: string;
  onRetry?: () => void;
  children?: ReactNode;
}) {
  return (
    <section className="flex flex-col gap-3" aria-label={title}>
      <div>
        <h2 className="text-lg font-semibold">{title}</h2>
        {description && <p className="text-muted-foreground text-sm">{description}</p>}
      </div>
      {state === "loading" && (
        <Skeleton className="h-48 w-full rounded-xl" aria-label={`Loading ${title}`} />
      )}
      {state === "error" && (
        <div
          role="alert"
          className="border-border flex flex-col items-start gap-3 rounded-lg border p-4"
        >
          <p className="text-sm text-red-600 dark:text-red-400">
            Could not load this section: {error}
          </p>
          {onRetry && (
            <Button variant="outline" size="sm" onClick={onRetry}>
              Retry
            </Button>
          )}
        </div>
      )}
      {state === "empty" && (
        <p className="border-border text-muted-foreground rounded-lg border border-dashed p-6 text-sm">
          {empty}
        </p>
      )}
      {state === "ready" && children}
    </section>
  );
}
