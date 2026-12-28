const OPEN_DEPTH = 2; // levels that start expanded

/** A JSON value as an expandable tree. Objects and arrays fold with the browser's own <details>. */
export function JsonViewer({ value }: { value: unknown }) {
  return (
    <div className="font-mono text-xs leading-relaxed">
      <JsonNode value={value} depth={0} />
    </div>
  );
}

function JsonNode({ label, value, depth }: { label?: string; value: unknown; depth: number }) {
  const prefix =
    label === undefined ? null : <span className="text-muted-foreground">{label}: </span>;

  if (typeof value === "object" && value !== null) {
    const isArray = Array.isArray(value);
    const entries: [string, unknown][] = isArray
      ? value.map((item, index) => [String(index), item])
      : Object.entries(value);
    const [open, close] = isArray ? ["[", "]"] : ["{", "}"];

    if (entries.length === 0) {
      return (
        <div>
          {prefix}
          {open}
          {close}
        </div>
      );
    }

    return (
      <details open={depth < OPEN_DEPTH}>
        <summary className="cursor-pointer select-none">
          {prefix}
          {open}
          <span className="text-muted-foreground">
            {" "}
            {entries.length}{" "}
            {isArray
              ? entries.length === 1
                ? "item"
                : "items"
              : entries.length === 1
                ? "key"
                : "keys"}{" "}
          </span>
          {close}
        </summary>
        <div className="border-border ml-3 border-l pl-3">
          {entries.map(([key, child]) => (
            <JsonNode key={key} label={isArray ? undefined : key} value={child} depth={depth + 1} />
          ))}
        </div>
      </details>
    );
  }

  return (
    <div>
      {prefix}
      <Primitive value={value} />
    </div>
  );
}

function Primitive({ value }: { value: unknown }) {
  if (typeof value === "string") {
    return (
      <span className="break-words whitespace-pre-wrap text-green-700 dark:text-green-400">
        &quot;{value}&quot;
      </span>
    );
  }
  if (typeof value === "number") {
    return <span className="text-blue-700 dark:text-blue-400">{value}</span>;
  }
  return <span className="text-purple-700 dark:text-purple-400">{String(value)}</span>;
}
