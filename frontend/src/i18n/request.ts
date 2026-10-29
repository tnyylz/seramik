import { getRequestConfig } from "next-intl/server";
import { routing } from "./routing";

export default getRequestConfig(async ({ requestLocale }) => {
  // next-intl'den gelen locale'i doğrula
  let locale = await requestLocale;

  // Geçerli değilse varsayılana dön
  if (!locale || !routing.locales.includes(locale as "tr" | "en")) {
    locale = routing.defaultLocale;
  }

  return {
    locale,
    messages: (await import(`../../messages/${locale}.json`)).default,
    // Zaman dilimi — gösterimde her zaman İstanbul (veriler UTC'de saklanır)
    timeZone: "Europe/Istanbul",
  };
});
