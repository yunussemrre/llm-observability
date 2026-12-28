import { CircleAlert, Layers, Sparkles, Zap } from "lucide-react";
import { formatDuration } from "@/lib/format";
import { cn } from "@/lib/utils";
import type { ObservationType, Timeline, TreeRow } from "@/lib/trace-detail";

const INDENT_PX = 16;

const typeIcons: Record<ObservationType, typeof Sparkles> = {
  generation: Sparkles,
  span: Layers,
  event: Zap,
};

/** The observations as an indented tree; next to each name a bar shows when it ran inside the trace. */
export function ObservationTree({
  rows,
  timelines,
  selectedId,
  onSelect,
}: {
  rows: TreeRow[];
  timelines: Map<string, Timeline>;
  selectedId: string | null;
  onSelect: (id: string) => void;
}) {
  return (
    <ul className="flex flex-col gap-0.5" aria-label="Observations">
      {rows.map(({ node, depth }) => {
        const Icon = node.status === "error" ? CircleAlert : typeIcons[node.type];
        const timeline = timelines.get(node.id);
        const selected = node.id === selectedId;
        const failed = node.status === "error";

        return (
          <li key={node.id}>
            <button
              type="button"
              data-depth={depth}
              aria-current={selected}
              onClick={() => onSelect(node.id)}
              className={cn(
                "hover:bg-accent grid w-full grid-cols-[minmax(0,2fr)_minmax(0,3fr)] items-center gap-3 rounded-md px-2 py-1.5 text-left text-sm",
                selected && "bg-accent",
              )}
            >
              <span
                className="flex min-w-0 items-center gap-1.5"
                style={{ paddingLeft: depth * INDENT_PX }}
              >
                <Icon className={cn("size-4 shrink-0", failed && "text-destructive")} aria-hidden />
                <span className={cn("truncate", failed && "text-destructive font-medium")}>
                  {node.name ?? `(${node.type})`}
                </span>
                {failed && <span className="sr-only"> (failed)</span>}
              </span>
              <span className="flex items-center gap-2">
                <span className="bg-muted relative h-2 grow rounded-full" aria-hidden>
                  {timeline && (
                    <span
                      data-testid="bar"
                      className={cn(
                        "absolute h-2 rounded-full",
                        failed ? "bg-destructive" : "bg-primary/70",
                      )}
                      style={{
                        left: `${timeline.offsetPercent}%`,
                        width: `${timeline.widthPercent}%`,
                      }}
                    />
                  )}
                </span>
                <span className="text-muted-foreground w-16 shrink-0 text-right text-xs">
                  {formatDuration(node.durationMs)}
                </span>
              </span>
            </button>
          </li>
        );
      })}
    </ul>
  );
}
