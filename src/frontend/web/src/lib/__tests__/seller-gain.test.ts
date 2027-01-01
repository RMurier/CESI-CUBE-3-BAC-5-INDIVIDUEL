import { commission, sellerGain } from "../seller-gain";

describe("sellerGain", () => {
  it.each([
    [89, 84.55],
    [100, 95],
    [1.1, 1.04], // commission de 0,055 € arrondie à 0,06 €, comme le serveur
    [0.01, 0.01],
  ])("pour un prix de %p, donne %p", (price: number, expected: number) => {
    expect(sellerGain(price, 0.05)).toBe(expected);
  });

  it("ne compte pas les frais de port dans la commission", () => {
    expect(commission(89, 0.05)).toBe(4.45);
  });
});
