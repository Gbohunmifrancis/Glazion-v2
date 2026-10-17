# Pinecone: permanent image index and chat knowledge

Production runs the image vector index **in memory** (`VectorIndex__Provider` unset). It works, but the
API rebuilds all ~11,000 images every time the Railway service restarts or deploys, and search is incomplete
until that finishes. Pinecone keeps the vectors permanently.

Pinecone project: **GlazeAI** in Gbohunmi's Org (us-east-1). Its index `glazeai-2` (28,856 records, one
namespace) is the chat knowledge base. It is left alone: chat reads it, and the image vectors do not go
into it.

## Why two new indexes

A Pinecone index has one fixed dimension.

| Index | Holds | Dimension | Metric |
|-------|-------|-----------|--------|
| `glazion-image-chemistry` | one chemistry vector per image (`oxide-vector-v1`, 22 oxides) | 22 | cosine |
| `glazion-image-text` | one text vector per image | 1536 with OpenAI `text-embedding-3-small` (recommended), 256 with the built-in hashing embedder | cosine |

Metadata stored with each vector is limited to filterable facts (approval, tile variant, cone, atmosphere,
clay body, recipe code, stain material ids). It holds no names, emails or photos.

## Steps

1. **Create the indexes.** Run this once with the project's API key. It reuses indexes that already
   exist, and stops if an index has the wrong dimension:

   ```bash
   PINECONE_API_KEY=... python scripts/admin/create_pinecone_indexes.py
   # if text embeddings stay on the built-in hashing embedder:
   PINECONE_API_KEY=... python scripts/admin/create_pinecone_indexes.py --text-dimension 256
   ```

   It prints each index's host. You can also create the indexes in the Pinecone console
   (Database → Indexes → Create; serverless, aws us-east-1) and copy each **Host** from its page.

2. **Set the Railway variables** on the API service. Store the keys as secrets:

   ```
   VectorIndex__Provider=Pinecone
   VectorIndex__Pinecone__ApiKey=<Pinecone API key>
   VectorIndex__Pinecone__ChemistryIndexHost=<host of glazion-image-chemistry>
   VectorIndex__Pinecone__TextIndexHost=<host of glazion-image-text>
   # recommended: semantic text matching instead of the hashing embedder (text index must be 1536)
   Embeddings__Provider=OpenAI
   Embeddings__OpenAI__ApiKey=<OpenAI API key; can be the chat key>
   ```

   A host can be pasted as Pinecone shows it (`glazion-image-text-xxxx.svc.aped-4627-b74a.pinecone.io`) or
   with `https://`.

3. **Redeploy.** On start the API logs
   `Pinecone vector index: queued N approved images not yet stored there` and sends every approved image.
   `GET /api/v2/admin/index/status` shows `backlog` going to 0 and `providerVectorCount` per namespace rising.
   With OpenAI embeddings the first pass embeds every image's text once: about 11,000 short texts, a few
   cents. Search keeps working during the re-send but only finds images already sent.

4. **Check.** `python scripts/e2e/smoke_prod.py` (read only) and one search from the admin account. After
   that, restarts do not re-send anything.

Rollback: remove `VectorIndex__Provider` (back to in memory) and redeploy. Nothing is deleted from Pinecone.

## Chat knowledge from Pinecone

Chat reads knowledge through `Chat__Knowledge__*`. More knowledge can be added without code changes:

```
Chat__Knowledge__Provider=Pinecone
Chat__Knowledge__PineconeApiKey=<Pinecone API key>
Chat__Knowledge__PineconeIndexHost=<host of glazeai-2>
Chat__Knowledge__Namespace=                       # the namespace glazeai-2 uses today (empty = default)
Chat__Knowledge__Namespaces=glazes,firing          # more namespaces in the same index, comma-separated
Chat__Knowledge__Sources__0__IndexHost=<host of another knowledge index>
Chat__Knowledge__Sources__0__Namespace=<its namespace>
Chat__Knowledge__Sources__0__EmbeddingModel=<only if it was built with a different model>
Chat__Knowledge__EmbeddingModel=text-embedding-3-small
```

Every source is searched for each question and the best matches overall are kept (`Chat__Knowledge__TopK`,
default 5, above `MinScore` 0.35). A source that fails is skipped. New knowledge must be embedded with the
model configured for its source, and stored with the title and body in a metadata field chat reads (`title`
or `question`; `answer`, `content`, `text`, `body` or `description`). See [chat.md](../chat.md).
