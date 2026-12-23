import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TracesFilters } from "@/components/traces/traces-filters";
import { emptyFilters } from "@/lib/traces";

beforeEach(() => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
});

afterEach(() => {
  vi.useRealTimers();
});

describe("TracesFilters", () => {
  it("applies a status change at once", async () => {
    const onChange = vi.fn();
    render(<TracesFilters filters={emptyFilters} onChange={onChange} onClear={vi.fn()} />);

    await userEvent.selectOptions(screen.getByLabelText("Status"), "error");

    expect(onChange).toHaveBeenCalledWith({ ...emptyFilters, status: "error" });
  });

  it("applies typed search text once, after a short pause", async () => {
    const onChange = vi.fn();
    const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });
    render(<TracesFilters filters={emptyFilters} onChange={onChange} onClear={vi.fn()} />);

    await user.type(screen.getByLabelText("Search"), "alice");
    expect(onChange).not.toHaveBeenCalled();

    await vi.advanceTimersByTimeAsync(400);
    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange).toHaveBeenCalledWith({ ...emptyFilters, search: "alice" });
  });

  it("applies the dates at once", async () => {
    const onChange = vi.fn();
    render(<TracesFilters filters={emptyFilters} onChange={onChange} onClear={vi.fn()} />);

    await userEvent.type(screen.getByLabelText("From"), "2026-12-01");

    expect(onChange).toHaveBeenLastCalledWith({ ...emptyFilters, from: "2026-12-01" });
  });

  it("offers to clear the filters only while one is set", async () => {
    const onClear = vi.fn();
    const { rerender } = render(
      <TracesFilters filters={emptyFilters} onChange={vi.fn()} onClear={onClear} />,
    );
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();

    rerender(
      <TracesFilters
        filters={{ ...emptyFilters, model: "x" }}
        onChange={vi.fn()}
        onClear={onClear}
      />,
    );
    await userEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(onClear).toHaveBeenCalled();
  });
});
