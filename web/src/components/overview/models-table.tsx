import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { formatCost, formatCount, formatLatency } from "@/lib/format";
import { UNKNOWN_MODEL, type ModelUsage } from "@/lib/metrics";

export function ModelsTable({ models }: { models: ModelUsage[] }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Model</TableHead>
          <TableHead className="text-right">Calls</TableHead>
          <TableHead className="text-right">Failed</TableHead>
          <TableHead className="text-right">Tokens (in → out)</TableHead>
          <TableHead className="text-right">Cost</TableHead>
          <TableHead className="text-right">Avg latency</TableHead>
          <TableHead className="text-right">p95 latency</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {models.map((m) => (
          <TableRow key={m.model ?? UNKNOWN_MODEL}>
            <TableCell className="font-medium">{m.model ?? UNKNOWN_MODEL}</TableCell>
            <TableCell className="text-right">{formatCount(m.calls)}</TableCell>
            <TableCell className="text-right">{formatCount(m.errorCalls)}</TableCell>
            <TableCell className="text-right">
              {formatCount(m.inputTokens)} → {formatCount(m.outputTokens)}
            </TableCell>
            <TableCell className="text-right">{formatCost(m.cost)}</TableCell>
            <TableCell className="text-right">{formatLatency(m.avgLatencyMs)}</TableCell>
            <TableCell className="text-right">{formatLatency(m.p95LatencyMs)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
