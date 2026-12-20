using System.IO.Abstractions;
using System.IO.Compression;
using System.Text.Json;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Models.Roster;

using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Storage;

/// <summary>
/// Handles both the original local JSON cache and the compressed release fixtures.
/// </summary>
internal sealed class SportsStore : ISportsStore
{
    /// <summary>
    /// Configures the locations of bundled fixtures and writable embedding captures.
    /// </summary>
    /// <param name="assets">
    /// Location of the bundled sports fixtures.
    /// </param>
    /// <param name="cache">
    /// Directory for persisted embedding batches.
    /// </param>
    internal SportsStore(string assets, string cache) : this(assets, cache, new FileSystem())
    {
    }

    /// <summary>
    /// Uses a single filesystem for fixture reads and atomic replay replacement.
    /// </summary>
    /// <param name="assets">
    /// Bundled corpus and replay directory.
    /// </param>
    /// <param name="cache">
    /// Writable replay directory.
    /// </param>
    /// <param name="files">
    /// Filesystem supplying fixture and replay streams.
    /// </param>
    internal SportsStore(string assets, string cache, IFileSystem files)
    {
        ArgumentNullException.ThrowIfNull(files);
        _files = files;
        ArgumentException.ThrowIfNullOrWhiteSpace(assets);
        ArgumentException.ThrowIfNullOrWhiteSpace(cache);
        _assets = assets;
        _cache = cache;
    }

    /// <inheritdoc/>
    public async Task<Corpus> LoadCorpusAsync(CancellationToken token)
    {
        var file = await ReadFileAsync<CorpusFile>(Path.Combine(_assets, CORPUS), token);
        return file.Resolve();
    }

    /// <inheritdoc/>
    public Task<string[]> LoadTranslationsAsync(CancellationToken token) =>
        ReadFileAsync<string[]>(Path.Combine(_cache, TRANSLATIONS), token);

    /// <inheritdoc/>
    public async Task<EmbeddingBatch> ReadAsync(VectorSpace space, IReadOnlyList<string> labels,
        TranslationCount translations, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(labels);
        token.ThrowIfCancellationRequested();
        var name = Name(space, translations);
        var file = Path.Combine(_cache, name);
        var fallback = Path.Combine(_assets, REPLAYS, name + COMPRESSED);
        await using Stream source = _files.File.Exists(file) ? _files.File.OpenRead(file)
            : new GZipStream(_files.File.OpenRead(fallback), CompressionMode.Decompress);
        var replay = await JsonSerializer.DeserializeAsync<Replay>(source, JsonSerializerOptions.Web, token);
        if (replay?.Space != space || replay.Labels is null || replay.Batch is null ||
            !labels.SequenceEqual(replay.Labels))
        {
            throw new InvalidDataException("Replay inputs or model changed. Refresh the matching batch.");
        }
        replay.Batch.Validate(space, translations.TotalFor(labels));
        return replay.Batch;
    }

    /// <inheritdoc/>
    public async Task SaveAsync(VectorSpace space, IReadOnlyList<string> labels, EmbeddingBatch batch,
        TranslationCount translations, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(batch);
        token.ThrowIfCancellationRequested();
        var file = Path.Combine(_cache, Name(space, translations));
        batch.Validate(space, translations.TotalFor(labels));
        var replay = new Replay(space, [.. labels], batch with
        {
            Vectors = batch.Vectors.Select(vector => vector.ToArray()).ToArray()
        });
        _files.Directory.CreateDirectory(_cache);
        var pending = Path.Combine(_cache, Path.GetRandomFileName());
        try
        {
            await using (var stream = _files.FileStream.New(pending, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, BUFFER_SIZE, true))
            {
                var format = translations.IsBase ? JsonSerializerOptions.Web : JsonSerializerOptions.Default;
                // Keep transient provider information outside the v1 replay format.
                var stored = new
                {
                    replay.Space,
                    replay.Labels,
                    Batch = new { replay.Batch.Vectors, replay.Batch.InputTokens, replay.Batch.CacheHit }
                };
                await JsonSerializer.SerializeAsync(stream, stored, format, token);
            }
            token.ThrowIfCancellationRequested();
            _files.File.Move(pending, file, overwrite: true);
        }
        finally
        {
            _files.File.Delete(pending);
        }
    }

    private async Task<T> ReadFileAsync<T>(string file, CancellationToken token) where T : class
    {
        token.ThrowIfCancellationRequested();
        await using var stream = _files.File.OpenRead(file);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonSerializerOptions.Web, token)
            ?? throw new InvalidDataException("Empty sports dataset.");
    }

    private static string Name(VectorSpace space, TranslationCount translations)
    {
        if (space.Model.Any(c => !char.IsAsciiLetterOrDigit(c) && !MODEL_SEPARATORS.Contains(c)))
        {
            throw new ArgumentException("Expected a file-safe model identifier.");
        }
        return translations.IsBase ? $"{space.Model}-{space.Dimensions}.json" : EXTRA;
    }

    private const int BUFFER_SIZE = 4096;
    private const string CORPUS = "corpus.json";
    private const string TRANSLATIONS = "translations.json";
    private const string EXTRA = "additional.json";
    private const string REPLAYS = "replay";
    private const string COMPRESSED = ".gz";
    private const string MODEL_SEPARATORS = "-._";
    private readonly IFileSystem _files;
    private readonly string _assets;
    private readonly string _cache;
}
