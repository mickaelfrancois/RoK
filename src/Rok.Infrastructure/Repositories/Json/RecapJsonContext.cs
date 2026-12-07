using System.Text.Json.Serialization;
using Rok.Application.Features.Recap;

namespace Rok.Infrastructure.Repositories.Json;

/// <summary>
/// Source-generated JSON metadata of the persisted yearly recap. Unknown fields are ignored and missing ones keep
/// the default of the DTO. Names are camelCase. Enums are stored by name so reordering them does not corrupt old snapshots.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(YearRecapDto))]
internal sealed partial class RecapJsonContext : JsonSerializerContext
{
}