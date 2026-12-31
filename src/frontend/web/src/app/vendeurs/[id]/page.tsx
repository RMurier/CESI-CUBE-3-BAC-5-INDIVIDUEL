import { SellerClient } from "./SellerClient";

export default async function SellerPage({ params }: PageProps<"/vendeurs/[id]">) {
  const { id } = await params;
  return <SellerClient id={id} />;
}
