import { redirect } from "next/navigation";
import type { ReactNode } from "react";
import { MainNav } from "@/components/main-nav";
import { SignOutButton } from "@/components/sign-out-button";
import { ThemeToggle } from "@/components/theme-toggle";
import { getSession } from "@/lib/server-session";

// Everything under (app) needs a signed-in admin. The server answers "who is this?"; no session means the login page.
export default async function AppLayout({ children }: { children: ReactNode }) {
  const session = await getSession();
  if (!session) {
    redirect("/login");
  }

  return (
    <div className="min-h-screen">
      <header className="border-border flex items-center justify-between border-b px-6 py-3">
        <div className="flex items-center gap-6">
          <span className="font-semibold tracking-tight">LLM Observability</span>
          <MainNav />
        </div>
        <div className="flex items-center gap-3">
          <span className="text-muted-foreground text-sm">{session.username}</span>
          <ThemeToggle />
          <SignOutButton />
        </div>
      </header>
      <main className="mx-auto max-w-6xl p-6">{children}</main>
    </div>
  );
}
