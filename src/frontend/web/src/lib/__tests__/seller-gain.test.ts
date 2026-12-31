import { sellerGain } from "../seller-gain";

describe("sellerGain", () => {
  it.each([
    [99, 4.9, 93.8],
    [100, 10, 94.5],
    [1, 4.9, 0.7], // commission de 0,295 € arrondie à 0,30 €, comme le serveur
    [0.01, 24.9, 0], // jamais négatif
  ])("pour un prix de %p et un port de %p, donne %p", (price: number, shipping: number, expected: number) => {
    expect(sellerGain(price, shipping, 0.05)).toBe(expected);
  });
});
