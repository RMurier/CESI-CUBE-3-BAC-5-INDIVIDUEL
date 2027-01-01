import type { Metadata } from "next";
import { PrivacyPolicy } from "@/components/PrivacyPolicy";
import { requestLanguage } from "@/lib/i18n/server";
import { translate } from "@/lib/i18n/translate";

export async function generateMetadata(): Promise<Metadata> {
  return { title: `${translate(await requestLanguage(), "Confidentialité")} | Collector.shop` };
}

export default function PrivacyPage() {
  return <PrivacyPolicy />;
}
