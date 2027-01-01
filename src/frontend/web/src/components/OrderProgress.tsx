"use client";

import { useI18n, type I18n } from "@/lib/i18n";
import type { OrderStatus } from "@/lib/api/orders";

const STEPS: readonly string[] = ["Payée", "Envoyée", "Reçue"];
const REACHED: Record<OrderStatus, number> = { Pending: 0, Paid: 1, Shipped: 2, Received: 3, Cancelled: 0 };

/** Avancement de la commande. Le statut est aussi écrit en toutes lettres à côté : ici, purement visuel. */
export function OrderProgress({ status }: Readonly<{ status: OrderStatus }>) {
  const { t }: I18n = useI18n();
  if (status === "Cancelled") return null;
  const reached: number = REACHED[status];
  return (
    <div aria-hidden="true" className="grid grid-cols-3 gap-2 text-sm font-medium">
      {STEPS.map((step: string, index: number) => (
        <div key={step} className={index < reached ? "text-foreground" : "text-muted"}>
          <div className={`mb-2 h-1.5 rounded-full ${index < reached ? "bg-brand" : "bg-line"}`} />
          {t(step)}
        </div>
      ))}
    </div>
  );
}
