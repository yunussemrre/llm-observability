import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { ObservationPanel } from "@/components/trace-detail/observation-panel";
import { makeObservation } from "@/test-fixtures";

describe("ObservationPanel", () => {
  it("shows the facts, tokens and the recorded messages of a successful call", () => {
    render(<ObservationPanel node={makeObservation()} />);

    expect(screen.getByRole("heading", { name: "chat" })).toBeInTheDocument();
    expect(screen.getByText("llama3.2")).toBeInTheDocument();
    expect(screen.getByText("36 → 51 (total 87)")).toBeInTheDocument();
    expect(screen.getByText("2.00 s")).toBeInTheDocument();
    expect(screen.getByText("Hello?")).toBeInTheDocument();
    expect(screen.getByText("Hi there.")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("puts the error message of a failed observation up front", () => {
    render(
      <ObservationPanel
        node={makeObservation({
          status: "error",
          errorMessage: "connection refused",
          output: null,
        })}
      />,
    );

    expect(screen.getByRole("alert")).toHaveTextContent("This step failed");
    expect(screen.getByRole("alert")).toHaveTextContent("connection refused");
    expect(screen.getByText("Error")).toBeInTheDocument();
    expect(screen.getByText("Not recorded.")).toBeInTheDocument(); // no output
  });

  it("still flags a failure that came without a message", () => {
    render(<ObservationPanel node={makeObservation({ status: "error", errorMessage: null })} />);

    expect(screen.getByRole("alert")).toHaveTextContent("No error message was recorded.");
  });

  it("keeps parameters and metadata folded until opened", async () => {
    render(<ObservationPanel node={makeObservation({ metadata: { env: "test" } })} />);

    expect(screen.queryByText(/temperature:/)).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Parameters" }));
    expect(screen.getByText(/temperature:/)).toBeInTheDocument();
  });

  it("shows dashes for what the SDK could not know", () => {
    render(
      <ObservationPanel
        node={makeObservation({
          model: null,
          provider: null,
          inputTokens: null,
          outputTokens: null,
          totalTokens: null,
          cost: null,
        })}
      />,
    );

    expect(screen.getAllByText("–").length).toBeGreaterThanOrEqual(4);
  });
});
