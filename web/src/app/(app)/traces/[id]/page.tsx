import { Suspense } from "react";
import { TraceDetailView } from "@/components/trace-detail/trace-detail-view";

export default async function TraceDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;

  // useSearchParams needs a Suspense boundary.
  return (
    <Suspense>
      <TraceDetailView id={id} />
    </Suspense>
  );
}
