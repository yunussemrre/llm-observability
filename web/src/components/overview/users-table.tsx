import Link from "next/link";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { formatCost, formatCount, formatDateTime } from "@/lib/format";
import { NO_USER, type UserUsage } from "@/lib/metrics";

/** One row per user; the name links to the trace list filtered by that user. */
export function UsersTable({ users, projectId }: { users: UserUsage[]; projectId: string }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>User</TableHead>
          <TableHead className="text-right">Traces</TableHead>
          <TableHead className="text-right">Failed</TableHead>
          <TableHead className="text-right">Tokens (in → out)</TableHead>
          <TableHead className="text-right">Cost</TableHead>
          <TableHead className="text-right">Last seen</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {users.map((u) => (
          <TableRow key={u.userId ?? NO_USER}>
            <TableCell className="font-medium">
              {u.userId === null ? (
                <span className="text-muted-foreground">{NO_USER}</span>
              ) : (
                <Link
                  href={`/traces?project=${projectId}&search=${encodeURIComponent(u.userId)}`}
                  className="hover:underline"
                >
                  {u.userId}
                </Link>
              )}
            </TableCell>
            <TableCell className="text-right">{formatCount(u.traceCount)}</TableCell>
            <TableCell className="text-right">{formatCount(u.errorTraceCount)}</TableCell>
            <TableCell className="text-right">
              {formatCount(u.inputTokens)} → {formatCount(u.outputTokens)}
            </TableCell>
            <TableCell className="text-right">{formatCost(u.cost)}</TableCell>
            <TableCell className="text-right">{formatDateTime(u.lastSeen)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
