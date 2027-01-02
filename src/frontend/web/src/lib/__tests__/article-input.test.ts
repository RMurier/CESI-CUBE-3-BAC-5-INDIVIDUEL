import { articleErrors, type ArticleDraft } from "../article-input";

const photo = (name: string, type: string, size: number = 1): File => {
  const file: File = new File(["x"], name, { type });
  Object.defineProperty(file, "size", { value: size });
  return file;
};
const draft: ArticleDraft = {
  title: "a".repeat(200), description: "b".repeat(4000), price: "50000", parcelSize: "small", categoryId: "c1", photos: [photo("a.png", "image/png")],
};

describe("articleErrors", () => {
  it("accepte les valeurs limites, et une modification sans nouvelle photo", () => {
    expect(articleErrors(draft, true)).toEqual({});
    expect(articleErrors({ ...draft, price: "0.01", description: "b".repeat(10), photos: [] }, false)).toEqual({});
  });

  it.each(["0", "-1", "50000.01", "1.005", "1e3"])("refuse le prix %s", (price: string) => {
    expect(articleErrors({ ...draft, price }, true)).toEqual({ price: ["Indiquez un prix entre 0,01 € et 50 000 €."] });
  });

  it("refuse une description trop courte, espaces non comptés", () => {
    expect(articleErrors({ ...draft, description: "court      " }, true).description?.[0]).toContain("trop courte");
  });

  it("nomme la photo au mauvais format ou trop lourde", () => {
    expect(articleErrors({ ...draft, photos: [photo("a.pdf", "application/pdf")] }, true).photos?.[1]).toBe("a.pdf");
    expect(articleErrors({ ...draft, photos: [photo("b.jpg", "image/jpeg", 21 * 1024 * 1024)] }, true).photos).toEqual(["« {0} » dépasse {1} Mo.", "b.jpg", 20]);
  });
});
