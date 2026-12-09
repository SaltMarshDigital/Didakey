// Loads Google AdSense only when a publisher ID is configured, so staging and
// local builds stay ad-free. Set VITE_ADSENSE_CLIENT (e.g. "ca-pub-123...").
export function loadAds(client = import.meta.env.VITE_ADSENSE_CLIENT) {
  if (!client || document.querySelector("script[data-adsense]")) return false;

  const script = document.createElement("script");
  script.async = true;
  script.crossOrigin = "anonymous";
  script.dataset.adsense = "true";
  script.src = `https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js?client=${encodeURIComponent(client)}`;
  document.head.appendChild(script);
  return true;
}
