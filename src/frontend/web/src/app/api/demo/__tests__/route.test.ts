/** @jest-environment node */
import { GET } from "../route";

describe("GET /api/demo", () => {
  afterEach(() => {
    delete process.env.DEMO_DATA_ENABLED;
  });

  it.each([
    [undefined, false],
    ["false", false],
    ["true", true],
  ] as [string | undefined, boolean][])("DEMO_DATA_ENABLED=%s donne %s", async (value: string | undefined, enabled: boolean) => {
    if (value !== undefined) process.env.DEMO_DATA_ENABLED = value;
    expect(await GET().json()).toEqual({ enabled, resetEnabled: false });
  });

  it("annonce l'effacement seulement là où il est activé", async () => {
    process.env.DataReset__Enabled = "true";
    expect(await GET().json()).toEqual({ enabled: false, resetEnabled: true });
    delete process.env.DataReset__Enabled;
  });
});
