# SealVector

A .NET 10 vector database built from scratch. Search for **Man Utd** in a labeled football corpus.

```sh
dotnet test src
dotnet run --project src/Sports -- --compare
```

The example replays four captured embedding batches offline. To regenerate local copies with OpenAI,
set `OPENAI_API_KEY` in your environment and add `--live` after the separator. Local copies take precedence.
The repository stores only public or fictional sports labels and coordinates.

At 256 dimensions on text-embedding-3-small, Manchester United ranks first (0.86713).
Manchester United Women ranks second (0.72500). A provider's confirmed alias and matching
squad attributes justify the first link. Similarity alone cannot establish identity.
