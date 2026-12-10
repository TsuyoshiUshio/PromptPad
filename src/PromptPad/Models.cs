using System.Text.Json.Serialization;

namespace PromptPad;

public sealed record AttachmentRef(string Id, string Name, long Size, string Sha256, bool IsImage);

public sealed record Draft(string Text, IReadOnlyList<AttachmentRef> Attachments)
{
    public static readonly Draft Empty = new("", []);
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && Attachments.Count == 0;
}

public sealed record HistoryEntry(DateTimeOffset Created, string Text, IReadOnlyList<AttachmentRef> Attachments);

[JsonSerializable(typeof(Draft))]
[JsonSerializable(typeof(List<HistoryEntry>))]
[JsonSerializable(typeof(AppSettings))]
[JsonSourceGenerationOptions(WriteIndented = false)]
internal sealed partial class Json : JsonSerializerContext;
