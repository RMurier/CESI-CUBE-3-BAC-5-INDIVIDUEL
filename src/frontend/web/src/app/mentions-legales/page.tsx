import type { Metadata } from "next";
import { LegalNotice } from "@/components/LegalNotice";
import { requestLanguage } from "@/lib/i18n/server";
import { translate } from "@/lib/i18n/translate";

export async function generateMetadata(): Promise<Metadata> {
  return { title: `${translate(await requestLanguage(), "Mentions légales")} | Collector.shop` };
}

export default function LegalNoticePage() {
  return <LegalNotice />;
}
