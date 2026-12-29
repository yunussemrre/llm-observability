"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { ApiKeysTable } from "@/components/settings/api-keys-table";
import { NewKeyPanel } from "@/components/settings/new-key-panel";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import {
  createApiKey,
  fetchApiKeys,
  revokeApiKey,
  type ApiKeyItem,
  type CreatedApiKey,
} from "@/lib/api-keys";

/** The keys of one project: list, create (the full key is shown once) and revoke. */
export function ApiKeysPanel({ projectId }: { projectId: string }) {
  const queryClient = useQueryClient();
  const queryKey = ["api-keys", projectId];
  const [name, setName] = useState("");
  const [created, setCreated] = useState<CreatedApiKey | null>(null);

  const keys = useQuery({ queryKey, queryFn: () => fetchApiKeys(projectId) });

  const create = useMutation({
    mutationFn: (keyName: string) => createApiKey(projectId, keyName),
    onSuccess: (key) => {
      setCreated(key);
      setName("");
      void queryClient.invalidateQueries({ queryKey });
    },
  });

  const revoke = useMutation({
    mutationFn: (key: ApiKeyItem) => revokeApiKey(projectId, key.id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey }),
  });

  function submit(event: FormEvent) {
    event.preventDefault();
    if (name.trim()) create.mutate(name.trim());
  }

  return (
    <section aria-label="API keys" className="flex flex-col gap-4">
      <div>
        <h2 className="text-lg font-semibold">API keys</h2>
        <p className="text-muted-foreground text-sm">
          The SDK sends a key in the <code>x-api-key</code> header. Keys belong to this project.
        </p>
      </div>

      {created && <NewKeyPanel created={created} onDismiss={() => setCreated(null)} />}

      <form onSubmit={submit} className="flex items-end gap-2">
        <div className="flex flex-col gap-1">
          <label htmlFor="key-name" className="text-sm font-medium">
            Key name
          </label>
          <Input
            id="key-name"
            value={name}
            maxLength={100}
            placeholder="production backend"
            onChange={(e) => setName(e.target.value)}
            className="w-64"
          />
        </div>
        <Button type="submit" disabled={!name.trim() || create.isPending}>
          {create.isPending ? "Creating…" : "Create key"}
        </Button>
      </form>
      {create.isError && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          Could not create the key: {create.error.message}
        </p>
      )}
      {revoke.isError && (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">
          Could not revoke the key: {revoke.error.message}
        </p>
      )}

      {keys.isPending && <Skeleton className="h-24 w-full rounded-xl" aria-label="Loading keys" />}
      {keys.isError && (
        <div role="alert" className="flex flex-col items-start gap-3 rounded-lg border p-4">
          <p className="text-sm text-red-600 dark:text-red-400">
            Could not load the keys: {keys.error.message}
          </p>
          <Button variant="outline" size="sm" onClick={() => void keys.refetch()}>
            Retry
          </Button>
        </div>
      )}
      {keys.isSuccess &&
        (keys.data.length === 0 ? (
          <p className="text-muted-foreground rounded-lg border border-dashed p-6 text-sm">
            This project has no API keys yet. Create one above to connect the SDK.
          </p>
        ) : (
          <ApiKeysTable
            keys={keys.data}
            revokingId={revoke.isPending ? (revoke.variables?.id ?? null) : null}
            onRevoke={(key) => revoke.mutate(key)}
          />
        ))}
    </section>
  );
}
