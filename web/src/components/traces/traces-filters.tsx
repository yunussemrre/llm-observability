"use client";

import { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useDebouncedValue } from "@/lib/use-debounced-value";
import { hasActiveFilters, type TraceFilters, type TraceStatus } from "@/lib/traces";

const SEARCH_DELAY_MS = 300;

const selectClass =
  "border-input h-9 rounded-md border bg-transparent px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50";

/** The filter bar. Text fields are applied after a short pause, the others at once. */
export function TracesFilters({
  filters,
  onChange,
  onClear,
}: {
  filters: TraceFilters;
  onChange: (filters: TraceFilters) => void;
  onClear: () => void;
}) {
  const [search, setSearch] = useState(filters.search);
  const [model, setModel] = useState(filters.model);
  const debouncedSearch = useDebouncedValue(search, SEARCH_DELAY_MS);
  const debouncedModel = useDebouncedValue(model, SEARCH_DELAY_MS);

  // Typing -> filters. Resetting the text from outside (clear button) is done by the parent remounting this
  // component with a new key: syncing both ways in effects would overwrite what the user typed meanwhile.
  useEffect(() => {
    if (debouncedSearch !== filters.search || debouncedModel !== filters.model) {
      onChange({ ...filters, search: debouncedSearch, model: debouncedModel });
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only a settled text change should call onChange
  }, [debouncedSearch, debouncedModel]);

  return (
    <div className="flex flex-wrap items-end gap-3">
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="filter-search">Search</Label>
        <Input
          id="filter-search"
          placeholder="Name, user or session"
          className="w-56"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="filter-status">Status</Label>
        <select
          id="filter-status"
          className={selectClass}
          value={filters.status}
          onChange={(e) => onChange({ ...filters, status: e.target.value as TraceStatus })}
        >
          <option value="">All</option>
          <option value="success">Success</option>
          <option value="error">Error</option>
        </select>
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="filter-model">Model</Label>
        <Input
          id="filter-model"
          placeholder="Exact name, e.g. llama3.2"
          className="w-48"
          value={model}
          onChange={(e) => setModel(e.target.value)}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="filter-from">From</Label>
        <Input
          id="filter-from"
          type="date"
          value={filters.from}
          onChange={(e) => onChange({ ...filters, from: e.target.value })}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="filter-to">To</Label>
        <Input
          id="filter-to"
          type="date"
          value={filters.to}
          onChange={(e) => onChange({ ...filters, to: e.target.value })}
        />
      </div>
      {hasActiveFilters(filters) && (
        <Button variant="ghost" size="sm" onClick={onClear}>
          Clear filters
        </Button>
      )}
    </div>
  );
}
