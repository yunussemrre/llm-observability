import { Suspense } from "react";
import { TracesView } from "@/components/traces/traces-view";

export default function TracesPage() {
  // useSearchParams needs a Suspense boundary.
  return (
    <Suspense>
      <TracesView />
    </Suspense>
  );
}
