import { CaseReview } from "./CaseReview";

/** Ana sitenin adresi (herkese açık ilan sayfasına bağlantı için), çalışma anında okunur. */
export default async function CaseReviewPage({ params }: PageProps<"/ilanlar/[id]">) {
  const { id } = await params;
  return <CaseReview id={id} siteUrl={process.env.PUBLIC_SITE_URL ?? "http://localhost:3000"} />;
}
