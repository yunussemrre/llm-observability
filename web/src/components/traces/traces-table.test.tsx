import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { TracesTable } from "@/components/traces/traces-table";
import { makeTrace } from "@/test-fixtures";

describe("TracesTable", () => {
  it("shows one row per trace with its numbers and a link to the detail page", () => {
    render(
      <TracesTable
        projectId="p1"
        items={[makeTrace(), makeTrace({ id: "trace-2", name: "other", userId: null })]}
      />,
    );

    const rows = screen.getAllByRole("row").slice(1); // without the header
    expect(rows).toHaveLength(2);
    const first = within(rows[0]!);
    expect(first.getByRole("link", { name: "support-reply" })).toHaveAttribute(
      "href",
      "/traces/trace-1?project=p1",
    );
    expect(first.getByText("2.00 s")).toBeInTheDocument();
    expect(first.getByText("alice")).toBeInTheDocument();
    expect(first.getByText("36 → 51")).toBeInTheDocument();
    expect(first.getByText("Success")).toBeInTheDocument();
  });

  it("marks traces with an error and shows tags", () => {
    render(
      <TracesTable
        projectId="p1"
        items={[makeTrace({ hasError: true, tags: ["sample", "chat"] })]}
      />,
    );

    expect(screen.getByText("Error")).toBeInTheDocument();
    expect(screen.getByText("sample")).toBeInTheDocument();
    expect(screen.getByText("chat")).toBeInTheDocument();
  });

  it("names an unnamed trace instead of leaving the cell empty", () => {
    render(<TracesTable projectId="p1" items={[makeTrace({ name: null })]} />);

    expect(screen.getByRole("link", { name: "(unnamed)" })).toBeInTheDocument();
  });
});
