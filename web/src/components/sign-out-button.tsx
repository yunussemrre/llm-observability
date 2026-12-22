"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { Button } from "@/components/ui/button";
import { logout } from "@/lib/auth";

export function SignOutButton() {
  const router = useRouter();
  const queryClient = useQueryClient();

  const signOut = useMutation({
    mutationFn: logout,
    onSuccess: () => {
      queryClient.clear(); // nothing of the previous session stays in memory
      router.replace("/login");
      router.refresh();
    },
  });

  return (
    <Button
      variant="outline"
      size="sm"
      onClick={() => signOut.mutate()}
      disabled={signOut.isPending}
    >
      Sign out
    </Button>
  );
}
