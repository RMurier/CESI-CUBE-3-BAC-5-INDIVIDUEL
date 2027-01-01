import { render, type RenderResult } from "@testing-library/react";
import { OrderProgress } from "../OrderProgress";
import type { OrderStatus } from "@/lib/api/orders";

describe("OrderProgress", () => {
  it.each<[OrderStatus, number]>([
    ["Pending", 0],
    ["Paid", 1],
    ["Shipped", 2],
    ["Received", 3],
  ])("pour %s, remplit %p étape(s)", (status: OrderStatus, reached: number) => {
    const { container }: RenderResult = render(<OrderProgress status={status} />);
    expect(container.querySelectorAll(".bg-brand")).toHaveLength(reached);
  });

  it("ne montre rien pour une commande annulée", () => {
    const { container }: RenderResult = render(<OrderProgress status="Cancelled" />);
    expect(container).toBeEmptyDOMElement();
  });
});
