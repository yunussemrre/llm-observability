import { ThemeToggle } from "@/components/theme-toggle";

export default function HomePage() {
  return (
    <main className="mx-auto flex min-h-screen max-w-3xl flex-col justify-center gap-6 p-8">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-semibold tracking-tight">LLM Observability</h1>
        <ThemeToggle />
      </div>
      <p className="text-muted-foreground">
        The dashboard is scaffolded. Login, the trace list and the trace detail page come next.
      </p>
    </main>
  );
}
