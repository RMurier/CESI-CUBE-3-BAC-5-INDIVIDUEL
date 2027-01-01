import { EditArticleClient } from "./EditArticleClient";

export default async function EditArticlePage({ params }: PageProps<"/mes-articles/[id]">) {
  const { id } = await params;
  return <EditArticleClient id={id} />;
}
