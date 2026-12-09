import { loadAds } from "./ads";

describe("loadAds", () => {
  afterEach(() => {
    document.head.querySelectorAll("script[data-adsense]").forEach((s) => s.remove());
  });

  it("does nothing without a publisher ID", () => {
    expect(loadAds("")).toBe(false);
    expect(document.querySelector("script[data-adsense]")).toBeNull();
  });

  it("adds the AdSense script once", () => {
    expect(loadAds("ca-pub-123")).toBe(true);
    expect(loadAds("ca-pub-123")).toBe(false);
    const scripts = document.querySelectorAll("script[data-adsense]");
    expect(scripts).toHaveLength(1);
    expect(scripts[0].src).toContain("client=ca-pub-123");
  });
});
