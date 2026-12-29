import { CopyButton } from "@/components/trace-detail/copy-button";
import { Button } from "@/components/ui/button";
import type { CreatedApiKey } from "@/lib/api-keys";

/** Shows a new key in full. This is the only time: the server keeps a hash and cannot show it again. */
export function NewKeyPanel({
  created,
  onDismiss,
}: {
  created: CreatedApiKey;
  onDismiss: () => void;
}) {
  return (
    <div
      role="status"
      aria-label="New API key"
      className="flex flex-col gap-3 rounded-lg border border-amber-500/60 bg-amber-500/10 p-4"
    >
      <div>
        <h3 className="font-semibold">Key “{created.name}” created</h3>
        <p className="text-sm">
          Copy it now. For your security it is shown only once and cannot be recovered later.
        </p>
      </div>
      <div className="flex items-center gap-2">
        <code className="bg-background min-w-0 flex-1 overflow-x-auto rounded-md border px-3 py-2 text-sm">
          {created.key}
        </code>
        <CopyButton text={created.key} label="Copy key" />
      </div>
      <div>
        <Button variant="outline" size="sm" onClick={onDismiss}>
          I have saved the key
        </Button>
      </div>
    </div>
  );
}
