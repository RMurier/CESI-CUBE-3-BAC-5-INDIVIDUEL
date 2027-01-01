import { ConversationClient } from "./ConversationClient";

export default async function ConversationPage({ params }: PageProps<"/messages/[id]">) {
  const { id }: { id: string } = await params;
  return <ConversationClient key={id} id={id} />;
}
