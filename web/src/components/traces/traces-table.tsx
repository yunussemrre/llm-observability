import Link from "next/link";
import { Badge } from "@/components/ui/badge";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { formatCost, formatDateTime, formatDuration, formatTokens } from "@/lib/format";
import type { TraceListItem } from "@/lib/traces";

export function TracesTable({ projectId, items }: { projectId: string; items: TraceListItem[] }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Name</TableHead>
          <TableHead>Started</TableHead>
          <TableHead>Duration</TableHead>
          <TableHead>User</TableHead>
          <TableHead>Tokens (in → out)</TableHead>
          <TableHead>Cost</TableHead>
          <TableHead>Status</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {items.map((trace) => (
          <TableRow key={trace.id}>
            <TableCell className="font-medium">
              <Link href={`/traces/${trace.id}?project=${projectId}`} className="hover:underline">
                {trace.name ?? "(unnamed)"}
              </Link>
              {trace.tags.length > 0 && (
                <span className="ml-2 inline-flex gap-1 align-middle">
                  {trace.tags.map((tag) => (
                    <Badge key={tag} variant="secondary">
                      {tag}
                    </Badge>
                  ))}
                </span>
              )}
            </TableCell>
            <TableCell>{formatDateTime(trace.startTime)}</TableCell>
            <TableCell>{formatDuration(trace.durationMs)}</TableCell>
            <TableCell>{trace.userId ?? "–"}</TableCell>
            <TableCell>{formatTokens(trace.totalInputTokens, trace.totalOutputTokens)}</TableCell>
            <TableCell>{formatCost(trace.totalCost)}</TableCell>
            <TableCell>
              {trace.hasError ? (
                <Badge variant="destructive">Error</Badge>
              ) : (
                <Badge variant="outline">Success</Badge>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

export function TracesTableSkeleton() {
  return (
    <div role="status" aria-label="Loading traces" className="flex flex-col gap-2">
      {Array.from({ length: 6 }, (_, i) => (
        <div key={i} className="bg-muted h-10 animate-pulse rounded-md" />
      ))}
    </div>
  );
}
