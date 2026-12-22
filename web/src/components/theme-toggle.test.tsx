import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { ThemeProvider } from "next-themes";
import { beforeAll, describe, expect, it } from "vitest";
import { ThemeToggle } from "@/components/theme-toggle";

beforeAll(() => {
  // jsdom has no matchMedia; next-themes asks for the system preference.
  window.matchMedia = (query: string) =>
    ({
      matches: false,
      media: query,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
      onchange: null,
    }) as MediaQueryList;
});

describe("ThemeToggle", () => {
  it("switches the theme class on the html element and back", async () => {
    render(
      <ThemeProvider attribute="class" defaultTheme="light" enableSystem={false}>
        <ThemeToggle />
      </ThemeProvider>,
    );

    const toggle = screen.getByRole("button", { name: /toggle theme/i });

    await userEvent.click(toggle);
    expect(document.documentElement).toHaveClass("dark");

    await userEvent.click(toggle);
    expect(document.documentElement).not.toHaveClass("dark");
  });
});
