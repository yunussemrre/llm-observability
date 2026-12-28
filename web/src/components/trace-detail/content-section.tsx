"use client";

import { ChevronDown, ChevronRight } from "lucide-react";
import { useState } from "react";
import { CopyButton } from "@/components/trace-detail/copy-button";
import { JsonViewer } from "@/components/trace-detail/json-viewer";
import { Button } from "@/components/ui/button";
import { asChatMessages, textOfContent, type ChatMessage } from "@/lib/trace-detail";

/**
 * One titled block of the observation panel (Input, Output, Parameters, Metadata): folds away as a whole, has a
 * Copy button for the raw JSON, and shows chat messages as a conversation with a switch back to the raw JSON.
 */
export function ContentSection({
  title,
  value,
  defaultOpen = true,
}: {
  title: string;
  value: unknown;
  defaultOpen?: boolean;
}) {
  const [open, setOpen] = useState(defaultOpen);
  const [raw, setRaw] = useState(false);
  const messages = asChatMessages(value);
  const hasValue = value !== null && value !== undefined;

  return (
    <section className="border-border rounded-lg border">
      <div className="flex items-center justify-between gap-2 px-3 py-2">
        <button
          type="button"
          className="flex items-center gap-1 text-sm font-semibold"
          aria-expanded={open}
          onClick={() => setOpen(!open)}
        >
          {open ? <ChevronDown className="size-4" /> : <ChevronRight className="size-4" />}
          {title}
        </button>
        {hasValue && (
          <div className="flex items-center gap-1">
            {messages && (
              <Button variant="ghost" size="sm" aria-pressed={raw} onClick={() => setRaw(!raw)}>
                {raw ? "Messages" : "Raw JSON"}
              </Button>
            )}
            <CopyButton text={JSON.stringify(value, null, 2)} label={`Copy ${title}`} />
          </div>
        )}
      </div>
      {open && (
        <div className="border-border border-t p-3">
          {!hasValue ? (
            <p className="text-muted-foreground text-sm">Not recorded.</p>
          ) : messages && !raw ? (
            <Conversation messages={messages} />
          ) : (
            <JsonViewer value={value} />
          )}
        </div>
      )}
    </section>
  );
}

function Conversation({ messages }: { messages: ChatMessage[] }) {
  return (
    <div className="flex flex-col gap-3">
      {messages.map((message, index) => (
        <div key={index} className="bg-muted/50 rounded-md p-3">
          <div className="text-muted-foreground mb-1 text-xs font-semibold tracking-wide uppercase">
            {message.role}
          </div>
          <div className="flex flex-col gap-2 text-sm">
            {message.contents.map((content, i) => {
              const text = textOfContent(content);
              return text !== null ? (
                <p key={i} className="whitespace-pre-wrap">
                  {text}
                </p>
              ) : (
                <JsonViewer key={i} value={content} />
              );
            })}
          </div>
        </div>
      ))}
    </div>
  );
}
