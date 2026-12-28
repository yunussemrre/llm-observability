import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { ObservationTree } from "@/components/trace-detail/observation-tree";
import { computeTimelines, flattenTree } from "@/lib/trace-detail";
import { makeObservation, makeTraceDetail } from "@/test-fixtures";

const failed = makeObservation({
  id: "c",
  name: "write answer",
  status: "error",
  parentObservationId: "b",
});
const middle = makeObservation({
  id: "b",
  name: "retrieve",
  type: "span",
  parentObservationId: "a",
  children: [failed],
});
const top = makeObservation({ id: "a", name: "rag-pipeline", type: "span", children: [middle] });

function renderTree(selectedId: string | null = null, onSelect = vi.fn()) {
  const trace = makeTraceDetail({ observations: [top] });
  const rows = flattenTree(trace.observations);
  render(
    <ObservationTree
      rows={rows}
      timelines={computeTimelines(trace, rows)}
      selectedId={selectedId}
      onSelect={onSelect}
    />,
  );
  return onSelect;
}

describe("ObservationTree", () => {
  it("draws nested observations one level deeper each time", () => {
    renderTree();

    const depths = screen.getAllByRole("button").map((b) => b.getAttribute("data-depth"));
    expect(depths).toEqual(["0", "1", "2"]);
    const names = screen.getAllByRole("button").map((b) => b.textContent);
    expect(names[0]).toContain("rag-pipeline");
    expect(names[2]).toContain("write answer");
  });

  it("indents the name by depth", () => {
    renderTree();

    const nameCell = (label: string) =>
      screen.getByRole("button", { name: new RegExp(label) }).firstElementChild as HTMLElement;
    expect(nameCell("rag-pipeline").style.paddingLeft).toBe("0px");
    expect(nameCell("write answer").style.paddingLeft).toBe("32px");
  });

  it("marks a failed observation, also for screen readers", () => {
    renderTree();

    expect(screen.getByRole("button", { name: /write answer.*\(failed\)/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /retrieve/ })).not.toHaveTextContent("(failed)");
  });

  it("draws one bar per observation", () => {
    renderTree();

    expect(screen.getAllByTestId("bar")).toHaveLength(3);
  });

  it("reports the clicked observation and marks the selected one", async () => {
    const onSelect = renderTree("b");

    await userEvent.click(screen.getByRole("button", { name: /write answer/ }));

    expect(onSelect).toHaveBeenCalledWith("c");
    expect(screen.getByRole("button", { name: /retrieve/ })).toHaveAttribute(
      "aria-current",
      "true",
    );
    expect(screen.getByRole("button", { name: /rag-pipeline/ })).toHaveAttribute(
      "aria-current",
      "false",
    );
  });
});
