using System.Text.Json;

namespace CastleAudit;

/// <summary>What the published versions let the player store, one file each in <c>published/</c>, written once by <c>audit --holdings</c> and never changed: a save may come
/// from any of them. Beside them, <c>exceptions.json</c>: the losses that a script makes good.</summary>
sealed record Published(IReadOnlyDictionary<string, Holdings> Versions, IReadOnlyList<Published.Exception> Exceptions)
{
    /// <summary>A holder that changes on purpose, because a script takes out what it held.</summary>
    /// <param name="Rule">One of <see cref="HoldingChecks.Excused"/>.</param>
    /// <param name="What">The holders, as <c>ID:Plugin</c>; or none, when <paramref name="List"/> gives them.</param>
    /// <param name="List">EditorID of the FormList that the script empties: it holds them all.</param>
    /// <param name="Carrier">The reference, or the quest, that carries the script.</param>
    /// <param name="Script">The script that carries the content.</param>
    /// <param name="Test">The test that proves it, <c>Class.Method</c>.</param>
    /// <param name="Again">For a carrier that a published version had already: the test that proves that it works again in a save where it had finished.</param>
    /// <param name="Why">What becomes of the content.</param>
    public sealed record Exception(string Rule, string Carrier, string Script, string Test, string Why, string[] What = null, string List = null, string Again = null);

    const string ExceptionsName = "exceptions";

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    public static Published Read()
    {
        const string prefix = "published/", suffix = ".json";
        var names = typeof(Published).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Select(n => n[prefix.Length..^suffix.Length]);
        return new(names.Where(n => n != ExceptionsName).Order(StringComparer.Ordinal).ToDictionary(n => n, n => Open(n, Holdings.Parse)), Open(ExceptionsName, f => JsonSerializer.Deserialize<List<Exception>>(f, Options)));

        static T Open<T>(string name, Func<Stream, T> parse)
        {
            using var file = typeof(Published).Assembly.GetManifestResourceStream(prefix + name + suffix);
            return parse(file);
        }
    }
}
