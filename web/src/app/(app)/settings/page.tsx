import { Suspense } from "react";
import { SettingsView } from "@/components/settings/settings-view";

export default function SettingsPage() {
  // useSearchParams needs a Suspense boundary.
  return (
    <Suspense>
      <SettingsView />
    </Suspense>
  );
}
