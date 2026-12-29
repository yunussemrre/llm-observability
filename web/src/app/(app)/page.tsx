import { Suspense } from "react";
import { OverviewView } from "@/components/overview/overview-view";

export default function OverviewPage() {
  // useSearchParams needs a Suspense boundary.
  return (
    <Suspense>
      <OverviewView />
    </Suspense>
  );
}
