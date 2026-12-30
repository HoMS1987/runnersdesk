using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Data;

/// <summary>Stores the age classes of an event as JSON text in one column. They are only ever read and replaced as a whole.</summary>
internal sealed class AgeClassStandardJson() : ValueConverter<AgeClassStandard, string>(
    standard => JsonSerializer.Serialize(standard, Options),
    text => JsonSerializer.Deserialize<AgeClassStandard>(text, Options)!)
{
    // Names instead of numbers, so that a new value in an enum cannot change what older events mean.
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
}
