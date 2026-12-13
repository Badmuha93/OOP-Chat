using System.Text.Json.Serialization;

namespace Shared;

[JsonConverter(typeof(JsonStringEnumConverter<ChangeType>))]
public enum ChangeType
{
    Edit = 1,
    Delete
}

public record MessageChange(Guid MessageId, ChangeType Action, string? Text = null);
