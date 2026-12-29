import { apiFetch } from "@/lib/api";

export type ApiKeyItem = {
  id: string;
  name: string;
  /** First characters of the key, enough to recognize it. */
  keyPrefix: string;
  createdAt: string;
  lastUsedAt: string | null;
  revokedAt: string | null;
};

/** The answer to creating a key: `key` is the full secret and is never available again. */
export type CreatedApiKey = Omit<ApiKeyItem, "lastUsedAt" | "revokedAt"> & { key: string };

const base = (projectId: string) => `/api/v1/projects/${projectId}/api-keys`;

export async function fetchApiKeys(projectId: string): Promise<ApiKeyItem[]> {
  return (await apiFetch(base(projectId))).json() as Promise<ApiKeyItem[]>;
}

export async function createApiKey(projectId: string, name: string): Promise<CreatedApiKey> {
  const response = await apiFetch(base(projectId), {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ name }),
  });
  return response.json() as Promise<CreatedApiKey>;
}

export async function revokeApiKey(projectId: string, keyId: string): Promise<void> {
  await apiFetch(`${base(projectId)}/${keyId}`, { method: "DELETE" });
}
