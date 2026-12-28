import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { JsonViewer } from "@/components/trace-detail/json-viewer";

describe("JsonViewer", () => {
  it("shows keys and values of every kind", () => {
    const { container } = render(
      <JsonViewer value={{ name: "alice", age: 30, admin: false, nothing: null, tags: ["a"] }} />,
    );

    const text = container.textContent;
    expect(text).toContain('name: "alice"');
    expect(text).toContain("age: 30");
    expect(text).toContain("admin: false");
    expect(text).toContain("nothing: null");
    expect(text).toContain("tags: [ 1 item ]");
  });

  it("starts with the first two levels open and deeper ones folded, and shows empty containers inline", () => {
    const { container } = render(
      <JsonViewer value={{ a: { b: { c: { d: 1 } } }, e: {}, f: [] }} />,
    );

    const details = [...container.querySelectorAll("details")];
    expect(details.map((d) => d.open)).toEqual([true, true, false, false]); // root, a, a.b, a.b.c
    expect(container.textContent).toContain("e: {}");
    expect(container.textContent).toContain("f: []");
  });

  it("keeps line breaks of long strings", () => {
    render(<JsonViewer value="line one\nline two" />);

    expect(screen.getByText(/line one/)).toHaveClass("whitespace-pre-wrap");
  });
});
