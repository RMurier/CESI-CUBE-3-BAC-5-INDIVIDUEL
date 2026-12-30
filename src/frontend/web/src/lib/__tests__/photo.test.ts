import { preparePhoto } from "../photo";

describe("preparePhoto", () => {
  const drawImage: jest.Mock = jest.fn();
  const close: jest.Mock = jest.fn();
  const file: File = new File(["x"], "vacances.jpg", { type: "image/jpeg" });

  function mockBitmap(width: number, height: number): void {
    global.createImageBitmap = jest.fn().mockResolvedValue({ width, height, close });
  }

  beforeEach(() => {
    jest.clearAllMocks();
    jest
      .spyOn(HTMLCanvasElement.prototype, "getContext")
      .mockReturnValue({ fillRect: jest.fn(), drawImage } as unknown as CanvasRenderingContext2D as never);
    jest.spyOn(HTMLCanvasElement.prototype, "toDataURL").mockReturnValue("data:image/jpeg;base64,QUJD");
  });

  afterEach(() => jest.restoreAllMocks());

  it("réduit une grande photo à 1600 px en gardant ses proportions", async () => {
    mockBitmap(4000, 3000);
    await expect(preparePhoto(file)).resolves.toBe("QUJD");
    expect(drawImage).toHaveBeenCalledWith(expect.anything(), 0, 0, 1600, 1200);
    expect(close).toHaveBeenCalled();
  });

  it("n'agrandit pas une petite photo", async () => {
    mockBitmap(300, 200);
    await preparePhoto(file);
    expect(drawImage).toHaveBeenCalledWith(expect.anything(), 0, 0, 300, 200);
  });

  it("n'envoie que l'image réencodée, jamais le fichier d'origine", async () => {
    mockBitmap(300, 200);
    const gpsFile: File = new File(["Exif GPS 48.85,2.35"], "vacances.jpg", { type: "image/jpeg" });

    await expect(preparePhoto(gpsFile)).resolves.toBe("QUJD");
    expect(HTMLCanvasElement.prototype.toDataURL).toHaveBeenCalledWith("image/jpeg", 0.85);
  });

  it("nomme le fichier illisible", async () => {
    global.createImageBitmap = jest.fn().mockRejectedValue(new Error("decode"));
    await expect(preparePhoto(file)).rejects.toThrow("« vacances.jpg » n'est pas une image lisible.");
  });
});
