# SealVector

Install SealVector for the embedded vector database, SealVector.Client for the HTTP SDK
and SealVector.Embeddings for the optional OpenAI provider. Requires .NET 10.
SealVector.Transport provides the shared wire contracts and is installed with the SDK.
The embedded package brings SealVector.Models, SealVector.Abstractions, SealVector.Logic and
SealVector.Persistence. Install SealVector to run the example below.

```csharp
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

var teams = new VectorCollection(new CollectionSpec(new VectorSpace("sports", 2)));
teams.UpsertVector(new VectorRecord("mun", "Manchester United", [1, 0]));
var nearest = teams.SearchVector([1, 0], 5);
```

[Examples, API and measured results](https://github.com/ntulenev/SealVector/tree/v2.5.0)
