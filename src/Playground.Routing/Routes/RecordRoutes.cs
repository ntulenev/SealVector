using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;
using SealVector.Transport.Wire;

namespace Playground.Routing.Routes;

/// <summary>
/// Maps document imports, reads and deletions to collection operations.
/// </summary>
internal static class RecordRoutes
{
    /// <summary>
    /// Registers document reads, batch imports and deletions under a collection.
    /// </summary>
    /// <param name="api">
    /// Collection route group that supplies the collection name.
    /// </param>
    internal static void MapRecords(this RouteGroupBuilder api)
    {
        api.MapGet("/{name}/record", (string name, string id, IRecordService service) =>
            service.Find(new CollectionName(name), new RecordId(id)) is { } row
                ? Results.Ok(new Document(row.Id, row.Text, row.Metadata, row.Vector.ToArray())) : Results.NotFound());
        api.MapGet("/{name}/records", (string name, IRecordService service) =>
            service.List(new CollectionName(name)).Select(r => new Document(r.Id, r.Text, r.Metadata)));
        api.MapDelete("/{name}/record", (string name, string id, IRecordService service) =>
            service.Delete(new CollectionName(name), new RecordId(id)) ? Results.NoContent() : Results.NotFound());
        api.MapPost("/{name}/records", ImportAsync);
    }

    private static Task<int> ImportAsync(string name, Document[] rows, IImportService service,
        CancellationToken token) => service.ImportAsync(new CollectionName(name), rows.Select(ToInput), token);

    private static VectorInput ToInput(Document row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new VectorInput(new RecordId(row.Id), row.Text, row.Metadata, row.Vector);
    }
}
