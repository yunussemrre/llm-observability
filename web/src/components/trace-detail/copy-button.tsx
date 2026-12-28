"use client";

import { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";

const FEEDBACK_MS = 1500;

export function CopyButton({ text, label = "Copy" }: { text: string; label?: string }) {
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    if (!copied) return;
    const timer = setTimeout(() => setCopied(false), FEEDBACK_MS);
    return () => clearTimeout(timer);
  }, [copied]);

  async function copy() {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(true);
    } catch {
      // Clipboard access can be denied (insecure origin, permissions): there is nothing useful to show.
    }
  }

  return (
    <Button
      variant="ghost"
      size="sm"
      onClick={() => void copy()}
      aria-label={`${label} ${copied ? "(copied)" : ""}`.trim()}
    >
      {copied ? "Copied" : label}
    </Button>
  );
}
