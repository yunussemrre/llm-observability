import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { ContentSection } from "@/components/trace-detail/content-section";

const chat = [
  { role: "system", contents: [{ text: "Be brief." }] },
  { role: "user", contents: [{ text: "What is a trace?" }] },
];

describe("ContentSection", () => {
  it("shows chat messages as a conversation, with a switch to the raw JSON and back", async () => {
    render(<ContentSection title="Input" value={chat} />);

    expect(screen.getByText("system")).toBeInTheDocument();
    expect(screen.getByText("What is a trace?")).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Raw JSON" }));
    expect(screen.queryByText("system")).not.toBeInTheDocument();
    expect(screen.getAllByText(/role:/)).toHaveLength(2);

    await userEvent.click(screen.getByRole("button", { name: "Messages" }));
    expect(screen.getByText("system")).toBeInTheDocument();
  });

  it("shows other values as a JSON tree without the message switch", () => {
    render(<ContentSection title="Parameters" value={{ temperature: 0.2 }} />);

    expect(screen.getByText(/temperature:/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Raw JSON" })).not.toBeInTheDocument();
  });

  it("copies the raw JSON, whichever view is shown", async () => {
    const user = userEvent.setup();
    render(<ContentSection title="Input" value={chat} />);

    await user.click(screen.getByRole("button", { name: "Copy Input" }));

    expect(await navigator.clipboard.readText()).toBe(JSON.stringify(chat, null, 2));
    expect(screen.getByRole("button", { name: /Copy Input \(copied\)/ })).toHaveTextContent(
      "Copied",
    );
  });

  it("folds away and opens again", async () => {
    render(<ContentSection title="Output" value={{ ok: true }} />);
    const toggle = screen.getByRole("button", { name: "Output" });

    await userEvent.click(toggle);
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText(/ok:/)).not.toBeInTheDocument();

    await userEvent.click(toggle);
    expect(screen.getByText(/ok:/)).toBeInTheDocument();
  });

  it("starts folded when asked to", () => {
    render(<ContentSection title="Metadata" value={{ env: "test" }} defaultOpen={false} />);

    expect(screen.queryByText(/env:/)).not.toBeInTheDocument();
  });

  it("says so when nothing was recorded and offers no copy button", () => {
    render(<ContentSection title="Input" value={null} />);

    expect(screen.getByText("Not recorded.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Copy/ })).not.toBeInTheDocument();
  });

  it("shows tool calls inside messages as JSON next to the text parts", () => {
    const withTool = [
      {
        role: "assistant",
        contents: [{ text: "Checking." }, { name: "get_weather", arguments: { city: "Izmir" } }],
      },
    ];
    render(<ContentSection title="Output" value={withTool} />);

    expect(screen.getByText("Checking.")).toBeInTheDocument();
    expect(screen.getByText(/get_weather/)).toBeInTheDocument();
  });
});
