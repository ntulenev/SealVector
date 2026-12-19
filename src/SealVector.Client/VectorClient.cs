using System.Net.Http.Json;

namespace SealVector.Client;

/// <summary>
/// Typed HTTP operations over a caller-owned client with a base address.
/// </summary>
public sealed class VectorClient
{
    /// <summary>
    /// Connects to an existing SealVector service.
    /// </summary>
    /// <param name="http">
    /// Transport configured with the server root.
    /// </param>
    public VectorClient(HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(http);
        _http = http;
    }

    /// <summary>
    /// Lists all available collections.
    /// </summary>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task<CollectionInfo[]> ListAsync(CancellationToken token = default) =>
        await _http.GetFromJsonAsync<CollectionInfo[]>(ROOT, token) ?? throw new InvalidDataException();

    /// <summary>
    /// Creates a collection.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="spec">
    /// Collection settings.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task CreateAsync(string name, CollectionSpec spec, CancellationToken token = default)
    {
        using var response = await _http.PutAsJsonAsync(PathFor(new CollectionName(name)), spec, token);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Imports or replaces a batch and returns billed input tokens.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="rows">
    /// Documents with or without explicit vectors.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task<int> UpsertAsync(string name, IReadOnlyList<Document> rows, CancellationToken token = default)
    {
        using var response = await _http.PostAsJsonAsync($"{PathFor(new CollectionName(name))}/records", rows, token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>(token);
    }

    /// <summary>
    /// Retrieves a document including coordinates.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="id">
    /// Document identifier.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task<Document> GetAsync(string name, string id, CancellationToken token = default) =>
        await _http.GetFromJsonAsync<Document>(RecordPath(new CollectionName(name), new RecordId(id)), token)
            ?? throw new InvalidDataException();

    /// <summary>
    /// Retrieves nearest neighbors.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="query">
    /// Text or coordinates and optional filters.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task<SearchResponse> SearchAsync(string name, SearchRequest query, CancellationToken token = default)
    {
        using var response = await _http.PostAsJsonAsync($"{PathFor(new CollectionName(name))}/search", query, token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SearchResponse>(token) ?? throw new InvalidDataException();
    }

    /// <summary>
    /// Deletes a single document.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="id">
    /// Document identifier.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task DeleteAsync(string name, string id, CancellationToken token = default)
    {
        using var response = await _http.DeleteAsync(RecordPath(new CollectionName(name), new RecordId(id)), token);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Removes the collection.
    /// </summary>
    /// <param name="name">
    /// Catalog key.
    /// </param>
    /// <param name="token">
    /// Cancels the request.
    /// </param>
    public async Task DropAsync(string name, CancellationToken token = default)
    {
        using var response = await _http.DeleteAsync(PathFor(new CollectionName(name)), token);
        response.EnsureSuccessStatusCode();
    }

    private static string PathFor(CollectionName name) => $"{ROOT}/{name.Value}";

    private static string RecordPath(CollectionName name, RecordId id) =>
        $"{PathFor(name)}/record?id={Uri.EscapeDataString(id.Value)}";

    private const string ROOT = "api/collections";
    private readonly HttpClient _http;
}
