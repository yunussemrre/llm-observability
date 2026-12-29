import { useState } from "react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import type { ApiKeyItem } from "@/lib/api-keys";
import { formatDateTime } from "@/lib/format";

export function ApiKeysTable({
  keys,
  revokingId,
  onRevoke,
}: {
  keys: ApiKeyItem[];
  revokingId: string | null;
  onRevoke: (key: ApiKeyItem) => void;
}) {
  // Two steps on purpose: a revoked key stops working at once and cannot be restored.
  const [confirmingId, setConfirmingId] = useState<string | null>(null);

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Name</TableHead>
          <TableHead>Key</TableHead>
          <TableHead>Created</TableHead>
          <TableHead>Last used</TableHead>
          <TableHead>Status</TableHead>
          <TableHead className="text-right">Actions</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {keys.map((key) => (
          <TableRow key={key.id}>
            <TableCell className="font-medium">{key.name}</TableCell>
            <TableCell>
              <code className="text-xs">{key.keyPrefix}…</code>
            </TableCell>
            <TableCell>{formatDateTime(key.createdAt)}</TableCell>
            <TableCell>{key.lastUsedAt ? formatDateTime(key.lastUsedAt) : "Never"}</TableCell>
            <TableCell>
              {key.revokedAt ? (
                <Badge variant="destructive">Revoked</Badge>
              ) : (
                <Badge variant="secondary">Active</Badge>
              )}
            </TableCell>
            <TableCell className="text-right">
              {key.revokedAt ? null : confirmingId === key.id ? (
                <span className="inline-flex gap-2">
                  <Button
                    variant="destructive"
                    size="sm"
                    disabled={revokingId === key.id}
                    onClick={() => {
                      onRevoke(key);
                      setConfirmingId(null);
                    }}
                  >
                    Confirm revoke
                  </Button>
                  <Button variant="ghost" size="sm" onClick={() => setConfirmingId(null)}>
                    Cancel
                  </Button>
                </span>
              ) : (
                <Button
                  variant="outline"
                  size="sm"
                  aria-label={`Revoke ${key.name}`}
                  onClick={() => setConfirmingId(key.id)}
                >
                  Revoke
                </Button>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
